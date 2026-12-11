#!/usr/bin/env python3
"""Writes unravel-update-manifest.json for a release (read by Check for Updates).

The manifest lists the installer and the dictionary package with size and SHA-256.
Sign it afterwards with sign_manifest.py (the private key never goes to GitHub).
"""
import argparse
import hashlib
import json
import os
import sqlite3
import time

REPO = "mezonegm-create/unravel-dictionary"


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def asset(dist, name, tag, version, **extra):
    p = os.path.join(dist, name)
    d = {"version": version, "asset": name, "url": f"https://github.com/{REPO}/releases/download/{tag}/{name}",
         "size": os.path.getsize(p), "sha256": sha256(p)}
    d.update(extra)
    return d


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dist", required=True)
    ap.add_argument("--version", required=True)
    ap.add_argument("--db-version", required=True)
    ap.add_argument("--db", required=True)
    ap.add_argument("--tag", required=True)
    ap.add_argument("--previous-headwords", type=int, default=0)
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    con = sqlite3.connect(a.db)
    meta = dict(con.execute("select key, value from meta"))
    heads = int(meta["headwords"])
    m = {
        "manifest_version": 1,
        "product": "Unravel",
        "published_utc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
        "release_url": f"https://github.com/{REPO}/releases/tag/{a.tag}",
        "app": asset(a.dist, f"Unravel-Setup-{a.version}.exe", a.tag, a.version,
                     notes=f"Unravel {a.version}. See the release page for details."),
        "database": asset(a.dist, f"unravel-dictionary-{a.db_version}.zip", a.tag, a.db_version,
                          schema=int(meta["schema_version"]), headwords=heads,
                          added_headwords=max(0, heads - a.previous_headwords) if a.previous_headwords else 0,
                          notes=f"Dictionary database {a.db_version}: {heads:,} headwords."),
    }
    with open(a.out, "w", encoding="utf-8") as f:
        json.dump(m, f, indent=2)
    print(json.dumps(m, indent=2))


if __name__ == "__main__":
    main()
