# Changelog

All notable changes to Unravel are listed here. Versions follow [Semantic Versioning](https://semver.org/). Dictionary database versions (year.month.build) are listed separately because the dictionary can be updated on its own.

## [1.0.2] — 2026-12 (not released yet)

### Fixed
- British pronunciation: `en_GB-cori-high` produced seconds of babble for some common short words. Every clip is now length-checked (0.55 s + 0.11 s per letter) with up to 9 takes; words that still fail use `en_GB-cori-medium` (same reader). Failed clips are not cached; audio cache version 3.
- Dictionary 2026.12.2 (patched from 2026.12.1 by `tools/dbbuild/patch_db.py`; the builder has the same rules): 8,294 plural/third-person labels, 17,716 entries with unlabelled IPA now shown as UK and US, 3,228 entries lose unlabelled regional extras, 3,185 thesaurus lines removed from examples.
- Search: no redirect for single letters, contractions and spelling "variants" that are different words; "plural of" links ignored on pronouns/determiners; other bases of an ambiguous form are shown; suggestion clicks keep the inflection banner; fuzzy search may change the first letter.
- Automatic weekly update check implemented; portable app update opens the release page; zoom capped to the screen height; keyboard-accessible speaker and section toggles; offensive words excluded from Word of the Day, Random word and quiz options.
- Dictionary installer: retries, no stray `.new` file, rollback consumes the backup. Backup in rollback-journal mode. CSV: each note once, formula guard. Flashcards: no silent filler. Quizzes: headword masked in the definition. Clipboard: ignore window and more formats.
- Build: `global.json` (.NET 10 SDK); SHA-256 pins for the Piper archive and voices.

### Unchanged
- British voice `en_GB-cori-high` and American voice `en_US-kathleen-medium` (byte-identical), Piper engine, update-signing key, design, user data.

## [1.0.1] — 2026-12

### Fixed
- American pronunciation: the US voice `en_US-ljspeech-high` was trained on British eSpeak phonemes (`"voice": "en"`), so it pronounced *schedule*, *car*, *tomato* the British way and compressed isolated words (“love” ≈ 0.2 s). Replaced by `en_US-kathleen-medium` (CC0 data; base model on Hi-Fi TTS, CC BY 4.0).
- The new voice was trained by the current Piper with the diphthongs aɪ aʊ ɔɪ eɪ oʊ as single phonemes. Unravel now phonemises American English itself with the bundled eSpeak NG (`EspeakPhonemizer`) and passes the phonemes to the same Piper 2023.11.14-2 engine in text-phoneme mode.
- Audio cache is versioned and keyed by voice; 1.0.0's cached audio is removed on first start.
- American clips get a 60 ms lead-in so the first consonant is not swallowed when playback starts.
- The installer removes the 1.0.0 American voice files when updating.

### Unchanged
- British voice `en_GB-cori-high` and its files (byte-identical), Piper engine, dictionary 2026.12.1, design, features, user data.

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
