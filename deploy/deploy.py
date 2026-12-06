#!/usr/bin/env python3
"""Publishes Headroom and uploads it to the cPanel host over FTPS (ADR-0016).

Runs in GitHub Actions after CI passes on main (.github/workflows/deploy.yml), or by hand:

    deploy/deploy.py               # dotnet publish -c Release, then upload
    deploy/deploy.py --no-publish  # upload the last publish again
    deploy/deploy.py --dry-run     # show what would be uploaded and removed

The password comes from HEADROOM_FTP_PASSWORD (in Actions: the repository secret of that name)
or from ~/.netrc (machine ftp.steigis.ch login headroom@steigis.ch password ...); it is never
stored in the repository.

Order matters for visitors arriving during an upload: all assets first, then the files that point
at them (service-worker-assets.js, service-worker.js, index.html), each written under a temporary
name and renamed. Afterwards _framework files of older versions are removed, and the live site is checked.
"""
import argparse
import ftplib
import netrc
import os
import re
import secrets
import subprocess
import sys
import time
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PUBLISH = ROOT / "deploy" / ".publish"
HOST = os.environ.get("HEADROOM_FTP_HOST", "ftp.steigis.ch")
USER = os.environ.get("HEADROOM_FTP_USER", "headroom@steigis.ch")
SITE = os.environ.get("HEADROOM_SITE", "https://headroom.steigis.ch")
# Written last, in this order: each one refers to files uploaded before it.
LAST = [".htaccess", "service-worker-assets.js", "service-worker.js", "index.html"]
FINGERPRINT = re.compile(r"\.[a-z0-9]{10}\.[a-z]+(\.br|\.gz)?$")


def password():
    if os.environ.get("HEADROOM_FTP_PASSWORD"):
        return os.environ["HEADROOM_FTP_PASSWORD"]
    try:
        entry = netrc.netrc().authenticators(HOST)
    except (FileNotFoundError, netrc.NetrcParseError) as error:
        sys.exit(f"No FTP password: set HEADROOM_FTP_PASSWORD or add {HOST} to ~/.netrc ({error})")
    if not entry or entry[0] != USER:
        sys.exit(f"~/.netrc has no entry 'machine {HOST} login {USER}'")
    return entry[2]


def connect():
    ftp = ftplib.FTP_TLS(HOST, timeout=60)
    ftp.login(USER, password())
    ftp.prot_p()  # encrypt the data connections too
    return ftp


def local_files(root):
    files = {}
    for path in sorted(root.rglob("*")):
        if path.is_file():
            files[path.relative_to(root).as_posix()] = path
    files[".htaccess"] = ROOT / "deploy" / "htaccess"
    return files


def remote_files(ftp, directory=""):
    """Path -> size of every file below directory (MLSD)."""
    found = {}
    for name, facts in ftp.mlsd(directory or ".", facts=["type", "size"]):
        if name in (".", ".."):
            continue
        path = f"{directory}/{name}" if directory else name
        if facts.get("type") == "dir":
            found.update(remote_files(ftp, path))
        elif facts.get("type") == "file":
            found[path] = int(facts.get("size", -1))
    return found


def ensure_dirs(ftp, path, made):
    parts = path.split("/")[:-1]
    for i in range(1, len(parts) + 1):
        directory = "/".join(parts[:i])
        if directory not in made:
            try:
                ftp.mkd(directory)
            except ftplib.error_perm:
                pass  # exists
            made.add(directory)


def upload(ftp, path, source, made):
    ensure_dirs(ftp, path, made)
    temporary = f"{path}.uploading"
    with open(source, "rb") as handle:
        ftp.storbinary(f"STOR {temporary}", handle)
    ftp.rename(temporary, path)


