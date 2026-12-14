import copy
import importlib.util
import json
from pathlib import Path
import stat
import sys
import tempfile
import unittest
from unittest.mock import patch
import zipfile

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import office_artifacts as office


class OfficeArtifactsTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="broiler-artifact-test-")
        self.root = Path(self.temp.name)
        self.cache = self.root / "cache"
        self.cache.mkdir()
        self.lock = dict(schemaVersion=1, suite="1.0.0-demo.9", channel="preview",
                         minimumLauncherVersion="0.1.0-demo.1", components=[])
        for index, (product, (repository, entry)) in enumerate(office.PRODUCTS.items(), 1):
            archive = self.root / (product + ".zip")
            with zipfile.ZipFile(archive, "w") as output:
                output.writestr(entry, ("unchanged-" + product).encode())
                if product == "boss":
                    output.writestr("wwwroot/index.html", "fixture")
            sha = office.digest(archive)
            archive.rename(self.cache / (sha + ".zip"))
            self.lock["components"].append(dict(id=product, version=f"0.{index}.0-preview.1",
                repository="Broiler-Platform/" + repository, tag=product + "-v0.1.0-preview.1",
                commit="a" * 40, releaseId=index, assetId=index + 100,
                asset=product + ".zip", size=(self.cache / (sha + ".zip")).stat().st_size,
                sha256=sha, rid="win-x64", archive="zip", entryPoint=entry, invocation="native",
                publishMode="self-contained", prerelease=True))
        self.lock_path = self.root / "office.lock.json"
        office.write_json(self.lock_path, self.lock)

    def tearDown(self):
        self.assertTrue(self.root.resolve().is_relative_to(Path(tempfile.gettempdir()).resolve()))
        self.assertTrue(self.root.name.startswith("broiler-artifact-test-"))
        self.temp.cleanup()

    def test_assembles_linux_office_suite_with_linux_artifacts(self):
        linux_lock = dict(schemaVersion=1, suite="1.0.0-demo.9", channel="preview",
                          minimumLauncherVersion="0.1.0-demo.1", rid="linux-x64", components=[])
        for index, product in enumerate(["launcher", "boss", "browser", "writer", "cell", "plate"], 1):
            entry = office.LINUX_ENTRY_POINTS[product]
            archive = self.root / (product + "-linux.zip")
            with zipfile.ZipFile(archive, "w") as output:
                output.writestr(entry, ("linux-" + product).encode())
                if product == "boss":
                    output.writestr("wwwroot/index.html", "fixture")
            sha = office.digest(archive)
            archive.rename(self.cache / (sha + ".zip"))
            linux_lock["components"].append(dict(id=product, version=f"0.{index}.0-preview.1",
                repository="Broiler-Platform/" + office.PRODUCTS[product][0], tag=product + "-v0.1.0-preview.1",
                commit="a" * 40, releaseId=index + 200, assetId=index + 300,
                asset=product + "-linux.zip", size=(self.cache / (sha + ".zip")).stat().st_size,
                sha256=sha, rid="linux-x64", archive="zip", entryPoint=entry, invocation="native",
                publishMode="self-contained", prerelease=True))
        lock_path = self.root / "office.lock.linux.json"
        office.write_json(lock_path, linux_lock)
        with patch.object(office, "api", side_effect=AssertionError("offline fixtures must not use the network")):
            archive = office.assemble(lock_path, self.root / "out-linux", self.cache, "c" * 40, offline=True)
        self.assertTrue(archive.is_file())
        self.assertEqual("Broiler-Office-1.0.0-demo.9-linux-x64.zip", archive.name)
        with zipfile.ZipFile(archive) as bundle:
            start_script = bundle.read("Broiler-Office-1.0.0-demo.9-linux-x64/start-broiler-office.sh").decode()
            self.assertIn("Broiler.Launcher.Linux", start_script)

    def test_assembles_independent_versions_and_preserves_every_archive_byte(self):
        with patch.object(office, "api", side_effect=AssertionError("offline fixtures must not use the network")):
            archive = office.assemble(self.lock_path, self.root / "out", self.cache, "b" * 40, offline=True)
        self.assertTrue(archive.is_file())
        assets = archive.parent
        manifest = office.read_json(assets / "office-release.json")
        self.assertEqual(self.lock["suite"], manifest["officeVersion"])
        self.assertEqual(7, len({p["version"] for p in manifest["components"]}))
        for pin in self.lock["components"]:
            self.assertEqual(pin["sha256"], office.digest(assets / pin["asset"]))
            with zipfile.ZipFile(archive) as bundle:
                exact = bundle.read("Broiler-Office-1.0.0-demo.9-win-x64/packages/" + pin["asset"])
                self.assertEqual((self.cache / (pin["sha256"] + ".zip")).read_bytes(), exact)
        info = office.read_json(assets / "BUILD-INFO.json")
        self.assertTrue(info["artifactFirst"])
        self.assertTrue(info["offlineRehearsal"])
        self.assertEqual(office.digest(self.lock_path), info["lockSha256"])
        catalog = office.read_json(assets / "downloads.json")
        self.assertEqual("suite-approved-lock", catalog["compatibilityPolicy"])
        self.assertEqual(office.digest(archive), catalog["suite"]["sha256"])
        self.assertEqual({p["version"] for p in self.lock["components"]}, {p["version"] for p in catalog["components"]})

    def test_excluded_experimental_products_are_rejected(self):
        for excluded in ("fond", "fonds", "code"):
            bad_lock = copy.deepcopy(self.lock)
            bad_lock["components"].append(dict(bad_lock["components"][0], id=excluded, repository="Broiler-Platform/Broiler." + excluded.title()))
            with self.subTest(excluded=excluded), self.assertRaisesRegex(ValueError, "Excluded"):
                office.validate_lock(bad_lock)

    def test_bluebird_five_product_suite_assembles_without_boss(self):
        suite_lock = dict(schemaVersion=1, suite="0.1.0-bluebird.0", codename="Bluebird",
                          suiteProfile="desktop-5", channel="preview",
                          minimumLauncherVersion="0.1.0-bluebird.0", components=[
                              p for p in self.lock["components"] if p["id"] != "boss"
                          ])
        lock_path = self.root / "suite.lock.json"
        office.write_json(lock_path, suite_lock)
        with patch.object(office, "api", side_effect=AssertionError("offline fixtures must not use the network")):
            archive = office.assemble(lock_path, self.root / "out-bluebird", self.cache, "d" * 40, offline=True)
        self.assertEqual("Broiler-Platform-Suite-0.1.0-bluebird.0-win-x64.zip", archive.name)
        manifest = office.read_json(archive.parent / "suite-release.json")
        self.assertEqual("Bluebird", manifest["codename"])
        self.assertEqual("suite-v0.1.0-bluebird.0", manifest["tag"])
        self.assertEqual({"launcher", "browser", "mail", "writer", "cell", "plate"}, {p["id"] for p in manifest["components"]})
        with zipfile.ZipFile(archive) as bundle:
            self.assertFalse(any(name.endswith(".zip") for name in bundle.namelist()))
        for pin in manifest["components"]:
            self.assertEqual(pin["sha256"], office.digest(archive.parent / pin["asset"]))

    def test_bluebird_uses_prebuilt_launcher_and_preserves_offline_assets(self):
        suite = copy.deepcopy(self.lock)
        suite.update(suite="0.1.0-bluebird.0", suiteProfile="desktop-5", online=True, demo=True)
        suite["components"] = [pin for pin in suite["components"] if pin["id"] not in {"launcher", "boss"}]
        office.write_json(self.lock_path, suite)
        launcher = self.root / office.PRODUCTS["launcher"][1]
        launcher.write_bytes(b"native launcher")
        archive = office.assemble(self.lock_path, self.root / "suite", self.cache, "d" * 40,
                                  offline=True, launcher=launcher)
        with zipfile.ZipFile(archive) as bundle:
            executable = f"Broiler-Platform-Suite-0.1.0-bluebird.0-win-x64/launcher/{launcher.name}"
            self.assertEqual(b"native launcher", bundle.read(executable))
            self.assertFalse(any(name.endswith(".zip") for name in bundle.namelist()))
        manifest = office.read_json(archive.parent / "suite-release.json")
        self.assertFalse(manifest["online"])
        for pin in suite["components"]:
            self.assertEqual(pin["sha256"], office.digest(archive.parent / pin["asset"]))

    def test_bluebird_linux_suite_assembles_mail_without_boss(self):
        linux_suite = dict(schemaVersion=1, suite="0.1.0-bluebird.0", codename="Bluebird",
                           suiteProfile="desktop-5", channel="preview", rid="linux-x64",
                           minimumLauncherVersion="0.1.0-bluebird.0", components=[])
        for index, product in enumerate(["launcher", "browser", "mail", "writer", "cell", "plate"], 1):
            entry = office.LINUX_ENTRY_POINTS[product]
            archive = self.root / ("bluebird-" + product + "-linux.zip")
            with zipfile.ZipFile(archive, "w") as output:
                output.writestr(entry, ("linux-" + product).encode())
            sha = office.digest(archive)
            archive.rename(self.cache / (sha + ".zip"))
            linux_suite["components"].append(dict(id=product, version=f"0.{index}.0-preview.1",
                repository="Broiler-Platform/" + office.PRODUCTS[product][0], tag=product + "-v0.1.0-preview.1",
                commit="a" * 40, releaseId=index + 400, assetId=index + 500,
                asset=archive.name, size=(self.cache / (sha + ".zip")).stat().st_size,
                sha256=sha, rid="linux-x64", archive="zip", entryPoint=entry, invocation="native",
                publishMode="self-contained", prerelease=True))
        lock_path = self.root / "suite.linux.lock.json"
        office.write_json(lock_path, linux_suite)
        with patch.object(office, "api", side_effect=AssertionError("offline fixtures must not use the network")):
            archive = office.assemble(lock_path, self.root / "out-bluebird-linux", self.cache, "e" * 40, offline=True, tar_gz=True)
        self.assertEqual("Broiler-Platform-Suite-0.1.0-bluebird.0-linux-x64.zip", archive.name)
        manifest = office.read_json(archive.parent / "suite-release.json")
        self.assertEqual({"launcher", "browser", "mail", "writer", "cell", "plate"}, {p["id"] for p in manifest["components"]})
        self.assertFalse(manifest["demo"])
        self.assertTrue((archive.parent / "Broiler-Platform-Suite-0.1.0-bluebird.0-linux-x64.tar.gz").is_file())
        with zipfile.ZipFile(archive) as bundle:
            entry = bundle.getinfo("Broiler-Platform-Suite-0.1.0-bluebird.0-linux-x64/products/mail/Broiler.Mail.Linux")
            self.assertEqual(0o755, (entry.external_attr >> 16) & 0o777)

    def test_missing_component_never_falls_back_to_build_or_latest(self):
        self.lock["components"].pop()
        with self.assertRaisesRegex(ValueError, "missing"):
            office.validate_lock(self.lock)
        office.validate_lock(self.lock, allow_incomplete=True)

    def test_duplicate_and_unknown_repository_are_rejected(self):
        self.lock["components"][0]["repository"] = "Other/Launcher"
        with self.assertRaisesRegex(ValueError, "repository"):
            office.validate_lock(self.lock)
        self.lock["components"][0] = copy.deepcopy(self.lock["components"][1])
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            office.validate_lock(self.lock)

    def test_stable_cannot_approve_preview_components(self):
        self.lock["suite"], self.lock["channel"] = "1.0.0", "stable"
        with self.assertRaisesRegex(ValueError, "Stable"):
            office.validate_lock(self.lock)

    def test_corrupted_cache_is_rejected_before_assembly(self):
        pin = self.lock["components"][0]
        with (self.cache / (pin["sha256"] + ".zip")).open("ab") as output:
            output.write(b"tamper")
        with self.assertRaisesRegex(ValueError, "Archive bytes"):
            office.assemble(self.lock_path, self.root / "out", self.cache, "b" * 40, offline=True)
        self.assertFalse((self.root / "out").exists())

    def malicious_zip(self, names, mode=None):
        archive = self.root / "malicious.zip"
        with zipfile.ZipFile(archive, "w") as output:
            for name in names:
                entry = zipfile.ZipInfo(name)
                if mode is not None:
                    entry.create_system = 3
                    entry.external_attr = mode << 16
                output.writestr(entry, "fixture")
        # Python's Windows ZIP writer normalizes backslashes; patch the fixture's
        # equal-length filename bytes to exercise an actual malicious ZIP.
        raw = archive.read_bytes()
        for name in names:
            if "\\" in name:
                raw = raw.replace(name.replace("\\", "/").encode(), name.encode())
        archive.write_bytes(raw)
        return archive

    def test_archive_escapes_aliases_and_receipts_are_rejected(self):
        for index, name in enumerate(("../outside", "C:/outside", "/outside", "a\\b", "a/../b", "a/./b", "a//b", "CON.exe", "a. /x", ".office-receipt.json", "a/.office-receipt.json", ".suite-receipt.json", "a/.suite-receipt.json")):
            with self.subTest(name=name), self.assertRaises(ValueError):
                office.extract(self.malicious_zip([name]), self.root / ("extract" + str(index)))

    def test_links_case_collisions_and_file_directory_collisions_are_rejected(self):
        with self.assertRaises(ValueError):
            office.extract(self.malicious_zip(["link"], stat.S_IFLNK | 0o777), self.root / "link-out")
        with self.assertRaises(ValueError):
            office.extract(self.malicious_zip(["a.dll", "A.dll"]), self.root / "case-out")
        with self.assertRaises(ValueError):
            office.extract(self.malicious_zip(["dir", "dir/child"]), self.root / "collision-out")

    def test_online_cache_still_verifies_release_ids_and_immutable_tag(self):
        pin = self.lock["components"][0]
        release = dict(draft=False, tag_name=pin["tag"], prerelease=True, assets=[dict(
            id=pin["assetId"], name=pin["asset"], size=pin["size"], digest="sha256:" + pin["sha256"],
            browser_download_url="https://github.com/" + pin["repository"] + "/releases/download/" + pin["tag"] + "/" + pin["asset"])])
        with patch.object(office, "api", return_value=release), patch.object(office, "resolve_commit", return_value=pin["commit"]):
            self.assertTrue(office.acquire(pin, self.cache).is_file())
        for changed in ("tag", "asset", "draft"):
            broken = copy.deepcopy(release)
            if changed == "draft": broken["draft"] = True
            if changed == "asset": broken["assets"][0]["id"] += 1
            with patch.object(office, "api", return_value=broken), patch.object(office, "resolve_commit", return_value="b" * 40 if changed == "tag" else pin["commit"]), self.assertRaises(ValueError):
                office.acquire(pin, self.cache)

    def test_no_product_compiler_or_latest_endpoint_in_assembler(self):
        source = Path(office.__file__).read_text()
        self.assertNotIn("subprocess", source)
        self.assertNotIn("releases/latest", source)
        self.assertNotIn("dotnet publish", source)

    def test_suite_envelope_is_reproducible_for_the_same_lock_and_integrator(self):
        first = office.assemble(self.lock_path, self.root / "first", self.cache, "b" * 40, offline=True)
        second = office.assemble(self.lock_path, self.root / "second", self.cache, "b" * 40, offline=True)
        self.assertEqual(office.digest(first), office.digest(second))

    def test_minimum_launcher_and_semantic_prerelease_comparison(self):
        self.assertGreater(office.compare_versions("1.0.0-preview.10", "1.0.0-preview.9"), 0)
        self.assertGreater(office.compare_versions("1.0.0", "1.0.0-preview.99"), 0)
        self.assertEqual(office.compare_versions("1.0.0+one", "1.0.0+two"), 0)
        self.lock["minimumLauncherVersion"] = "99.0.0"
        with self.assertRaisesRegex(ValueError, "launcher"):
            office.validate_lock(self.lock)

    def test_component_producer_manifest_hashes_existing_desktop_and_web_assets(self):
        path = Path(office.__file__).resolve().parent.parent / "eng/write-component-manifest.py"
        spec = importlib.util.spec_from_file_location("component_manifest", path)
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        output = self.root / "producer"
        output.mkdir()
        for name in ("Broiler.Writer-1.0.0-preview.1-win-x64-self-contained.zip", "Broiler.Writer-1.0.0-preview.1-browser-wasm.zip"):
            (output / name).write_bytes(b"existing archive bytes")
        args = [str(path), "--directory", str(output), "--product", "writer", "--version", "1.0.0-preview.1",
                "--repository", "Broiler-Platform/Broiler.Writer", "--tag", "writer-v1.0.0-preview.1", "--commit", "a" * 40, "--self-contained-mode", "native-aot"]
        with patch.object(sys, "argv", args):
            module.main()
        manifest = office.read_json(output / "component-release.json")
        self.assertEqual({"writer", "writer-web"}, {p["id"] for p in manifest["artifacts"]})
        for pin in manifest["artifacts"]:
            self.assertEqual(office.digest(output / pin["asset"]), pin["sha256"])
            self.assertEqual(b"existing archive bytes", (output / pin["asset"]).read_bytes())

    def test_component_producer_manifest_hashes_mail_assets(self):
        path = Path(office.__file__).resolve().parent.parent / "eng/write-component-manifest.py"
        spec = importlib.util.spec_from_file_location("component_manifest", path)
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        output = self.root / "producer-mail"
        output.mkdir()
        for name in ("Broiler.Mail-2.0.0-preview.1-win-x64-self-contained.zip", "Broiler.Mail-2.0.0-preview.1-win-arm64-framework-dependent.zip"):
            (output / name).write_bytes(b"existing mail archive bytes")
        args = [str(path), "--directory", str(output), "--product", "mail", "--version", "2.0.0-preview.1",
                "--repository", "Broiler-Platform/Broiler.Mail", "--tag", "mail-v2.0.0-preview.1", "--commit", "a" * 40, "--self-contained-mode", "native-aot"]
        with patch.object(sys, "argv", args):
            module.main()
        manifest = office.read_json(output / "component-release.json")
        self.assertEqual({"win-x64", "win-arm64"}, {p["rid"] for p in manifest["artifacts"]})
        self.assertEqual({"mail"}, {p["id"] for p in manifest["artifacts"]})
        self.assertEqual({"Broiler.Mail.Windows.exe"}, {p["entryPoint"] for p in manifest["artifacts"]})

    def test_root_licensing_governance_and_sbom_audit_passes(self):
        import audit_licensing
        root = Path(office.__file__).resolve().parent.parent
        sbom = audit_licensing.audit(root, write_sbom=False)
        self.assertEqual("CycloneDX", sbom["bomFormat"])
        names = {c["name"] for c in sbom["components"]}
        self.assertIn("Broiler Platform Suite - Browser", names)
        self.assertIn("Broiler Platform Suite - Mail", names)
        self.assertFalse(any("fond" in n.lower() or "broiler.code" in n.lower() for n in names))

    def test_producer_contract_is_identical_in_each_independent_repository(self):
        root = Path(office.__file__).resolve().parent.parent
        # Windows checkouts can use different line endings across repositories.
        contract = (root / "eng/write-component-manifest.py").read_text(encoding="utf-8")
        for repository in ("Broiler.Browser", "Broiler.Mail", "Broiler.Writer", "Broiler.Cells", "Broiler.Plate"):
            with self.subTest(repository=repository):
                producer = (root / repository / "eng/write-component-manifest.py").read_text(encoding="utf-8")
                self.assertEqual(contract, producer)


if __name__ == "__main__":
    unittest.main()
