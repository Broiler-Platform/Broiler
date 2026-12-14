import io
import json
from pathlib import Path
import shutil
import stat
import sys
import tarfile
import tempfile
import unittest
from unittest.mock import patch
import zipfile

SCRIPTS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SCRIPTS))
import office_desktop_demo as demo
import office_artifacts as artifacts


class DesktopSelectionTests(unittest.TestCase):
    def test_collect_joins_both_platforms_and_checks_offline_product_assets(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            for rid in ("win-x64", "linux-x64"):
                folder = root / ("bluebird-" + rid)
                folder.mkdir()
                components = []
                for product in demo.selected_products(rid):
                    package = folder / f"{product}-{rid}.zip"
                    with zipfile.ZipFile(package, "w") as archive:
                        archive.writestr("payload", product.encode())
                    components.append(dict(id=product, rid=rid, asset=package.name,
                                           size=package.stat().st_size, sha256=artifacts.digest(package)))
                artifacts.write_json(folder / "suite-release.json", dict(
                    schemaVersion=1, tag="suite-v0.1.0-bluebird.0", components=components))
            output = root / "assets"
            demo.collect(root, output)
            combined = artifacts.read_json(output / "suite-release.json")
            self.assertEqual(10, len(combined["components"]))
            for component in combined["components"]:
                self.assertIn(component["asset"], (output / "SHA256SUMS.txt").read_text())
            package.write_bytes(b"corrupted")
            with self.assertRaisesRegex(ValueError, "Archive bytes"):
                demo.collect(root, root / "corrupted")

    def release(self, version, draft=False, web=False):
        suffix = "browser-wasm.zip" if web else "win-x64-self-contained.zip"
        return dict(tag_name="writer-v" + version, draft=draft,
                    assets=[dict(name=f"Broiler.Writer-{version}-{suffix}")])

    def test_semantic_preview_order_and_draft_and_web_exclusion(self):
        candidates = [self.release("0.1.0-preview.9"), self.release("0.1.0-preview.10"),
                      self.release("0.1.0-preview.11", draft=True), self.release("0.2.0-preview.1", web=True)]
        self.assertEqual(demo.candidate("writer", candidates)[0], "0.1.0-preview.10")

    def test_explicit_override_is_honored(self):
        rows = [self.release("0.1.0-preview.9"), self.release("0.1.0-preview.10")]
        self.assertEqual(demo.candidate("writer", rows, "writer-v0.1.0-preview.9")[0], "0.1.0-preview.9")
        with self.assertRaises(ValueError):
            demo.candidate("writer", rows, "writer-v0.1.0-preview.8")

    def test_nonsemantic_tags_are_not_candidates(self):
        rows = [self.release("nightly"), self.release("0.1.0-preview.10")]
        self.assertEqual(demo.candidate("writer", rows)[0], "0.1.0-preview.10")

    def test_plate_legacy_archive_is_accepted(self):
        row = dict(tag_name="plate-v0.1.0-preview.2", draft=False,
                   assets=[dict(name="Broiler.Plate-0.1.0-preview.2-win-x64.zip")])
        self.assertEqual(demo.candidate("plate", [row])[0], "0.1.0-preview.2")

    def test_missing_native_assets_and_ambiguous_assets_fail(self):
        with self.assertRaises(ValueError):
            demo.candidate("writer", [self.release("0.1.0-preview.10", web=True)])
        row = dict(tag_name="plate-v0.1.0-preview.2", draft=False, assets=[
            dict(name="Broiler.Plate-0.1.0-preview.2-win-x64.zip"),
            dict(name="Broiler.Plate-0.1.0-preview.2-win-x64-self-contained.zip")])
        with self.assertRaises(ValueError):
            demo.candidate("plate", [row])
    def test_linux_candidate_selection(self):
        def linux_release(version, draft=False):
            suffix = "linux-x64-self-contained.zip"
            return dict(tag_name="writer-v" + version, draft=draft,
                        assets=[dict(name=f"Broiler.Writer-{version}-{suffix}")])

        rows = [linux_release("0.1.0-preview.9"), linux_release("0.1.0-preview.10")]
        self.assertEqual(demo.candidate("writer", rows, rid="linux-x64")[0], "0.1.0-preview.10")

    def test_linux_rejects_missing_linux_artifact(self):
        rows = [self.release("0.1.0-preview.10")]
        with self.assertRaises(ValueError):
            demo.candidate("writer", rows, rid="linux-x64")

    def test_mail_is_included_in_bluebird_on_windows_and_linux(self):
        self.assertEqual({"browser", "mail", "writer", "cell", "plate"}, set(demo.selected_products("win-x64")))
        self.assertEqual({"browser", "mail", "writer", "cell", "plate"}, set(demo.selected_products("linux-x64")))
        self.assertNotIn("mail", demo.selected_products("linux-x64", suite_mode=False))
        self.assertNotIn("fond", demo.PRODUCTS)
        self.assertNotIn("code", demo.PRODUCTS)

    def test_packages_bluebird_online_launcher_for_windows_and_linux(self):
        for rid, exe_name in (("win-x64", "Broiler.Launcher.Windows.exe"), ("linux-x64", "Broiler.Launcher.Linux")):
            with self.subTest(rid=rid), tempfile.TemporaryDirectory() as tmp:
                stage = Path(tmp)
                assets = stage / "release-assets"
                launcher = stage / "launcher"
                assets.mkdir()
                launcher.mkdir()
                (launcher / exe_name).write_bytes(b"native-launcher")
                components = []
                for idx, product in enumerate(demo.selected_products(rid), 1):
                    pkg = assets / f"{product}.zip"
                    entry = artifacts.PRODUCTS[product][1] if rid == "win-x64" else artifacts.LINUX_ENTRY_POINTS[product]
                    with zipfile.ZipFile(pkg, "w") as z:
                        z.writestr(entry, b"app")
                    sha = artifacts.digest(pkg)
                    repo, tag = artifacts.PRODUCTS[product][0], demo.PRODUCTS[product] + f"0.{idx}.0-preview.1"
                    components.append(dict(
                        id=product, version=f"0.{idx}.0-preview.1", repository="Broiler-Platform/" + repo,
                        tag=tag, commit="a" * 40, releaseId=idx, assetId=idx + 10, asset=pkg.name,
                        size=pkg.stat().st_size, sha256=sha, rid=rid, archive="zip", entryPoint=entry,
                        invocation="native", publishMode="self-contained", prerelease=True,
                        sourceRepository="Broiler-Platform/" + repo, sourceTag=tag))
                lock = dict(schemaVersion=1, suite="0.1.0-bluebird.0", codename="Bluebird", suiteProfile="desktop-5",
                            channel="preview", minimumLauncherVersion="0.1.0-bluebird.0", rid=rid,
                            online=True, demo=False, components=components)
                artifacts.write_json(stage / "suite.lock.json", lock)
                manifest = dict(schemaVersion=1, officeVersion="0.1.0-bluebird.0", suiteVersion="0.1.0-bluebird.0",
                                codename="Bluebird", channel="preview", tag="suite-v0.1.0-bluebird.0",
                                commit="b" * 40, minimumLauncherVersion="0.1.0-bluebird.0",
                                demo=False, online=True, components=components)
                artifacts.write_json(assets / "suite-release.json", manifest)
                out = demo.package(stage, rid=rid, mode="suite", tar_gz=True)
                self.assertEqual(f"Broiler-Platform-Suite-0.1.0-bluebird.0-{rid}-online.zip", out.name)
                self.assertTrue((assets / f"Broiler-Platform-Suite-0.1.0-bluebird.0-{rid}-online.tar.gz").is_file())
                with zipfile.ZipFile(out) as z:
                    self.assertIn("suite-release.json", z.namelist())
                    self.assertIn(exe_name, z.namelist())
                    if rid == "linux-x64":
                        self.assertEqual(0o755, (z.getinfo(exe_name).external_attr >> 16) & 0o777)

