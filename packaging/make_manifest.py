#!/usr/bin/env python3
"""Add one release to a Jellyfin plugin repository manifest.

usage: make_manifest.py ZIP VERSION SOURCE_URL [--previous manifest.json] [--changelog TEXT] [--out manifest.json]
VERSION is four-part (1.2.3.0). Jellyfin verifies the MD5 checksum of the zip.
"""
import argparse, datetime, hashlib, json, pathlib

META = pathlib.Path(__file__).with_name("meta.json")


def build(zip_path, version, source_url, previous=None, changelog="", now=None):
    meta = json.loads(META.read_text())
    checksum = hashlib.md5(pathlib.Path(zip_path).read_bytes()).hexdigest().upper()
    stamp = (now or datetime.datetime.now(datetime.timezone.utc)).strftime("%Y-%m-%dT%H:%M:%SZ")
    entry = {
        "version": version,
        "changelog": changelog,
        "targetAbi": meta["targetAbi"],
        "sourceUrl": source_url,
        "checksum": checksum,
        "timestamp": stamp,
    }
    pkg = {k: meta[k] for k in ("guid", "name", "description", "overview", "owner", "category")}
    pkg["versions"] = [entry]
    for old in previous or []:
        if old.get("guid") == pkg["guid"]:
            pkg["versions"] += [v for v in old.get("versions", []) if v["version"] != version]
    pkg["versions"].sort(key=lambda v: tuple(int(p) for p in v["version"].split(".")), reverse=True)
    return [pkg]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("zip"); ap.add_argument("version"); ap.add_argument("source_url")
    ap.add_argument("--previous"); ap.add_argument("--changelog", default="")
    ap.add_argument("--out", default="manifest.json")
    a = ap.parse_args()
    prev = json.loads(pathlib.Path(a.previous).read_text()) if a.previous else None
    pathlib.Path(a.out).write_text(json.dumps(build(a.zip, a.version, a.source_url, prev, a.changelog), indent=2) + "\n")


if __name__ == "__main__":
    main()
