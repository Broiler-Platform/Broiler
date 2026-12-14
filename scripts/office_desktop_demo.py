"""Resolve immutable Bluebird / preview product assets and package Offline or Online launchers."""
import argparse
from functools import cmp_to_key
import json
from pathlib import Path
import re
import shutil
import stat
import subprocess
import tarfile
import zipfile

import office_artifacts as artifacts

PRODUCTS = {"browser": "browser-v", "mail": "mail-v", "writer": "writer-v", "cell": "cells-v", "plate": "plate-v"}
LEGACY_LINUX_PRODUCTS = {product: tag for product, tag in PRODUCTS.items() if product != "mail"}
FIELDS = ("id", "version", "rid", "asset", "size", "sha256", "archive", "entryPoint", "invocation", "publishMode")


def selected_products(rid, suite_mode=True):
    return LEGACY_LINUX_PRODUCTS if rid == "linux-x64" and not suite_mode else PRODUCTS


def is_suite_version(value):
    return bool(re.fullmatch(r"\d+\.\d+\.\d+-bluebird\.(?:0|[1-9]\d*)", value))


def is_demo_version(value):
    return bool(re.fullmatch(r"\d+\.\d+\.\d+-demo\.[1-9]\d*", value))


def api(path):
    return json.loads(subprocess.check_output(["gh", "api", "repos/" + path]))


def candidate(product, releases, tag=None, rid="win-x64"):
    prefix = PRODUCTS[product]
    found = []
    for release in releases:
        name = release["tag_name"]
        if release["draft"] or not name.startswith(prefix) or (tag and name != tag):
            continue
        version = name[len(prefix):]
        try:
            artifacts.version(version)
        except ValueError:
            continue
        stem = "Broiler." + artifacts.PRODUCTS[product][0].split(".", 1)[1] + "-" + version
        if rid == "win-x64":
            names = [stem + "-win-x64-self-contained.zip"]
            if product == "plate":
                names.append(stem + "-win-x64.zip")
        else:
            names = [stem + "-linux-x64-self-contained.zip", stem + "-linux-x64.zip"]
        assets = [a for a in release["assets"] if a["name"] in names]
        if assets:
            if len(assets) != 1:
                raise ValueError("Ambiguous native product asset: " + name)
            found.append((version, release, assets[0]))
    if not found:
        platform_name = "Windows" if rid == "win-x64" else "Linux"
        raise ValueError(f"No published {platform_name} runtime-independent artifact for " + product)
    return max(found, key=cmp_to_key(lambda a, b: artifacts.compare_versions(a[0], b[0])))