def check_mapping(ftp):
    """Makes sure the FTP root is the site's document root before anything is written."""
    token = secrets.token_hex(8)
    name = f"deploy-check-{token}.txt"
    from io import BytesIO
    ftp.storbinary(f"STOR {name}", BytesIO(token.encode()))
    try:
        with urllib.request.urlopen(f"{SITE}/{name}", timeout=20) as response:
            served = response.read().decode()
    except Exception as error:  # noqa: BLE001 - any failure means the mapping is unknown
        served = repr(error)
    finally:
        ftp.delete(name)
    if served != token:
        sys.exit(f"The FTP root is not served at {SITE}/ (got {served[:80]!r}); nothing uploaded.")


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--no-publish", action="store_true", help="upload the last publish again")
    parser.add_argument("--dry-run", action="store_true", help="only list what would change")
    args = parser.parse_args()

    if not args.no_publish:
        print("Publishing (Release)…")
        subprocess.run(["dotnet", "publish", str(ROOT / "src" / "Headroom.Web"), "-c", "Release", "-o", str(PUBLISH)],
                       check=True, stdout=subprocess.DEVNULL)
    wwwroot = PUBLISH / "wwwroot"
    if not (wwwroot / "index.html").exists():
        sys.exit(f"No publish in {wwwroot}; run without --no-publish.")
    if "#[.{fingerprint}]" in (wwwroot / "index.html").read_text():
        sys.exit("index.html still has asset placeholders; publish with a build (no --no-build).")

    local = local_files(wwwroot)
    ftp = connect()
    print(f"Connected to {HOST} as {USER}.")
    if not args.dry_run:
        check_mapping(ftp)
    remote = remote_files(ftp)

    first = [p for p in local if p not in LAST]
    # Fingerprinted files never change under the same name: skip them when they are already there.
    unchanged = [p for p in first if FINGERPRINT.search(p) and remote.get(p) == local[p].stat().st_size]
    todo = [p for p in first if p not in unchanged] + [p for p in LAST if p in local]
    stale = sorted(p for p in remote if p.startswith("_framework/") and p not in local)
    leftovers = sorted(p for p in remote if p.endswith(".uploading"))
    size = sum(local[p].stat().st_size for p in todo)
    print(f"{len(todo)} files to upload ({size / 1e6:.1f} MB), {len(unchanged)} unchanged, {len(stale)} old files to remove.")
    if args.dry_run:
        for p in todo:
            print(f"  + {p}")
        for p in stale + leftovers:
            print(f"  - {p}")
        return

    made = set()
    started = time.monotonic()
    for i, path in enumerate(todo, 1):
        upload(ftp, path, local[path], made)
        if i % 25 == 0 or i == len(todo):
            print(f"  {i}/{len(todo)}")
    for path in stale + leftovers:
        ftp.delete(path)
    ftp.quit()
    print(f"Uploaded in {time.monotonic() - started:.0f} s.")
    verify(local)
    print(f"Live: {SITE}/")


def fetch(path, encoding="identity"):
    request = urllib.request.Request(f"{SITE}/{path}", headers={"Accept-Encoding": encoding, "User-Agent": "headroom-deploy"})
    with urllib.request.urlopen(request, timeout=30) as response:
        return response.status, response.headers, response.read()


def verify(local):
    """The live site serves this version, deep links open the app, and compressed files are typed."""
    problems = []
    index = local["index.html"].read_bytes()
    status, _, body = fetch("")
    if status != 200 or body != index:
        problems.append("/ does not serve the new index.html")
    status, _, body = fetch("train/ring-out")
    if status != 200 or body != index:
        problems.append("a deep link (/train/ring-out) does not open the app")
    wasm = next(p for p in local if p.startswith("_framework/") and p.endswith(".wasm"))
    _, headers, _ = fetch(wasm, "br")
    if headers.get("Content-Encoding") != "br" or headers.get("Content-Type") != "application/wasm":
        problems.append(f"{wasm} comes as {headers.get('Content-Type')} / {headers.get('Content-Encoding')}, not application/wasm / br")
    _, headers, _ = fetch("js/audio-engine.js", "gzip")
    if headers.get("Content-Encoding") != "gzip" or "javascript" not in headers.get("Content-Type", ""):
        problems.append(f"js/audio-engine.js comes as {headers.get('Content-Type')} / {headers.get('Content-Encoding')}")
    if problems:
        sys.exit("Live check failed:\n  " + "\n  ".join(problems))
    print("Live check passed: new index, deep links, Brotli and gzip with the right types.")


if __name__ == "__main__":
    main()
