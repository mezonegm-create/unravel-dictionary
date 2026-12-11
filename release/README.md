# Release signatures

`<version>/unravel-update-manifest.json.sig` is the maintainer's ECDSA P-256 signature of that release's
`unravel-update-manifest.json`, made offline with `tools/release/sign_manifest.py`. It is public data:
anyone can check it with `tools/release/verify_manifest.py` and the public key in
`src/Unravel.Core/Updates/ManifestKey.cs`. The private key is never stored in this repository or in GitHub.
