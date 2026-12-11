**Unravel — Advanced English Dictionary 1.0.1** · *Every Word Made Clear.* · Created by Moaz Negm

A pronunciation fix. The American English voice is replaced; everything else is unchanged.

### Fixed
- **American pronunciation sounded rushed and distorted.** The 1.0.0 American voice (`en_US-ljspeech-high`) was trained on *British* phonemes, so it said words such as *schedule*, *car* and *tomato* the British way, and it squeezed single words (“love” lasted about 0.2 seconds instead of about 0.5).
- The new American voice, **Kathleen** (`en_US-kathleen-medium`, CC0 recordings; base model trained on the CC BY 4.0 Hi-Fi TTS dataset), is driven by American English phonemes and speaks single words at a natural length.
- Audio cached by 1.0.0 is deleted automatically, so the old American recordings are never played again.
- American clips start with a short moment of silence so the first sound is not cut off by the audio device.

### Unchanged
- The British voice (Cori), the design, the dictionary database 2026.12.1 and all features.
- Your favourites, notes, vocabulary lists, history, progress and settings. Installing 1.0.1 over 1.0.0 keeps them.
- Everything works offline.

### Downloads
| File | |
|---|---|
| `Unravel-Setup-1.0.1.exe` | Installer (recommended; installs over 1.0.0) |
| `Unravel-Portable-1.0.1.zip` | Portable version |
| `Unravel-Source-1.0.1.zip` | Source code |
| `unravel-dictionary-2026.12.1.zip` | Dictionary database only (same as 1.0.0) |
| `Unravel-Voices-1.0.1.zip` | Voice engine and voices only |
| `espeak-ng-source-GPL-3.0.zip` | eSpeak NG source code (GPL-3.0) |
| `SHA256SUMS.txt` | SHA-256 checksums |
| `unravel-update-manifest.json` + `.sig` | Signed update information used by *Check for updates* |

Not code-signed: Windows SmartScreen may warn on first run (*More info → Run anyway*).