def resolve(directory, version, overrides, verification_only=False, rid="win-x64", mode="auto", unsigned_preview=False):
    suite_mode = mode == "suite" or (mode == "auto" and is_suite_version(version))
    if suite_mode:
        if not is_suite_version(version):
            raise ValueError("An explicit bluebird.N suite version is required (for example 0.1.0-bluebird.0)")
    elif not is_demo_version(version):
        raise ValueError("An explicit demo.N or bluebird.N suite version is required")
    if set(overrides) - set(PRODUCTS) or not all(isinstance(v, str) for v in overrides.values()):
        raise ValueError("Overrides must map known product IDs to explicit tags")
    for key in overrides:
        if key.casefold() in artifacts.EXCLUDED_PRODUCTS:
            raise ValueError("Excluded product cannot be overridden: " + key)
    dirty = subprocess.check_output(["git", "status", "--porcelain", "--untracked-files=normal"], text=True).strip()
    if dirty and not verification_only:
        raise ValueError("Release sources must be committed; use --verification-only for a local rehearsal")
    directory = Path(directory)
    directory.mkdir(parents=True, exist_ok=False)
    assets = directory / "release-assets"
    assets.mkdir()
    lock_name = "suite.lock.json" if suite_mode else "selection.lock.json"
    manifest_name = "suite-release.json" if suite_mode else "office-release.json"
    tag_prefix = "suite-v" if suite_mode else "office-v"
    lock_path = directory / lock_name
    lock = dict(schemaVersion=1, suite=version, channel="preview", minimumLauncherVersion=version,
                components=[], pendingComponents=list(selected_products(rid, suite_mode)))
    if suite_mode:
        lock["codename"] = "Bluebird"
        lock["suiteProfile"] = "desktop-5"
        lock["online"] = True
        lock["demo"] = unsigned_preview
    artifacts.write_json(lock_path, lock)
    artifacts.api = api
    for product in selected_products(rid, suite_mode):
        repo = "Broiler-Platform/" + artifacts.PRODUCTS[product][0]
        rows = []
        for page in range(1, 21):
            batch = api(repo + f"/releases?per_page=100&page={page}")
            rows.extend(batch)
            if len(batch) < 100:
                break
        else:
            raise ValueError("Release scan exceeds bounds")
        _, release, asset = candidate(product, rows, overrides.get(product), rid=rid)
        publish_mode = "self-contained"
        metadata = next((a for a in release["assets"] if a["name"] == "component-release.json"), None)
        if metadata:
            manifest = artifacts.component_metadata(repo, release["tag_name"], metadata)
            matching = [a for a in manifest["artifacts"] if a["asset"] == asset["name"]]
            if len(matching) != 1:
                raise ValueError("Product descriptor omits the selected native asset")
            publish_mode = matching[0]["publishMode"]
        artifacts.pin_release(lock_path, product, release["tag_name"], asset["name"], publish_mode, rid=rid)
        lock = artifacts.read_json(lock_path)
        pin = next(p for p in lock["components"] if p["id"] == product)
        archive = artifacts.acquire(pin, directory / "cache")
        artifacts.extract(archive, directory / "smoke-products" / product)
        if not (directory / "smoke-products" / product / pin["entryPoint"]).is_file():
            raise ValueError("Product executable is missing")
        shutil.copyfile(archive, assets / pin["asset"])
        print(product, pin["tag"], pin["sha256"])
    lock["profile"] = "suite-online" if suite_mode else "desktop-bootstrap-demo"
    lock["verificationOnly"] = verification_only
    lock["rid"] = rid
    lock["pendingComponents"] = []
    artifacts.write_json(lock_path, lock)
    source_sha = subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip()
    manifest = dict(
        schemaVersion=1,
        officeVersion=version,
        channel="preview",
        tag=tag_prefix + version,
        commit=source_sha,
        minimumLauncherVersion=version,
        demo=not suite_mode or unsigned_preview,
        online=True,
        components=[dict({key: p[key] for key in FIELDS}, sourceRepository=p["repository"], sourceTag=p["tag"]) for p in lock["components"]],
    )
    if suite_mode:
        manifest["suiteVersion"] = version
        manifest["codename"] = "Bluebird"
    artifacts.write_json(assets / manifest_name, manifest)
    shutil.copyfile(lock_path, assets / lock_path.name)


