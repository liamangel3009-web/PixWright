"""Create portable and source ZIP archives plus SHA256SUMS.txt for the PixWright release."""
from __future__ import annotations

import hashlib
import os
import time
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DIST = ROOT / "dist"
APP_DIR = DIST / "PixWright"
PORTABLE_ZIP = DIST / "PixWright-1.0.0-win-x64-portable.zip"
SOURCE_ZIP = DIST / "PixWright-1.0.0-source.zip"
MSIX = DIST / "PixWright-1.0.0.0-x64.msix"
EXE = APP_DIR / "PixWright.exe"

SOURCE_ITEMS = ["PixWright.sln", "README.md", ".gitignore", "src", "tests", "tools", "packaging", "docs", "assets", "samples", "site"]
EXCLUDE_DIR_NAMES = {"bin", "obj", ".vs", "__pycache__", "test-artifacts", "dist", "stage", "dev-cert", ".git"}
EXCLUDE_SUFFIXES = {".pyc", ".pyo", ".user", ".suo", ".pfx", ".cer", ".nupkg"}


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def make_portable_zip() -> None:
    if PORTABLE_ZIP.exists():
        PORTABLE_ZIP.unlink()
    files = sorted(p for p in APP_DIR.rglob("*") if p.is_file())
    with zipfile.ZipFile(PORTABLE_ZIP, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        for p in files:
            arc = p.relative_to(APP_DIR).as_posix()
            zf.write(p, arc)
    print(f"Portable ZIP: {PORTABLE_ZIP.name} ({PORTABLE_ZIP.stat().st_size / 1_048_576:.2f} MB, {len(files)} files)")


def iter_source_files():
    for item in SOURCE_ITEMS:
        path = ROOT / item
        if not path.exists():
            continue
        if path.is_file():
            yield path
            continue
        for dirpath, dirnames, filenames in os.walk(path):
            dirnames[:] = sorted(d for d in dirnames if d not in EXCLUDE_DIR_NAMES)
            for name in sorted(filenames):
                file_path = Path(dirpath) / name
                if file_path.suffix.lower() in EXCLUDE_SUFFIXES:
                    continue
                yield file_path


def make_source_zip() -> None:
    if SOURCE_ZIP.exists():
        SOURCE_ZIP.unlink()
    count = 0
    with zipfile.ZipFile(SOURCE_ZIP, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        for p in iter_source_files():
            arc = "PixWright-1.0.0-source/" + p.relative_to(ROOT).as_posix()
            zf.write(p, arc)
            count += 1
    print(f"Source ZIP:   {SOURCE_ZIP.name} ({SOURCE_ZIP.stat().st_size / 1_048_576:.2f} MB, {count} files)")


def write_checksums() -> None:
    entries = [
        ("PixWright/PixWright.exe", EXE),
        ("PixWright-1.0.0.0-x64.msix", MSIX),
        ("PixWright-1.0.0-win-x64-portable.zip", PORTABLE_ZIP),
        ("PixWright-1.0.0-source.zip", SOURCE_ZIP),
    ]
    lines = []
    for rel, path in entries:
        if not path.exists():
            raise FileNotFoundError(path)
        lines.append(f"{sha256(path)}  {rel}")
    (DIST / "SHA256SUMS.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("SHA256SUMS.txt:")
    for line in lines:
        print("  " + line)


def main() -> None:
    for p in (EXE, MSIX):
        if not p.exists():
            raise SystemExit(f"Missing required artefact: {p}")
    make_portable_zip()
    make_source_zip()
    write_checksums()


if __name__ == "__main__":
    main()
