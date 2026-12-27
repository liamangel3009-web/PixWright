"""Verify SHA256SUMS.txt and the portable/source ZIP archives."""
from __future__ import annotations

import hashlib
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DIST = ROOT / "dist"


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def main() -> int:
    ok = True
    print("Artifacts in dist:")
    for p in sorted(DIST.iterdir()):
        if p.is_file():
            print(f"  {p.name:42s} {p.stat().st_size / 1_048_576:7.2f} MB")
        else:
            count = sum(1 for _ in p.rglob("*") if _.is_file())
            print(f"  {p.name + '/':42s} {count} files")

    print("\nChecksums:")
    for line in (DIST / "SHA256SUMS.txt").read_text(encoding="utf-8").splitlines():
        expected, rel = line.split("  ", 1)
        path = DIST / rel
        actual = sha256(path)
        match = actual == expected
        ok &= match
        print(f"  {'OK ' if match else 'BAD'} {rel} [{actual[:16]}...]")

    for name in ("PixWright-1.0.0-win-x64-portable.zip", "PixWright-1.0.0-source.zip"):
        path = DIST / name
        print(f"\n{name}:")
        with zipfile.ZipFile(path) as zf:
            bad = zf.testzip()
            ok &= bad is None
            names = zf.namelist()
            print(f"  entries={len(names)} integrity={'OK' if bad is None else 'BAD: ' + str(bad)}")
            if "portable" in name:
                for n in names:
                    print("   -", n)
            else:
                tops = sorted({n.split("/")[1] for n in names if len(n.split("/")) > 1})
                print("  top-level:", ", ".join(tops))
                bad_entries = [n for n in names if any(seg in ("bin", "obj", "test-artifacts", "dist", "stage", "dev-cert") for seg in n.split("/"))]
                print("  excluded build/test paths present:", len(bad_entries))
                ok &= len(bad_entries) == 0

    print("\nRESULT:", "ALL OK" if ok else "PROBLEMS FOUND")
    return 0 if ok else 1


if __name__ == "__main__":
    raise SystemExit(main())
