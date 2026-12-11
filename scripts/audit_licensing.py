"""Audit repository licenses, governance files, NuGet dependencies, and generate CycloneDX SBOM."""
import argparse
import json
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

REPOSITORIES = (
    ".",
    "Broiler.Launcher",
    "Broiler.Browser",
    "Broiler.Mail",
    "Broiler.Writer",
    "Broiler.Plate",
    "Broiler.Cells",
)

EXCLUDED_COMPONENTS = ("Broiler.Fond", "Broiler.Code", "fond", "fonds", "code")

# Exact OSI license mapping for external (non-Broiler.*) packages referenced in Directory.Packages.props.
EXTERNAL_LICENSES = {
    "BenchmarkDotNet": ("MIT", "test-benchmark-only"),
    "Jint": ("BSD-2-Clause", "test-benchmark-only"),
    "Microsoft.Data.Sqlite": ("MIT", "runtime-mail-legacy"),
    "Microsoft.Extensions.Hosting.Systemd": ("MIT", "runtime-optional-boss"),
    "Microsoft.Extensions.Hosting.WindowsServices": ("MIT", "runtime-optional-boss"),
    "Microsoft.NET.Test.Sdk": ("MIT", "test-only"),
    "xunit": ("Apache-2.0", "test-only"),
    "xunit.runner.visualstudio": ("Apache-2.0", "test-only"),
    "xunit.v3": ("Apache-2.0", "test-only"),
}


def resolve_license(package_id):
    if package_id.startswith("Broiler."):
        return ("Apache-2.0", "first-party")
    if package_id in EXTERNAL_LICENSES:
        return EXTERNAL_LICENSES[package_id]
    raise ValueError(f"Unclassified or unapproved third-party package license: {package_id}")


def scan_packages(root):
    root = Path(root)
    packages = {}
    for rel in REPOSITORIES:
        props = root / rel / "Directory.Packages.props"
        if not props.is_file():
            continue
        tree = ET.parse(props)
        xml_root = tree.getroot()
        variables = {}
        for prop in xml_root.findall(".//PropertyGroup/*"):
            if prop.text and not prop.tag.startswith("ManagePackage"):
                variables[prop.tag] = prop.text.strip()
        for item in xml_root.findall(".//PackageVersion"):
            include = item.attrib.get("Include", "").strip()
            version = item.attrib.get("Version", "").strip()
            if not include:
                continue
            for key, val in variables.items():
                version = version.replace(f"$({key})", val)
            spdx, scope = resolve_license(include)
            entry = packages.setdefault(include, {"versions": set(), "license": spdx, "scope": scope, "repos": set()})
            if version and not version.startswith("$("):
                entry["versions"].add(version)
            entry["repos"].add(rel)
    return packages


def audit(root, write_sbom=False):
    root = Path(root).resolve()
    required_files = [
        "LICENSE",
        "THIRD_PARTY_NOTICES.md",
        "LICENSES/HTML-Renderer-BSD-3-Clause.txt",
        "CODE_OF_CONDUCT.md",
        "CONTRIBUTING.md",
        "SECURITY.md",
        "GOVERNANCE.md",
        "HUMAN_REVIEW.md",
        "Broiler.Browser/LICENSE",
        "Broiler.Mail/LICENSE",
        "Broiler.Writer/LICENSE",
        "Broiler.Plate/LICENSE",
        "Broiler.Cells/LICENSE",
        "Broiler.Launcher/LICENSE",
    ]
    missing = [rel for rel in required_files if not (root / rel).is_file()]
    if missing:
        raise ValueError("Missing required licensing/governance files: " + ", ".join(missing))

    license_text = (root / "LICENSE").read_text(encoding="utf-8")
    if "Apache License" not in license_text or "Version 2.0" not in license_text:
        raise ValueError("Root LICENSE must be Apache-2.0")

    notices = (root / "THIRD_PARTY_NOTICES.md").read_text(encoding="utf-8")
    for marker in ("HTML Renderer", "Yantra JS", "Unicode data"):
        if marker not in notices:
            raise ValueError(f"THIRD_PARTY_NOTICES.md is missing upstream attribution for {marker}")

    packages = scan_packages(root)
    suite_components = []
    for product_id, repo_name in (
        ("launcher", "Broiler.Launcher"),
        ("browser", "Broiler.Browser"),
        ("mail", "Broiler.Mail"),
        ("writer", "Broiler.Writer"),
        ("cell", "Broiler.Cells"),
        ("plate", "Broiler.Plate"),
    ):
        suite_components.append({
            "type": "application",
            "bom-ref": f"pkg:broiler/{product_id}@0.1.0-bluebird.0",
            "name": f"Broiler Platform Suite - {repo_name.split('.')[1]}",
            "version": "0.1.0-bluebird.0",
            "licenses": [{"license": {"id": "Apache-2.0"}}],
            "scope": "required",
        })

    for pkg_id in sorted(packages):
        info = packages[pkg_id]
        if any(pkg_id.casefold().startswith(ex.casefold()) for ex in ("broiler.fond", "broiler.code")):
            raise ValueError(f"Excluded experimental package leaked into Bluebird audit: {pkg_id}")
        ver = sorted(info["versions"])[-1] if info["versions"] else "0.1.0-preview"
        suite_components.append({
            "type": "library",
            "bom-ref": f"pkg:nuget/{pkg_id}@{ver}",
            "name": pkg_id,
            "version": ver,
            "purl": f"pkg:nuget/{pkg_id}@{ver}",
            "licenses": [{"license": {"id": info["license"]}}],
            "scope": "required" if info["scope"].startswith("runtime") or info["scope"] == "first-party" else "optional",
            "properties": [
                {"name": "broiler:dependencyScope", "value": info["scope"]},
                {"name": "broiler:repositories", "value": ", ".join(sorted(info["repos"]))},
            ],
        })

    sbom = {
        "bomFormat": "CycloneDX",
        "specVersion": "1.6",
        "version": 1,
        "metadata": {
            "component": {
                "type": "application",
                "bom-ref": "pkg:broiler/platform-suite@0.1.0-bluebird.0",
                "name": "Broiler Platform Suite (Bluebird - Preview 0)",
                "version": "0.1.0-bluebird.0",
                "licenses": [{"license": {"id": "Apache-2.0"}}],
            },
            "properties": [
                {"name": "broiler:codename", "value": "Bluebird"},
                {"name": "broiler:excludedProducts", "value": "Broiler.Fond, Broiler.Code"},
            ],
        },
        "components": suite_components,
    }
    sbom_path = root / "SBOM.cdx.json"
    serialized = json.dumps(sbom, indent=2) + "\n"
    if write_sbom:
        sbom_path.write_text(serialized, encoding="utf-8")
    else:
        if not sbom_path.is_file():
            raise ValueError("Missing root SBOM.cdx.json; run scripts/audit_licensing.py --write-sbom")
        existing = json.loads(sbom_path.read_text(encoding="utf-8"))
        if existing != sbom:
            raise ValueError("SBOM.cdx.json is stale relative to repository dependencies")
    return sbom


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", default=str(Path(__file__).resolve().parents[1]))
    parser.add_argument("--write-sbom", action="store_true")
    args = parser.parse_args()
    sbom = audit(args.root, write_sbom=args.write_sbom)
    print(f"Licensing and CycloneDX 1.6 SBOM audit passed ({len(sbom['components'])} components).")


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        print(f"Licensing/SBOM audit failed: {exc}", file=sys.stderr)
        sys.exit(1)
