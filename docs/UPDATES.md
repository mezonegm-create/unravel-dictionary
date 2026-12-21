# Updates

Updates are **optional**. Unravel works fully offline and never updates itself without asking.

## For users

*Menu → Check for updates…* shows:

- the installed application version and dictionary database version,
- the newest versions on GitHub, their download sizes, release notes and the number of headwords,
- whether the release information was signed and verified.

You can install a **dictionary update** and an **application update** independently. Nothing is downloaded until you confirm. Automatic weekly checks can be switched on in *Settings → Privacy & updates* (off by default). When they are on, Unravel checks about 20 seconds after it starts if the last check was at least 7 days ago, shows the result in the status line, and shows one notification per new version. It never downloads anything by itself.

Your favourites, notes, vocabulary lists, history, learning progress and settings are kept in `%LOCALAPPDATA%\Unravel\userdata.db` and `settings.json`. Updates never touch them.

## How it works

1. The app asks `https://api.github.com/repos/mezonegm-create/unravel-dictionary/releases/latest` for the newest release.
2. It downloads `unravel-update-manifest.json` and `unravel-update-manifest.json.sig` from that release.
3. It verifies the ECDSA P-256 / SHA-256 signature with the public key compiled into the app (`src/Unravel.Core/Updates/ManifestKey.cs`). A missing or invalid signature rejects the update.
4. It validates the manifest: product name, version numbers, HTTPS URLs on GitHub hosts only, 64-character SHA-256 values, positive sizes.
5. Downloads go to `%LOCALAPPDATA%\Unravel\downloads\*.part`; the size and SHA-256 must match the manifest, otherwise the file is deleted.
6. **Dictionary updates**: the new database is extracted next to the active one as `.new`, checked (`PRAGMA quick_check`, schema version, entries readable), then swapped in with an atomic `File.Replace`; the previous database is kept as `.bak`. If the installed file fails verification, the backup is restored automatically. *Undo last dictionary update* restores the previous database at any time; pressing it again goes back to the dictionary that came with the app. If the dictionary is in use and cannot be replaced, nothing is changed and no stray `.new` file is left behind. Updated databases live in `%LOCALAPPDATA%\Unravel\dictionary\` because the program folder is read-only for normal users; the newest valid one is used.
7. **Application updates**: the installer is downloaded and verified, then run only after you confirm. It installs over the old version and keeps your data. In the **portable** version the button opens the release page instead, because the installer would create a second, installed copy: download the new portable zip and copy your `UserData` folder into it.

## For the maintainer: publishing an update

1. Build a new database (*Actions → Build dictionary data and voice packages*) with a higher `db_version` (for example `2027.3.1`).
2. Bump `<Version>` in `Directory.Build.props` and `VERSION` in `ci.yml` for an app update.
3. Run *Build, test and package* with **package** ticked. It uploads all files, `SHA256SUMS.txt` and an unsigned `unravel-update-manifest.json` to the `staging` draft.
4. Sign the manifest on your own computer — the private key is never uploaded:
   ```
   pip install cryptography
   python tools/release/sign_manifest.py unravel-update-manifest.json unravel-manifest-signing-key.pem
   ```
5. Create the release `vX.Y.Z` with all files plus `unravel-update-manifest.json.sig`.

Keep `unravel-manifest-signing-key.pem` private and backed up. If it is lost, create a new key pair, put the new public key in `ManifestKey.cs` and publish a new app version; older apps will then reject unsigned-by-old-key manifests and must be updated manually once.

## Limits

GitHub Releases is free for public repositories; individual files may be up to 2 GB. Downloads count against GitHub's normal fair-use limits. No paid hosting is used.
