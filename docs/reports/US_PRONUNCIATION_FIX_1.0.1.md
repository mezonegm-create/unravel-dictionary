# Unravel 1.0.1 — American pronunciation fix (report)

Branch `fix/us-voice-1.0.1` (not merged, not published). 2026-12-12.

## Root cause
1. **The 1.0.0 American model was trained on British phonemes.** `en_US-ljspeech-high.onnx.json` says `"espeak": {"voice": "en"}`, so Piper fed it British eSpeak phonemes: schedule → `ʃˈɛdjuːl` ("shed-yool"), car → `kˈɑː` (no r), water → `wˈɔːtə`, tomato → `təmˈɑːtəʊ`. Forcing American phonemes on that model makes it worse (out of its training).
2. **The model compresses isolated words.** Generated "love" = 0.19 s of speech (Cori 0.5–0.6 s). The user's recording shows the same: UK "love" 0.58 s ×3, US 0.17 s ×4. Full sentences were normal length, so the app's speed setting, length_scale (1.00 for both), sample rate (22,050 Hz in config, WAV header and playback), 44-byte PCM header and playback path were all correct; nothing was truncated by the player.
3. **Cache had no voice id in its key** (`accent|speed|text`), so any voice change would keep serving old audio.
4. US clips start at sample 0 (no lead-in), so an audio device that starts slowly can swallow the first consonant.

## Fix
- New American voice **en_US-kathleen-medium** (Kathleen dataset CC0, Open Home Foundation voice-datasets; fine-tuned from the en_US-hifi_tts_92 base model, Hi-Fi TTS reader 92, NVIDIA, CC BY 4.0; model repo MIT). Chosen from 20 single-speaker US Piper voices by licence, speech-recogniser (Whisper) intelligibility and natural word length. Excluded for licence: lessac (Blizzard licence), ryan, hfc_* (non-commercial), amy, kusal (unclear).
- These newer voices were trained with the diphthongs aɪ aʊ ɔɪ eɪ oʊ as single tokens (embedding rows 161–165 trained; rows for lone e/a/o untrained). The 2023 Piper engine cannot express that, so Unravel now phonemises American English itself (`EspeakPhonemizer`, P/Invoke to the bundled espeak-ng.dll, same steps as piper-phonemize; unit-tested against a Python reference) and passes the phonemes to the same piper.exe in text-phoneme mode (config converted; original kept in `licenses/`).
- Audio cache v2 keyed by voice id; 1.0.0 cache folders deleted on first start.
- WAV reader walks RIFF chunks; output sample rate checked against the voice config.
- US clips get a 60 ms lead-in with a 3 ms fade. British files are left exactly as Piper writes them.
- Installer deletes the 1.0.0 US model on update.
- British voice, Piper engine and eSpeak data are taken from the published 1.0.0 voice package: `en_GB-cori-high.onnx` SHA-256 470b4dd6…5903, `.onnx.json` 9e7fb5b5…adec (byte-identical).

## Tests (GitHub Windows runners)
- Unit tests Linux and Windows pass, incl. phonemiser = reference on 8 cases, WAV and cache tests.
- App self-test: online 120 pass / 0 fail / 8 not tested (Edge and Chrome did not open the test page in time on the runner); offline (firewall) 122 / 0 / 6. New checks: US voice uses en-us phonemes; UK voice unchanged; US single words ≥ 60 % of UK length.
- Installer: fresh install, uninstall, portable, and **upgrade 1.0.0 → 1.0.1**: old US model removed, Cori files unchanged, userdata.db and settings.json byte-identical, 1.0.0 cached audio removed, app starts. All PASS.
- Not tested: a person listening (that is the samples step).

## Samples
`/mnt/project-files/unravel/audio-samples-1.0.1/` — UK Cori and US Kathleen made by the real Windows build; old US LJ made with the same 1.0.0 model and settings. `DURATIONS.md`, `Compare-UK-then-new-US-then-old-US.mp3`.

## Publishing (waits for approval)
Sign `unravel-update-manifest.json` from staging with `tools/release/sign_manifest.py` and the existing key, commit `release/1.0.1/unravel-update-manifest.json.sig`, merge the branch to main, run *Publish release* for 1.0.1.
