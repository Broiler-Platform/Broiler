import hashlib
from pathlib import Path
import tarfile
import tempfile
import unittest
from unittest.mock import Mock, patch
import zipfile

import desktop


class DesktopPackageTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)

    def make_package(self, rid, entry):
        source = self.root / f"publish-{rid}"
        (source / "locales").mkdir(parents=True)
        (source / "LICENSE").write_bytes(b"license")
        (source / entry).write_bytes(b"launcher")
        (source / "locales" / "data").write_bytes(b"resource")
        (source / "locales" / "Launcher.pdb").write_bytes(b"symbols")
        archive = desktop.package(self.root, rid, "1.2.3-preview.4")
        symbols = next(archive.parent.glob("*-symbols.zip"))
        with zipfile.ZipFile(symbols) as package:
            self.assertEqual(package.read("locales/Launcher.pdb"), b"symbols")
        self.assertEqual((archive.parent / "SHA256SUMS.txt").read_text(), "".join(
            f"{hashlib.sha256(path.read_bytes()).hexdigest()}  {path.name}\n" for path in (archive, symbols)))
        return archive

    def test_windows_zip_has_entry_point_at_root(self):
        archive = self.make_package("win-x64", "Broiler.Launcher.Windows.exe")
        self.assertEqual(archive.name, "Broiler.Launcher-1.2.3-preview.4-win-x64.zip")
        with zipfile.ZipFile(archive) as package:
            self.assertEqual(package.read("Broiler.Launcher.Windows.exe"), b"launcher")
            self.assertEqual(package.read("locales/data"), b"resource")
            self.assertEqual(package.read("LICENSE"), b"license")
            self.assertFalse(any(name.endswith(".pdb") for name in package.namelist()))

    def test_linux_tar_marks_only_launcher_executable(self):
        archive = self.make_package("linux-x64", "Broiler.Launcher.Linux")
        self.assertEqual(archive.name, "Broiler.Launcher-1.2.3-preview.4-linux-x64.tar.gz")
        with tarfile.open(archive, "r:gz") as package:
            self.assertEqual({m.name: m.mode for m in package}, {
                "Broiler.Launcher.Linux": 0o755, "LICENSE": 0o644, "locales/data": 0o644,
            })
            self.assertEqual(package.extractfile("locales/data").read(), b"resource")

    def test_missing_entry_point_fails_before_creating_archive(self):
        with self.assertRaises(FileNotFoundError):
            desktop.package(self.root, "linux-x64", "1.2.3")
        self.assertFalse((self.root / "assets").exists())

    def test_linux_reports_an_exited_launcher_without_waiting_for_a_window(self):
        app = Mock()
        app.poll.return_value = -6
        with patch.object(desktop.subprocess, "run") as search:
            with self.assertRaisesRegex(RuntimeError, r"exit code -6"):
                desktop.wait_for_window(app, "linux-x64")
            search.assert_not_called()
