#!/usr/bin/env python3
"""Verifies unravel-update-manifest.json(.sig) with the public key in ManifestKey.cs and checks
that every file the manifest lists has the stated size and SHA-256.

  python verify_manifest.py <folder with the release files>
"""
import base64
import hashlib
import json
import os
import re
import sys
from pathlib import Path

from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import ec


def main():
    d = Path(sys.argv[1])
    data = (d / "unravel-update-manifest.json").read_bytes()
    sig = base64.b64decode((d / "unravel-update-manifest.json.sig").read_text().strip())
    src = Path(__file__).resolve().parents[2] / "src/Unravel.Core/Updates/ManifestKey.cs"
    pub = serialization.load_der_public_key(base64.b64decode(re.search(r'PublicKey = "([^"]+)"', src.read_text()).group(1)))
    pub.verify(sig, data, ec.ECDSA(hashes.SHA256()))
    print("manifest signature: valid")
    m = json.loads(data)
    for part in ("app", "database"):
        a = m[part]
        p = d / a["asset"]
        h = hashlib.sha256(p.read_bytes()).hexdigest()
        ok = os.path.getsize(p) == a["size"] and h == a["sha256"]
        print(f"{part}: {a['asset']} {'OK' if ok else 'MISMATCH'}")
        if not ok:
            sys.exit(1)


if __name__ == "__main__":
    main()
