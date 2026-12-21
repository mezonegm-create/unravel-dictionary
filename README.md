<p align="center">
  <img src="assets/branding/unravel-256.png" width="128" alt="Unravel icon">
</p>

<h1 align="center">Unravel</h1>
<p align="center"><b>Advanced English Dictionary</b><br><i>Every Word Made Clear.</i></p>
<p align="center">Created by Moaz Negm · Free and Open Source Software · Windows 10 and 11 (64-bit)</p>

<p align="center">
  <a href="https://github.com/mezonegm-create/unravel-dictionary/releases/latest"><b>Download the latest release</b></a>
</p>

---

Unravel is a free, offline English dictionary for Windows with a large, comfortable reading window in a classic glossy-blue style. It has **171,639 headwords** built from open data, offline **UK and US pronunciation**, instant search that understands inflections and spelling variants, a floating lookup you can call from any app, and simple tools for learning vocabulary.

No account, no ads, no tracking. After installation it needs no internet connection.

![Unravel showing the entry for "love"](docs/screenshots/entry-love.png)

## Features

- **Large, readable window.** Opens at about 1000 × 900 pixels (adapted to your screen), roughly five times the area of a classic pocket-dictionary window. Resizable, remembers its size and position, works on several monitors and at any display scaling. Maximise, full-screen reading, compact mode and always-on-top.
- **Comfortable text.** Headwords 38 px, definitions 23 px, examples 21 px by default. Reading text from 14 to 40 px, zoom 75–200 %, adjustable line spacing and reading width.
- **171,639 headwords** from Wiktionary and Open English WordNet: words, idioms, phrasal verbs, phrases, abbreviations and affixes. Definitions, examples, grammar labels (countable, transitive...), inflections, synonyms, antonyms, word family, idioms, phrasal verbs, related phrases and etymology, where the source has them. Empty sections are hidden. See the [data quality report](docs/reports/DATA_QUALITY_REPORT.md).
- **UK and US pronunciation, offline.** IPA for both accents where the source gives it, and two different neural voices: a British English voice and an American English voice. Speak the headword or any example, slow speed, repeat. Both voices are **synthesized** (computer-generated), and the app says so.
- **Smart search.** Results while you type, autocomplete, prefix and phrase search, idioms and phrasal verbs, spelling suggestions for typos, British and American spellings (*colour → color*, *organisation → organization*), inflections (*went → go*, *children → child*, *mice → mouse*) and full-text search inside definitions and examples.
- **Every word is a link.** Click any word in a definition or example to look it up, hover for a quick definition. Back and forward, previous and next headword, history.
- **Floating lookup.** Select a word in any program and press **Ctrl+Alt+D**: a small Unravel window shows its meaning next to the mouse. Optional: watch the clipboard, Ctrl+hover, or Ctrl+double-click. Runs in the notification area.
- **Learning tools.** Favourites, notes, vocabulary lists, recent words and searches, word of the day, random word, flashcards with spaced repetition, quizzes (meaning, synonym, antonym, fill in the blank, listening, spelling) and progress. CSV import and export, backup and restore.
- **Themes.** Classic glossy blue (default), dark reading, warm paper and high contrast. Keyboard navigation and screen-reader names.
- **Optional updates** of the app and the dictionary from GitHub, checked with SHA-256 checksums and a digital signature on the release information. Updates never touch your personal data.

| | |
|---|---|
| ![Search suggestions for a misspelling](docs/screenshots/misspelling.png) | ![went opens go](docs/screenshots/inflection-went.png) |
| ![Floating lookup over Notepad](docs/screenshots/floating-lookup.png) | ![Flashcards](docs/screenshots/flashcards.png) |
| ![Dark reading theme](docs/screenshots/theme-dark.png) | ![About Unravel](docs/screenshots/about.png) |

All screenshots are of the real application, taken automatically by its self-test on a GitHub Windows machine.

## Download and install

