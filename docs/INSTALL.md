# Installing Unravel

Requirements: Windows 10 version 1809 or later, or Windows 11, 64-bit (x64). About 600 MB of free disk space. 4 GB RAM recommended. No other software is needed: the .NET runtime, the dictionary and the voices are all included.

## Installer (recommended)

1. Download `Unravel-Setup-1.0.0.exe` from the [latest release](https://github.com/mezonegm-create/unravel-dictionary/releases/latest).
2. (Optional) Check it: in PowerShell run `Get-FileHash .\Unravel-Setup-1.0.0.exe -Algorithm SHA256` and compare with the line in `SHA256SUMS.txt`.
3. Run it. Windows may say **"Windows protected your PC"** because Unravel is not code-signed. Click **More info**, then **Run anyway**.
4. Follow the steps. You can add a desktop shortcut and choose to start Unravel in the notification area when you sign in (so the floating-lookup shortcut is always ready).

By default Unravel installs for your user only in `%LOCALAPPDATA%\Programs\Unravel`, without administrator rights. If you start the installer as administrator you can choose to install for all users in `Program Files`.

**Updating:** run the newer installer; it replaces the program and keeps your data.

**Uninstalling:** *Settings → Apps → Installed apps → Unravel → Uninstall*. Your personal data in `%LOCALAPPDATA%\Unravel` is kept; delete that folder if you want to remove it too.

## Portable version

1. Download `Unravel-Portable-1.0.0.zip`.
2. Right-click → *Extract All…* to any folder (a USB stick works).
3. Run `Unravel.exe`.

The file `portable.txt` next to `Unravel.exe` tells Unravel to keep all your data in the `UserData` folder beside it instead of `%LOCALAPPDATA%`. Delete `portable.txt` to use the normal location. To update, extract the new version and copy your `UserData` folder into it.

## Separate packages

The dictionary (`unravel-dictionary-<version>.zip`) and the voices (`Unravel-Voices-<version>.zip`) are also published separately, for building from source or repairing an installation:

- dictionary: unzip `unravel-dictionary.db` into `<Unravel folder>\data\`
- voices: unzip into `<Unravel folder>\speech\` so that `speech\piper\piper.exe` and `speech\voices\*.onnx` exist

## Offline use

After installation Unravel never needs the internet. Searching, reading, pronunciation, floating lookup and all learning tools work offline. Only *Check for updates* uses the network.

## Security software

The voice engine (`speech\piper\piper.exe`) is a separate program that Unravel starts to generate speech. Some antivirus programs ask about it the first time; allow it, or pronunciation will use an installed Windows voice where one is available.
