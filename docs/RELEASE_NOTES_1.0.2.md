**Unravel — Advanced English Dictionary 1.0.2** · *Every Word Made Clear.* · Created by Moaz Negm

A quality update from a full audit of 1.0.1. Same design, same voices, same features; your data is kept.

### Pronunciation
- **The British voice sometimes said seconds of nonsense for very common short words** (*and, good, day, bed, of…*). Unravel now checks the length of every recording and makes it again when it does not fit the word. For the few words the main British model still cannot say cleanly, it uses the newer model of the **same reader, Cori** (`en_GB-cori-medium`). Recordings that fail the check are never kept in the cache. Audio cached by 1.0.1 is deleted once.

### Dictionary (2026.12.2: same entries, corrected data)
- Plural nouns were called "third-person singular" (*dogs, books, eyes*). They now read "plural and third-person singular of …" where both apply.
- Common words such as *make, take, life* showed one unlabelled IPA line mixed with regional forms. When the sources give one general pronunciation, it is now shown for both British and American, without the regional extras.
- Lines such as "Near-synonyms: timeline, timetable" are no longer shown as example sentences; their words moved to the synonyms.

### Search
- *its, it's, isn't, every day, any way* and single letters open their own entries instead of another word.
- A form of two words (*leaves*: leave and leaf) mentions both. Picking an inflection from the suggestions keeps the "went is the past tense of go" line. Spelling suggestions can now fix the first letter of short words.

### App
- *Check for updates automatically once a week* now works (it was saved but did nothing). It only checks; nothing is downloaded without you.
- Portable version: the app update opens the release page instead of installing a second copy.
- Large interface zoom is limited to what the screen can show (at 200 % on a 1024×768 screen the definitions disappeared).
- Speaker buttons and section arrows can be used with the keyboard.
- Word of the Day, Random word and quiz choices skip vulgar and offensive words.
- Flashcards no longer add random words silently; quizzes say when common words were added. Quiz definitions no longer give away the answer.
- Dictionary updates: safer replacement while a search runs; *Undo* twice returns to the dictionary that came with the app.
- Backups are a single self-contained file. CSV export writes each note once and protects against spreadsheet formulas.
- Floating lookup restores the clipboard more completely and does not open a second lookup.

### Unchanged
- Your favourites, notes, lists, history, progress and settings. Installing 1.0.2 over 1.0.1 or 1.0.0 keeps them.
- Everything works offline. Update information is still signed with the same key.

### Downloads
| File | |
|---|---|
| `Unravel-Setup-1.0.2.exe` | Installer (recommended; installs over 1.0.0 and 1.0.1) |
| `Unravel-Portable-1.0.2.zip` | Portable version |
| `Unravel-Source-1.0.2.zip` | Source code |
| `unravel-dictionary-2026.12.2.zip` | Dictionary database only |
| `Unravel-Voices-1.0.2.zip` | Voice engine and voices only |
| `espeak-ng-source-GPL-3.0.zip` | eSpeak NG source code (GPL-3.0) |
| `SHA256SUMS.txt` | SHA-256 checksums |
| `unravel-update-manifest.json` + `.sig` | Signed update information used by *Check for updates* |

Not code-signed: Windows SmartScreen may warn on first run. See the code signing policy in the repository for the status.
