# Building Unravel

Unravel has three parts:

| Part | Folder | Technology | Builds on |
|---|---|---|---|
| Windows application | `src/Unravel.App` | .NET 10, WPF (+ Windows Forms for the tray icon) | Windows 10/11 x64 |
| Core library (search, data, learning, updates, speech) | `src/Unravel.Core` | .NET 10 | Windows, Linux, macOS |
| Dictionary database pipeline | `tools/dbbuild` | Python 3.10+ | any |

Large files (the dictionary database, the voices) are **not** stored in Git. They are built by GitHub Actions and published as release assets.

## Requirements

- Windows 10 1809+ or Windows 11, x64
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Optional: [Inno Setup 6](https://jrsoftware.org/isinfo.php) to build the installer
- Optional: Python 3.10+ to rebuild the dictionary database

## Build and test

```
git clone https://github.com/mezonegm-create/unravel-dictionary
cd unravel-dictionary
dotnet build Unravel.sln -c Release
dotnet test tests/Unravel.Core.Tests -c Release
```

## Run from source

The app needs the dictionary database and the voices next to the executable:

```
dotnet publish src/Unravel.App -c Release -r win-x64 --self-contained true -o out/Unravel
```

Then download from the latest release and unpack:

- `unravel-dictionary-<version>.zip` → `out/Unravel/data/unravel-dictionary.db`
- `Unravel-Voices-<version>.zip` → `out/Unravel/speech/` (so that `out/Unravel/speech/piper/piper.exe` exists)

Run `out/Unravel/Unravel.exe`.

Useful command-line options:

| Option | Meaning |
|---|---|
| `--selftest <folder>` | Runs the automated functional and visual test of the real application, writes `selftest-report.md/.json` and screenshots to the folder, then exits (exit code 1 if any check failed). |
| `--demo` | Plays the scripted demonstration used to record the demo video. |
| `--data-dir <folder>` | Uses another folder for personal data (settings, favourites, notes). |
| `--tray` | Starts hidden in the notification area if *Start hidden* is enabled in Settings. |

## Build the installer and packages

```
ISCC.exe /DAppVersion=1.0.0 /DSourceDir=%CD%\out\Unravel /DOutputDir=%CD%\dist installer\Unravel.iss
```

The release workflow (`.github/workflows/ci.yml`, *Run workflow* with **package** ticked) does all of this on a GitHub Windows runner:

1. builds and tests the app,
2. downloads the database and voices from the private `staging` draft release,
3. runs the self-test twice — once normally and once with the app blocked by Windows Firewall (offline test),
4. optionally records the demo video with FFmpeg,
5. builds `Unravel-Setup-<v>.exe`, `Unravel-Portable-<v>.zip`, `Unravel-Source-<v>.zip`, the dictionary and voice packages, `SHA256SUMS.txt` and `unravel-update-manifest.json`.

## Rebuild the dictionary database

See [DATABASE.md](DATABASE.md). On GitHub: *Actions → Build dictionary data and voice packages → Run workflow*.

## Continuous integration

| Workflow | Trigger | What it does |
|---|---|---|
| `ci.yml` | every push, pull request, manual | Linux unit tests and pipeline test; Windows build, unit tests, real-database benchmarks, application self-test (online and firewall-blocked), optional video and packaging |
| `resources.yml` | manual | builds the dictionary database and the voice package |

All workflows run on the free GitHub-hosted runners available to public repositories.
