# Installer and portable test

Windows runner: Microsoft Windows NT 10.0.26100.0, 2026-12-11 10:32:28Z

| Result | Check | Detail |
|---|---|---|
| PASS | SHA-256 of Unravel-Portable-1.0.0.zip matches SHA256SUMS.txt |  |
| PASS | SHA-256 of Unravel-Setup-1.0.0.exe matches SHA256SUMS.txt |  |
| PASS | Installer finishes without administrator rights (per-user) | exit code 0, 32 s |
| PASS | Program installed to %LOCALAPPDATA%\Programs\Unravel |  |
| PASS | Dictionary database installed |  |
| PASS | Voice engine and both voices installed |  |
| PASS | Start-menu shortcut created |  |
| INFO | Installed size | 569 MB |
| PASS | Installed app starts and shows its window | window title: pine — Unravel |
| PASS | Personal data folder created in %LOCALAPPDATA%\Unravel |  |
| PASS | Uninstaller removes the program | exit code 0 |
| PASS | Uninstall keeps personal data |  |
| PASS | Portable zip contains Unravel.exe and portable.txt |  |
| PASS | Portable app starts |  |
| PASS | Portable app keeps its data in the UserData folder beside it |  |
| INFO | Code signature of the installer | NotSigned (Unravel is not code-signed) |
