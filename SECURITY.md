# Security policy

## Supported versions

| Version | Supported |
|---|---|
| 1.0.x | Yes |

## Reporting a vulnerability

Please do **not** open a public issue for security problems. Use GitHub's private vulnerability reporting: open the repository's **Security** tab and choose **Report a vulnerability**. Include the Unravel version, Windows version and steps to reproduce. You should get an answer within 14 days.

## How Unravel protects you

- **Offline by design.** Dictionary search, pronunciation, lookup and learning features run locally. The only network access is the optional *Check for updates* request to `api.github.com` / `github.com`.
- **No telemetry, no accounts, no advertising.** Nothing you look up, select or copy leaves your computer.
- **Floating lookup uses documented Windows APIs only:** `RegisterHotKey`, UI Automation text patterns, an optional clipboard listener and an optional low-level mouse hook for double-click lookup. There is no keystroke logging and no code injection into other processes. Optional methods are off by default.
- **Clipboard:** when the shortcut has to copy a selection with Ctrl+C, the previous clipboard contents are restored immediately.
- **Signed update manifests.** Each release carries `unravel-update-manifest.json` and an ECDSA P-256 signature (`.sig`). The app verifies the signature with the public key compiled into it, accepts download URLs only on GitHub hosts over HTTPS, and checks the size and SHA-256 of every download before using it.
- **Safe dictionary updates.** A new database is validated (integrity check, schema version, readable entries) before it replaces the old one. The previous database is kept so the update can be undone, and personal data lives in a separate database that updates never touch.
- **No secrets in the repository.** The manifest signing key is kept offline by the maintainer; it is not stored in Git or in GitHub Actions.

## Code signing

Release executables are **not** Authenticode code-signed (no certificate has been purchased). Windows SmartScreen may therefore show a warning the first time you run the installer. Verify downloads with the SHA-256 checksums in `SHA256SUMS.txt` on the release page.
