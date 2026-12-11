# Changelog

All notable changes to Unravel are listed here. Versions follow [Semantic Versioning](https://semver.org/). Dictionary database versions (year.month.build) are listed separately because the dictionary can be updated on its own.

## [1.0.0] — 2026-12-11

First public release.

### Application
- Large glossy-blue reading window (default about 1000 × 900, adapted to the screen), resizable, remembers size and position, multi-monitor and Per-Monitor V2 DPI aware; maximise, full-screen reading, compact mode, always on top.
- Large default text (headwords 38, definitions 23, examples 21); text size 14–40, interface zoom 75–200 %, line spacing and reading width.
- Instant search with suggestions, inflections (went → go), British/American spellings, idioms, phrasal verbs, phrases, spelling suggestions and full-text search in definitions and examples.
- Clickable words with hover definitions, back/forward, previous/next headword, history, browse A–Z.
- Offline UK and US pronunciation with two different neural voices (Piper: Cori, LJ Speech), speed, repeat, example reading, automatic pronunciation and audio cache.
- Floating lookup: global shortcut (Ctrl+Alt+D), optional clipboard, Ctrl+hover and Ctrl+double-click lookup, notification-area icon.
- Favourites, notes, vocabulary lists, recent words and searches, word of the day, random word, flashcards with spaced repetition, six quiz types, progress, CSV import/export, backup and restore.
- Themes: Classic, Dark reading, Warm, High contrast.
- Optional, signed and checksum-verified updates of the app and the dictionary from GitHub Releases, with dictionary rollback.
- Installer (per-user, no administrator rights) and portable version.

### Dictionary 2026.12.1
- 171,639 headwords from English Wiktionary (dump of 2026-10-01, via Wiktextract/Kaikki.org) and Open English WordNet 2025; 350,743 senses; 225,859 examples. See `docs/reports/DATA_QUALITY_REPORT.md`.

### Known limitations
- Not code-signed: Windows SmartScreen shows a warning on first run.
- No CEFR levels; few usage notes and collocations; no recorded human pronunciations.
- Floating lookup was tested automatically in Notepad, Microsoft Edge, Google Chrome and Firefox; not in Word or PDF readers.
