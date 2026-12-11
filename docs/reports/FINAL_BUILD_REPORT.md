# Unravel 1.0.0 — final build report

Unravel — Advanced English Dictionary · *Every Word Made Clear.* · Created by Moaz Negm · Copyright © 2026 Moaz Negm

Report date: 2026-12-11. Everything below was built and tested on GitHub-hosted runners (Windows Server 2025 for the application, Ubuntu for the data pipeline and core tests). Results marked NOT TESTED could not be checked on those machines; the reason is given. Nothing is claimed that was not measured.

## Summary

| Item | Result |
|---|---|
| Application build (.NET 10, WPF, self-contained win-x64) | PASS |
| Unit tests (Linux and Windows) | PASS (41 of 41 on Linux; all Windows unit and real-database tests) |
| Application self-test, online | PASS 119 · FAIL 0 · NOT TESTED 6 |
| Application self-test, internet blocked by Windows Firewall | PASS 119 · FAIL 0 · NOT TESTED 6 |
| Installer and portable test (clean Windows runner) | PASS (14 of 14 checks) |
| Dictionary database validation | PASS (14 of 14 checks) |
| Headwords | 171,639 (170,602 distinct spellings ignoring capitals) |
| Demo video | PASS — 2 min 36 s, 1920×1080, with the pronunciations the app played (`Unravel-Demo-1.0.0.mp4`) |
| Release type | Stable release (no critical test failed) |
| Check for updates against the published release | PASS — signature verified, "Unravel is up to date" |

## Requirements checklist

| Requirement | Status | Evidence / note |
|---|---|---|
| Classic glossy-blue look (rounded frame, 3D buttons, white reading area, pale yellow headers, blue headwords, turquoise speaker buttons, yellow menu button) | PASS | screenshots `37-default-love`, `30-theme-classic`; original artwork, no Oxford assets |
| Large window ≈ 1000 × 900, adapted to the work area | PASS | self-test "Default size follows 1000x900 target" |
| Resize, drag, minimise, maximise, restore, close, always on top, full screen, compact mode | PASS | Window checks; screenshots `34`, `35`, `36` |
| Remember size and position; restore onto a visible monitor | NOT TESTED | implemented (saved in settings.json, clamped to a visible work area on start) but not covered by an automated test |
| Several monitors | NOT TESTED | CI machines have one screen; placement is clamped to the monitor work area (`WindowHelper`) |
| Display scaling 125–200 % (system DPI) | NOT TESTED | cannot be changed in a CI session; Per-Monitor V2 manifest; interface zoom 75–200 % PASS |
| 2560×1440 and 3840×2160 screens | NOT TESTED | not available; 1366×768, 1920×1080 and 600×560 window sizes PASS |
| Large typography (headword 38, definitions 23, examples 21, search 24), text 14–40, zoom 75–200 %, no clipped or overlapping text | PASS | Visual checks at font 14/23/32/40 and zoom 75/125/150/200 % |
| Offline SQLite dictionary with full-text search | PASS | FTS5; offline self-test identical to online |
| ≥ 50,000 genuine headwords from legally reusable data, inflections not counted | PASS | 171,639; inflections stored separately (264,115 form rows) |
| Licences verified, no Oxford/Cambridge/Longman/Collins/Merriam-Webster content, no AI-written definitions | PASS | `DATA_LICENSES.md` |
| Entry fields: IPA UK/US, syllables, POS, grammar, inflections, examples, synonyms, antonyms, word family, idioms, phrasal verbs, phrases, etymology | PASS (coverage varies) | `DATA_QUALITY_REPORT.md` field coverage |
| CEFR levels | FAIL (not available) | no openly licensed CEFR list was found; 0 % reported |
| Usage notes / collocations | PARTIAL | not in the source extract; phrases and compounds shown instead |
| Empty sections hidden | PASS | renderer omits empty sections |
| Offline UK and US pronunciation, two different voices, labelled as synthesized, speed, repeat, examples and phrases, cache | PASS | Audio checks (13) |
| Human-recorded pronunciation | NOT INCLUDED | no recordings bundled; voices are synthesized and labelled |
| Audible voice quality | NOT TESTED | CI machines have no speakers; files generated and measured; samples in `voice-samples.zip` |
| Instant search, autocomplete, prefix, phrases, idioms, phrasal verbs, fuzzy, variants, inflections, full text | PASS | Search checks (went→go, running, children→child, better, colour→color, organisation→organization, mice→mouse, saw) |
| Clickable words, quick preview, back/forward, previous/next word, history | PASS | Navigation checks |
| Floating lookup with global shortcut, selected text via UI Automation, clipboard fallback, tray | PASS | Notepad, Microsoft Edge, Google Chrome, Firefox (Firefox failed once in 6 runs: in the extra run after publishing, firewall-blocked pass; the popup did not appear) |
| Lookup in Microsoft Word and PDF readers | NOT TESTED | not installed on the CI machine |
| Hover and double-click lookup | NOT TESTED | optional, need a real mouse |
| Favourites, lists, notes, history, word of the day, random word, flashcards (SRS), quizzes, progress, CSV, backup/restore | PASS | Learning and Personal checks, unit tests |
| Themes (classic, dark, warm, high contrast) and accessibility names | PASS | screenshots `30-theme-*` |
| Free update system (GitHub Releases), app and dictionary separately, SHA-256, signed manifest, atomic install, rollback, user data separate | PASS | after publishing, the release build read the live v1.0.0 release, verified its signature and reported "Unravel is up to date" (`docs/screenshots/update-check.png`); unit tests (signature, tampering, checksum, install, rollback, corrupt file, personal data untouched); manifest signed offline |
| No telemetry, ads or accounts; no secrets in the repository | PASS | network only on update checks; signing key kept offline |
| Installer, portable, source, checksums | PASS | `Unravel-Setup-1.0.0.exe`, `Unravel-Portable-1.0.0.zip`, `Unravel-Source-1.0.0.zip`, `SHA256SUMS.txt` |
| Code signing | NOT SIGNED | no certificate (paid); SmartScreen warning documented |
| About window text | PASS | self-test "About shows name, creator, copyright and version" |
| Repository files (README, LICENSE MIT, notices, data licences, changelog, security, contributing, templates, workflows, docs) | PASS | repository |
| Demo video 2–4 minutes of the real app | PASS — 2 min 36 s, 1920×1080, with the pronunciations the app played (`Unravel-Demo-1.0.0.mp4`) | recorded by the CI with FFmpeg; pronunciations played by the app mixed in |

