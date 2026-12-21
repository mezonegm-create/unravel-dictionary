# Code signing policy

**Status (2026-12-21): Unravel's Windows files are not code-signed.** An application for free code signing by the SignPath Foundation is being prepared; it has **not** been submitted or approved. This page will say so when that changes. Until then Windows SmartScreen may warn on first start, and you can check every download against `SHA256SUMS.txt` on the release page.

The text below is the policy that will apply once signing is approved. It follows the SignPath Foundation's conditions (https://signpath.org/terms).

## Credit line (not in effect yet)

Only after the SignPath Foundation accepts the project, this line will be added here: "Free code signing provided by SignPath.io, certificate by SignPath Foundation." It is not true today.

## What is signed

- `Unravel.exe`, `Unravel.dll` and `Unravel.Core.dll`, built from this repository.
- The installer `Unravel-Setup-<version>.exe`, built from `installer/Unravel.iss` in this repository.

Not signed by this project: third-party programs shipped unchanged, such as the Piper speech engine (`speech/piper/piper.exe`), eSpeak NG and ONNX Runtime, and Microsoft's .NET runtime files (already signed by Microsoft).

Every signed file is built by GitHub Actions on GitHub-hosted runners from a commit in this public repository (`.github/workflows/ci.yml`). No file built on a personal computer is ever signed. Every signing request is approved by hand.

## Team roles

Unravel is maintained by one person.

| Role | Member |
|---|---|
| Committer and reviewer | Moaz Negm ([@mezonegm-create](https://github.com/mezonegm-create)) |
| Approver | Moaz Negm ([@mezonegm-create](https://github.com/mezonegm-create)) |

Before any file is signed, every member must use multi-factor authentication for GitHub and SignPath. Contributions from other people come in as pull requests and are reviewed by the reviewer before they are merged.

## Privacy policy

See [PRIVACY.md](../PRIVACY.md): Unravel will not transfer any information to other networked systems unless specifically requested by the user.

## Two different signatures

Windows code signing (Authenticode) and Unravel's **update signing** are separate. Update information (`unravel-update-manifest.json`) is signed with the maintainer's own offline ECDSA P-256 key, and the app checks it with the public key built into it (`src/Unravel.Core/Updates/ManifestKey.cs`). Code signing never replaces or changes that key, and the update key is never given to SignPath.