def package(directory, rid=None, mode="auto", tar_gz=False):
    directory = Path(directory)
    assets = directory / "release-assets"
    use_suite = mode == "suite" or (mode == "auto" and (assets / "suite-release.json").is_file())
    manifest_name = "suite-release.json" if use_suite else "office-release.json"
    lock_name = "suite.lock.json" if use_suite else "selection.lock.json"
    manifest = artifacts.read_json(assets / manifest_name)
    lock = artifacts.read_json(directory / lock_name)
    rid = rid or lock.get("rid", "win-x64")
    expected = set(selected_products(rid, use_suite))
    if {p["id"] for p in manifest["components"]} != expected or len(manifest["components"]) != len(expected):
        raise ValueError("The suite online package must contain all platform-supported products: " + ", ".join(sorted(expected)))
    for pin in lock["components"]:
        artifacts.verify_archive(assets / pin["asset"], pin)
    exe_name = "Broiler.Launcher.Windows.exe" if rid == "win-x64" else "Broiler.Launcher.Linux"
    exe = directory / "launcher" / exe_name
    if not exe.is_file() or (rid == "win-x64" and list(exe.parent.glob("*.dll"))):
        raise ValueError("Expected a NativeAOT launcher without managed/runtime DLLs")
    platform_name = "Windows x64" if rid == "win-x64" else "Linux x64"
    run_inst = "open Broiler.Launcher.Windows.exe" if rid == "win-x64" else "run ./Broiler.Launcher.Linux"
    version_text = manifest.get("suiteVersion") or manifest["officeVersion"]
    signing_note = (
        "This is a Bluebird Preview 0 online installer (unpromoted).\n"
        if use_suite else
        "This is an unsigned Bluebird preview. Publisher signing is deferred.\n"
    )
    readme = (
        f"Broiler Platform Suite Online ({platform_name})\n\n"
        f"Extract this archive completely and {run_inst}.\n"
        "Select any included app to Download & start (user scope by default, or Install for all).\n"
        "Internet is required for first installation; installed apps launch offline thereafter.\n"
        + signing_note +
        f"Keep {manifest_name} beside the launcher. No .NET runtime is required.\n"
    )
    if lock.get("verificationOnly"):
        readme = "LOCAL VERIFICATION BUILD — not a published release.\n\n" + readme
    stem = (
        f"Broiler-Platform-Suite-{version_text}-{rid}-online"
        if use_suite else
        f"Broiler-Office-{version_text}-{rid}-bootstrap"
    )
    target = assets / (stem + ".zip")
    license_path = Path(__file__).resolve().parents[1] / "LICENSE"
    entries = [
        (exe_name, exe.read_bytes(), 0o755 if rid == "linux-x64" else 0o644),
        (manifest_name, (assets / manifest_name).read_bytes(), 0o644),
        ("README.txt", readme.encode("utf-8"), 0o644),
        ("LICENSE", license_path.read_bytes(), 0o644),
    ]
    with zipfile.ZipFile(target, "x", compression=zipfile.ZIP_DEFLATED) as archive:
        for arcname, payload, fmode in entries:
            info = zipfile.ZipInfo(arcname, (2026, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            info.create_system = 3
            info.external_attr = (stat.S_IFREG | fmode) << 16
            archive.writestr(info, payload)
    if tar_gz:
        tar_path = assets / (stem + ".tar.gz")
        with tarfile.open(tar_path, "x:gz") as tar:
            for arcname, payload, fmode in entries:
                import io
                tinfo = tarfile.TarInfo(arcname)
                tinfo.size = len(payload)
                tinfo.mode = fmode
                tinfo.mtime = 1767225600
                tar.addfile(tinfo, io.BytesIO(payload))
    paths = sorted(p for p in assets.iterdir() if p.is_file() and p.name != "SHA256SUMS.txt")
    (assets / "SHA256SUMS.txt").write_text("".join(artifacts.digest(p) + "  " + p.name + "\n" for p in paths), encoding="ascii")
    print(target)
    return target


def collect(directory, output):
    """Combine the two verified platform builds into one release asset set."""
    directory, output = Path(directory), Path(output)
    output.mkdir()
    release = None
    for rid in ("win-x64", "linux-x64"):
        folder = directory / ("bluebird-" + rid)
        manifest = artifacts.read_json(folder / "suite-release.json")
        components = manifest.pop("components")
        if ({item["id"] for item in components} != set(selected_products(rid, True))
                or len(components) != len(selected_products(rid, True))
                or any(item["rid"] != rid for item in components)):
            raise ValueError(f"{rid} has an invalid Suite product set")
        for item in components:
            artifacts.verify_archive(folder / item["asset"], item)
        if release is None:
            release = dict(manifest, components=[])
        elif manifest != {key: value for key, value in release.items() if key != "components"}:
            raise ValueError("Both Suite platforms must have the same release identity")
        release["components"].extend(components)
        for path in sorted(folder.iterdir()):
            if path.name != "suite-release.json":
                target = output / path.name
                if target.exists():
                    raise ValueError(f"Duplicate Suite release asset: {target.name}")
                shutil.copyfile(path, target)
    artifacts.write_json(output / "suite-release.json", release)
    paths = sorted(output.iterdir())
    (output / "SHA256SUMS.txt").write_text(
        "".join(artifacts.digest(path) + "  " + path.name + "\n" for path in paths), encoding="ascii")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("operation", choices=("resolve", "package", "collect"))
    parser.add_argument("--directory", required=True)
    parser.add_argument("--output")
    parser.add_argument("--version")
    parser.add_argument("--verification-only", action="store_true")
    parser.add_argument("--unsigned-preview", action="store_true")
    parser.add_argument("--overrides", default="{}")
    parser.add_argument("--rid", choices=("win-x64", "linux-x64"), default="win-x64")
    parser.add_argument("--mode", choices=("auto", "demo", "suite"), default="auto")
    parser.add_argument("--tar-gz", action="store_true")
    args = parser.parse_args()
    if args.operation == "resolve":
        resolve(args.directory, args.version or "", json.loads(args.overrides or "{}"), args.verification_only,
                rid=args.rid, mode=args.mode, unsigned_preview=args.unsigned_preview)
    elif args.operation == "package":
        package(args.directory, rid=args.rid, mode=args.mode, tar_gz=args.tar_gz)
    else:
        if not args.output:
            parser.error("--output is required for collect")
        collect(args.directory, args.output)
