"""Package a standalone desktop publish and exercise the extracted app on its native runner."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import tarfile
import tempfile
import time
import zipfile

from archive_release_symbols import archive_symbols


ENTRY_POINTS = {"win-x64": "Broiler.Launcher.Windows.exe", "linux-x64": "Broiler.Launcher.Linux"}


def package(root, rid, version):
    source = root / f"publish-{rid}"
    entry = ENTRY_POINTS[rid]
    for name in (entry, "LICENSE"):
        if not (source / name).is_file():
            raise FileNotFoundError(source / name)
    assets = root / "assets"
    assets.mkdir(exist_ok=True)
    stem = f"Broiler.Launcher-{version}-{rid}"
    symbols = assets / (stem + "-symbols.zip")
    archive_symbols(source, symbols)
    if rid == "win-x64":
        archive = assets / (stem + ".zip")
        with zipfile.ZipFile(archive, "x", zipfile.ZIP_DEFLATED) as output:
            for path in sorted(source.rglob("*")):
                if path.is_file():
                    output.write(path, path.relative_to(source))
    else:
        archive = assets / (stem + ".tar.gz")
        with tarfile.open(archive, "x:gz") as output:
            for path in sorted(source.rglob("*")):
                if path.is_file():
                    info = output.gettarinfo(str(path), arcname=path.relative_to(source).as_posix())
                    info.mode = 0o755 if info.name == entry else 0o644
                    with path.open("rb") as stream:
                        output.addfile(info, stream)
    checksums = []
    for path in (archive, symbols):
        if path.is_file():
            with path.open("rb") as stream:
                digest = hashlib.file_digest(stream, "sha256").hexdigest()
            checksums.append(f"{digest}  {path.name}\n")
    (assets / "SHA256SUMS.txt").write_text("".join(checksums), encoding="ascii", newline="\n")
    return archive


def wait_for_window(app, rid):
    title = "Broiler Platform Suite"
    deadline = time.monotonic() + 20
    if rid == "linux-x64":
        # Each job runs on its own Xvfb display.
        while time.monotonic() < deadline and app.poll() is None:
            search = subprocess.run(["xdotool", "search", "--onlyvisible", "--name", f"^{title}$"],
                                    stdout=subprocess.DEVNULL, timeout=2)
            if search.returncode == 0:
                break
            time.sleep(0.2)
        else:
            raise RuntimeError(f"No Launcher window appeared (exit code {app.poll()})")
    else:
        import ctypes
        from ctypes import wintypes

        user32 = ctypes.WinDLL("user32")
        user32.FindWindowW.restype = wintypes.HWND
        owner = wintypes.DWORD()
        while time.monotonic() < deadline and app.poll() is None:
            # A startup error dialog can have the same title as the main window.
            window = wintypes.HWND(user32.FindWindowW("BroilerGraphicsDirect2DWindow", title))
            if window and user32.IsWindowVisible(window):
                user32.GetWindowThreadProcessId(window, ctypes.byref(owner))
                if owner.value == app.pid:
                    break
            time.sleep(0.2)
        else:
            raise RuntimeError(f"No Launcher window appeared (exit code {app.poll()})")
    try:
        code = app.wait(timeout=3)
    except subprocess.TimeoutExpired:
        return
    raise RuntimeError(f"Launcher window exited early with code {code}")


def smoke_test(archive, rid, version):
    with tempfile.TemporaryDirectory() as folder:
        if rid == "win-x64":
            with zipfile.ZipFile(archive) as package_file:
                package_file.extractall(folder)
        else:
            with tarfile.open(archive) as package_file:
                package_file.extractall(folder, filter="data")
        # Never chmod after extraction. Executing the app must work straight from the archive.
        exe = Path(folder) / ENTRY_POINTS[rid]
        for option, marker in (("--help", b"Usage:"), ("--list", b"Broiler Writer")):
            text = subprocess.check_output([exe, option], cwd=folder, timeout=30)
            if marker not in text:
                raise RuntimeError(f"Unexpected {option} output: {text!r}")
        info = json.loads(subprocess.check_output([exe, "--office-package-info"], cwd=folder, timeout=30))
        flags = ("demo", "allInOne", "onlineSuite", "nativeAot")
        if info["version"].split("+")[0] != version or any(info[key] for key in flags):
            raise RuntimeError(f"Unexpected Launcher build: {info}")
        with subprocess.Popen([exe], cwd=folder) as app:
            try:
                wait_for_window(app, rid)
            finally:
                if app.poll() is None:
                    app.kill()
    print(f"Verified {archive.name}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    parser.add_argument("rid", choices=ENTRY_POINTS)
    parser.add_argument("version")
    args = parser.parse_args()
    smoke_test(package(args.root, args.rid, args.version), args.rid, args.version)
