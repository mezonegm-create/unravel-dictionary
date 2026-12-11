# Technical overview

## Components

```
Unravel.sln
├─ src/Unravel.Core        net10.0, no Windows dependency (tested on Linux and Windows)
│   ├─ TextNormalizer      shared normalisation (same rules as the Python pipeline)
│   ├─ Data/               read-only dictionary database, entry JSON model
│   ├─ Search/             SearchEngine: exact, forms, prefix, phrases, fuzzy, full text
│   ├─ UserData/           personal SQLite database: favourites, notes, lists, history, SRS, quizzes, CSV, backup
│   ├─ Learning/           SM-2 spaced repetition, quiz generator
│   ├─ Updates/            signed manifest, verified downloads, atomic database install and rollback
│   ├─ Speech/             Piper text-to-speech process wrapper with WAV cache
│   └─ AppSettings         settings.json, data paths, portable mode
├─ src/Unravel.App         net10.0-windows WPF application (Unravel.exe)
│   ├─ MainWindow          borderless glossy window, navigation, search UI
│   ├─ Rendering/          EntryRenderer: entry JSON → FlowDocument with clickable words
│   ├─ Services/           audio, floating lookup, tray icon, themes, window placement
│   ├─ Views/              settings, study, about, updates, quick lookup, dialogs
│   ├─ SelfTest            --selftest: automated functional/visual test of the real app
│   └─ DemoTour            --demo: scripted tour used for the demo video
├─ tests/Unravel.Core.Tests  xUnit tests (+ benchmarks against the real database when UNRAVEL_DB is set)
├─ tools/dbbuild           Python pipeline that builds and validates the dictionary database
├─ tools/release           update manifest creation and offline signing
└─ installer               Inno Setup script
```

## Search

At start-up the app loads every headword key and every inflection/variant key into memory (about 0.4 s, ~70 MB managed heap). Lookups then run in memory:

1. **Exact headword** (case and accent insensitive).
2. **Form** (`forms` table): inflection or spelling variant → base headword. If the typed word is also a headword whose meanings are all minor (obsolete, archaic, rare, dialectal...) or very few compared with the base word, the base word wins (*went* → *go*); otherwise the word's own entry opens with an "Also: past tense of …" link (*running*, *saw*).
3. **Prefix** suggestions ranked by word frequency (sorted array + binary search, < 1 ms).
4. **Phrases** containing the words typed (*give up*, *in love*).
5. **Fuzzy** matches by optimal-string-alignment distance on candidates of similar length and first letters.
6. **Full text** (SQLite FTS5, Porter stemming) in definitions and examples.

Results are only ever headwords that exist in the database — no invented results.

## Rendering

Entries are stored as zlib-compressed JSON and decoded on demand. `EntryRenderer` builds a WPF `FlowDocument`: every token in definitions and examples is a `Hyperlink` whose tooltip lazily shows a quick definition. Long entries render the first 12 senses per part of speech; the rest are added when the reader asks. Text sizes are logical pixels (WPF device-independent units), so they follow Windows display scaling; the app manifest declares Per-Monitor V2 DPI awareness.

## Window

The main window uses `WindowChrome` with a custom glossy frame. Maximise is limited to the monitor's work area (`WM_GETMINMAXINFO`). Placement is saved per session and validated against the current monitors on start-up. The default size is `min(1000, 92 % of work-area width) × min(900, 94 % of work-area height)`. At small heights or large zoom, secondary elements (brand line, section chips, voice caption) are hidden so the reading area keeps at least ~220 px.

## Pronunciation

`PiperEngine` starts `speech\piper\piper.exe` with the UK or US model, writes a WAV file to the audio cache (key = SHA-256 of accent, speed and text) and plays it with `SoundPlayer`. At most two syntheses run at once. If Piper cannot run, `AudioService` uses a Windows SAPI voice whose culture matches the accent (en-GB or en-US) — never the other accent's voice.

## Floating lookup

- `RegisterHotKey` for the global shortcut.
- Selected text is read with UI Automation `TextPattern.GetSelection()`. If unavailable, the app snapshots the clipboard, sends Ctrl+C with `SendInput`, reads the text and restores the previous clipboard content.
- Optional: `AddClipboardFormatListener` (clipboard lookup), Ctrl+hover via UIA `RangeFromPoint`, Ctrl+double-click via a low-level mouse hook (`WH_MOUSE_LL`). No keyboard hook is used.
- Text is tidied (surrounding punctuation trimmed, at most 80 characters) before lookup and never leaves the computer.

## Personal data

`userdata.db` (SQLite, WAL) in `%LOCALAPPDATA%\Unravel` is completely separate from the dictionary, so dictionary updates cannot touch it. Backups use SQLite's online backup API; restore validates the file, keeps a safety copy and swaps it in.

## Updates

See [UPDATES.md](UPDATES.md). Manifest signature: ECDSA P-256 with SHA-256, DER-encoded, verified with `System.Security.Cryptography.ECDsa` against the public key in `ManifestKey.cs`.

## Self-test

`Unravel.exe --selftest <folder>` drives the real UI: it opens entries, measures render times, checks layout for clipped or overlapping elements at several window sizes, font sizes and zoom levels, exercises every theme, the learning tools, backup/restore, CSV, the update check, pronunciation of both voices, and the global shortcut over Notepad. It writes a Markdown and JSON report plus screenshots (`RenderTargetBitmap` for the window, `CopyFromScreen` for desktop shots). CI runs it twice: normally and with outbound connections of `Unravel.exe` and `piper.exe` blocked by Windows Firewall.

## Security notes

- No telemetry. The only network endpoints are GitHub's API and download hosts, and only on an update check.
- Downloaded files are verified (size, SHA-256) before use; the manifest is rejected without a valid signature and only GitHub HTTPS URLs are accepted.
- The dictionary database is opened read-only. SQL uses parameters everywhere; FTS queries are tokenised and quoted.
- The signing private key is never stored in the repository or in GitHub Actions.
