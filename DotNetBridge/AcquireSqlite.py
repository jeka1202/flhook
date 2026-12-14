"""CI-only acquisition of pinned official SQLite amalgamation (public domain)."""
import hashlib
import io
import pathlib
import urllib.request
import zipfile

version = "3550000"
url = "https://sqlite.org/2026/sqlite-amalgamation-" + version + ".zip"
expected = "d1ae05ff834bde94ce8d795034d3727ea12fae09711b96703539ba580b824214"
request = urllib.request.Request(url, headers={"User-Agent": "FLHook.NET Warehouse build"})
with urllib.request.urlopen(request, timeout=60) as response:
    blob = response.read(12 * 1024 * 1024)
actual = hashlib.sha3_256(blob).hexdigest()
if actual != expected:
    raise SystemExit("SQLite archive SHA3 mismatch: " + actual)
root = pathlib.Path(__file__).resolve().parent / "sqlite-build"
root.mkdir(exist_ok=True)
with zipfile.ZipFile(io.BytesIO(blob)) as archive:
    for name in ("sqlite3.c", "sqlite3.h"):
        (root / name).write_bytes(archive.read("sqlite-amalgamation-" + version + "/" + name))
print("SQLite 3.55.0 source SHA3 verified: " + actual)
