#!/usr/bin/env python3
"""Signs unravel-update-manifest.json with the maintainer's ECDSA P-256 private key.

  python sign_manifest.py unravel-update-manifest.json path/to/unravel-manifest-signing-key.pem
Writes unravel-update-manifest.json.sig (base64 DER signature over the exact file bytes) and
verifies it with the public key compiled into the app (src/Unravel.Core/Updates/ManifestKey.cs).
Requires: pip install cryptography
"""
import base64
import re
import sys
from pathlib import Path

from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import ec


def main():
    manifest, keyfile = Path(sys.argv[1]), Path(sys.argv[2])
    data = manifest.read_bytes()
    key = serialization.load_pem_private_key(keyfile.read_bytes(), password=None)
    sig = key.sign(data, ec.ECDSA(hashes.SHA256()))
    out = manifest.with_name(manifest.name + ".sig")
    out.write_text(base64.b64encode(sig).decode() + "\n")
    src = Path(__file__).resolve().parents[2] / "src/Unravel.Core/Updates/ManifestKey.cs"
    pub_b64 = re.search(r'PublicKey = "([^"]+)"', src.read_text()).group(1)
    pub = serialization.load_der_public_key(base64.b64decode(pub_b64))
    pub.verify(sig, data, ec.ECDSA(hashes.SHA256()))
    print(f"signed and verified against the app's public key: {out}")


if __name__ == "__main__":
    main()