## Performance (GitHub Windows runner, 4 vCPU, no GPU)

| Measure | Result |
|---|---|
| Start-up until search is ready | 2.1 s (index of all headwords and forms loaded in 0.5 s) |
| Typing suggestions | 1.1 ms on average |
| Word lookup (resolve) | 0.3 ms on average |
| Spelling correction (fuzzy) | 99 ms |
| Full search incl. definitions | 0.37 s |
| Long entries on screen ('set' 94 senses, 'go' 85 senses) | 0.43 s and 0.39 s |
| First pronunciation (synthesis, then cached) | UK 1.6 s, US 1.5 s; repeat from cache 0 ms |
| Memory | 223 MB after start, 421 MB after the full test, managed heap 60 MB |
| Idle CPU, entry open | 0.00 % |
| Idle CPU, blinking cursor in the search box | 2.5 % of 4 CPUs (this machine has no graphics card, so the transparent window is drawn in software) |
| Installer size / installed size | 384 MB / 569 MB |

Details: [PERFORMANCE_REPORT.md](PERFORMANCE_REPORT.md).

## Known limitations

- Not code-signed: Windows SmartScreen warns on first run.
- Synthesized voices only; some entries have IPA for one accent or untagged IPA only (shown as "IPA").
- No CEFR levels; usage notes and collocations are rare.
- About 1,000 spellings have two entries that differ only in capitals (for example *love* and *Love*); both are kept because they are different words.
- Floating lookup cannot read programs that block both UI Automation and copying, or programs running as administrator.
- Display scaling above 100 %, very large monitors and multiple monitors were not tested on real hardware.

## Reports

- [Data quality](DATA_QUALITY_REPORT.md)
- [Functional tests](FUNCTIONAL_TEST_REPORT.md)
- [Visual tests](VISUAL_TEST_REPORT.md)
- [Performance](PERFORMANCE_REPORT.md)
- [Installer and portable test](INSTALL_TEST_REPORT.md)
