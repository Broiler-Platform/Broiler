"""Move debug symbols from a staged product into a separate release ZIP."""

import argparse
from pathlib import Path
import zipfile


def archive_symbols(source, target):
    if not source.is_dir():
        raise ValueError(f"Missing product directory: {source}")
    files = sorted(path for path in source.rglob("*") if path.is_file())
    archives = (".zip", ".7z", ".rar", ".tar", ".tar.gz", ".tar.xz", ".tar.bz2",
                ".tgz", ".apk", ".aab", ".jar", ".nupkg", ".snupkg")
    for path in files:
        if path.name.casefold().endswith(archives):
            raise ValueError(f"Nested archive in publish output: {path}")
    symbols = [path for path in files if path.suffix.casefold() in {".pdb", ".dbg"}]
    if not symbols:
        return
    target.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(target, "x", zipfile.ZIP_DEFLATED) as archive:
        for path in symbols:
            archive.write(path, path.relative_to(source).as_posix())
    for path in symbols:
        path.unlink()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("target", type=Path)
    args = parser.parse_args()
    archive_symbols(args.source, args.target)