From the [latest release](https://github.com/mezonegm-create/unravel-dictionary/releases/latest):

| File | What it is |
|---|---|
| `Unravel-Setup-1.0.2.exe` | Installer (recommended). Installs for your Windows user only; no administrator rights needed. |
| `Unravel-Portable-1.0.2.zip` | Portable version. Unzip anywhere (even a USB stick) and run `Unravel.exe`; your data stays in the `UserData` folder next to it. |
| `Unravel-Source-1.0.2.zip` | Source code. |
| `unravel-dictionary-2026.12.2.zip` | The dictionary database alone (already included in the installer and the portable version). |
| `Unravel-Voices-1.0.2.zip` | The pronunciation engine and voices alone (already included). |
| `Unravel-Demo-1.0.0.mp4` | Demonstration video of the real app (2 min 36 s). |
| `espeak-ng-source-GPL-3.0.zip` | Source code of eSpeak NG, used by the voice engine (required by its GPL-3.0 licence). |
| `SHA256SUMS.txt` | SHA-256 checksums of every file. |

**Windows SmartScreen.** Unravel is **not code-signed** (a code-signing certificate costs money every year; see the [code signing policy](docs/CODE_SIGNING_POLICY.md) for the status). Windows may show "Windows protected your PC" the first time. Click **More info → Run anyway**. You can check that your download is genuine by comparing its SHA-256 checksum with `SHA256SUMS.txt`:

```
Get-FileHash .\Unravel-Setup-1.0.2.exe -Algorithm SHA256
```

Requirements: Windows 10 (version 1809 or later) or Windows 11, 64-bit; about 600 MB of disk space; 4 GB RAM recommended. Everything is included; .NET does not need to be installed.

More: [installation guide](docs/INSTALL.md) · [user manual](docs/USER_MANUAL.md)

## Using Unravel

- Type a word and press **Enter**. Use **↓** to move into the suggestion list.
- Click any word in an entry to look it up. Hover over it to see a short definition.
- **Ctrl+F** search box · **Alt+← / Alt+→** back and forward · **Ctrl+↑ / Ctrl+↓** previous and next headword · **Ctrl+1** UK voice · **Ctrl+2** US voice · **Ctrl+R** repeat · **Ctrl+D** favourite · **Ctrl+N** note · **Ctrl++ / Ctrl+− / Ctrl+0** text size · **F11** full screen · **F10** menu · **F1** help.
- **Ctrl+Alt+D** in any program looks up the selected word (change the shortcut in *Settings → Floating lookup*).

### Where floating lookup works

Tested automatically on Windows: **Notepad** (selection read through Windows UI Automation), **Google Chrome** (UI Automation), **Microsoft Edge** and **Firefox** (copy fallback). When a program does not expose its selection, Unravel briefly uses the standard copy command and then puts your clipboard back; this should also work in Word, PDF readers and code editors, but those were not tested. Programs that allow neither (some games, remote desktops, programs running as administrator when Unravel is not) cannot be read; Unravel then shows its search window instead. Unravel never records keystrokes and never injects code into other programs.

## The dictionary data

Unravel's entries come from:

- **[Wiktionary](https://en.wiktionary.org/)**, the free dictionary, through the [Wiktextract](https://github.com/tatuylonen/wiktextract) extraction published by [Kaikki.org](https://kaikki.org/) — CC BY-SA 4.0 and GFDL.
- **[Open English WordNet](https://en-word.net/)** 2025 — CC BY 4.0.
- **[wordfreq](https://github.com/rspeer/wordfreq)** word frequencies, used only to choose which words to include — CC BY-SA 4.0.

No content from Oxford, Cambridge, Longman, Collins or Merriam-Webster is used, and no definition was written by AI. Because the data comes from Wiktionary, the **dictionary database is licensed CC BY-SA 4.0**; the program code is MIT. Details: [DATA_LICENSES.md](DATA_LICENSES.md) and [how the database is built](docs/DATABASE.md).

Honest limits: CEFR levels are not included (no freely licensed list was found), usage notes and collocations are rare, recorded human pronunciations are not included, and some entries have IPA for only one accent or none. Coverage of every field is measured in the [data quality report](docs/reports/DATA_QUALITY_REPORT.md).

## Pronunciation voices

| Accent | Voice | Trained on | Licence |
|---|---|---|---|
| UK (British English) | Piper `en_GB-cori-high` | LibriVox recordings (public domain) | public-domain data, MIT engine |
| UK backup (same reader) | Piper `en_GB-cori-medium`, used only for the few words the main British model cannot say cleanly | Hi-Fi TTS reader 92, Cori Samuel (CC BY 4.0) | free to redistribute with attribution, MIT engine |
| US (American English) | Piper `en_US-kathleen-medium` | OHF voice-datasets "Kathleen" (CC0), base model on Hi-Fi TTS (CC BY 4.0) | free to redistribute with attribution, MIT engine |

Speech is generated on your computer by [Piper](https://github.com/rhasspy/piper) (MIT), which uses [eSpeak NG](https://github.com/espeak-ng/espeak-ng) (GPL-3.0) for phonemes. Generated audio is cached. If the voice engine cannot start, Unravel falls back to an installed Windows voice of the same accent, if there is one.

## Privacy

Full text: [PRIVACY.md](PRIVACY.md). Unravel collects nothing. No telemetry, no analytics, no ads, no account. It connects to the internet only when you ask it to check for updates (or turn on automatic checks), and then only to `api.github.com` and GitHub's download servers. Your favourites, notes, lists, history and progress stay in `%LOCALAPPDATA%\Unravel` on your computer. See [SECURITY.md](SECURITY.md).

## Updates

*Menu → Check for updates* shows what is new and lets you install a new dictionary and a new app version separately. Downloads are checked against SHA-256 values in signed release information; a dictionary update is installed in one step and can be undone. See [UPDATES.md](docs/UPDATES.md).

## Building from source

```
dotnet build Unravel.sln -c Release
dotnet test tests/Unravel.Core.Tests
```

Needs the .NET 10 SDK on Windows. The dictionary database and voices are downloaded from a release. Full instructions: [BUILD.md](docs/BUILD.md) · [technical overview](docs/TECHNICAL.md) · [database pipeline](docs/DATABASE.md).

## Test results

Every build runs unit tests on Linux and Windows and an automated test of the real application on Windows (startup, window sizes, search, inflections, pronunciation, themes, zoom, learning tools, floating lookup in Notepad, Edge, Chrome and Firefox, backup and restore, update checks), once normally and once with the app blocked from the internet by Windows Firewall. Version 1.0.0: **119 passed, 0 failed, 6 not testable on the build machine**; the installer and portable version passed all 14 install checks. Reports: [functional](docs/reports/FUNCTIONAL_TEST_REPORT.md) · [visual](docs/reports/VISUAL_TEST_REPORT.md) · [performance](docs/reports/PERFORMANCE_REPORT.md) · [installer](docs/reports/INSTALL_TEST_REPORT.md) · [final build report](docs/reports/FINAL_BUILD_REPORT.md). A [2½-minute demo video](https://github.com/mezonegm-create/unravel-dictionary/releases/download/v1.0.0/Unravel-Demo-1.0.0.mp4) recorded from the real app is attached to the release.

## Contributing

Bug reports, dictionary corrections and ideas are welcome: [open an issue](https://github.com/mezonegm-create/unravel-dictionary/issues/new/choose). See [CONTRIBUTING.md](CONTRIBUTING.md). Dictionary errors are best fixed at the source on Wiktionary; the fix then arrives with the next database update.

## Licence

- Program: [MIT License](LICENSE) — Copyright (c) 2026 Moaz Negm
- Dictionary database: CC BY-SA 4.0 (derived from Wiktionary and Open English WordNet)
- Third-party components: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)

## Acknowledgements

Thanks to the Wiktionary editors; Tatu Ylonen (Wiktextract and Kaikki.org); the Open English WordNet project led by John P. McCrae; Robyn Speer (wordfreq); Michael Hansen and the Rhasspy/Piper project; Bryce Beattie for training the Cori voice and the LibriVox volunteers for its public-domain recordings; the Open Home Foundation for the Kathleen voice and NVIDIA for the Hi-Fi TTS dataset it builds on; the eSpeak NG authors; and the .NET and SQLite teams.

---

<p align="center">Unravel · Every Word Made Clear.<br>Created by Moaz Negm · Copyright © 2026 Moaz Negm</p>
