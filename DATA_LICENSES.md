# Data and voice licences

Unravel's **application code** is MIT-licensed (see `LICENSE`). The MIT License does **not** apply to the dictionary content, the voices or the speech engine described below. Each keeps its own licence.

Every licence below was checked against the source before the data was imported or redistributed (December 2026).

## 1. Dictionary database (`unravel-dictionary.db`, `unravel-dictionary-<version>.zip`)

The database is a derived work and is distributed under **Creative Commons Attribution-ShareAlike 4.0 International (CC BY-SA 4.0)** — the licence required by its Wiktionary content.

| Source | What Unravel uses | Licence | Attribution |
|---|---|---|---|
| **English Wiktionary** (dump of 2026-10-01), machine-readable extract made with **Wiktextract** and published by **Kaikki.org** (`raw-wiktextract-data.jsonl.gz`) | headwords, definitions, examples and dated quotations, IPA (UK/US), syllables, parts of speech, grammar labels, inflections, spelling variants, synonyms, antonyms, derived and related terms, idioms, phrasal verbs, etymology | Wiktionary text: **CC BY-SA 4.0** (also GFDL) — [Wikimedia Terms of Use](https://foundation.wikimedia.org/wiki/Policy:Terms_of_Use) | Wiktionary contributors; Tatu Ylonen, *Wiktextract: Wiktionary as Machine-Readable Structured Data*, LREC 2022 |
| **Open English WordNet 2025** (`english-wordnet-2025.xml.gz`, [globalwordnet/english-wordnet](https://github.com/globalwordnet/english-wordnet)) | definitions and examples for words missing from the Wiktionary extract, synonyms (synsets), antonyms | **CC BY 4.0**; parts derived from Princeton WordNet 3.0 under the **WordNet 3.0 licence** | Open English WordNet contributors; Princeton University "About WordNet." WordNet. Princeton University. 2010 |
| **wordfreq** 3.1.1 data (Robyn Speer) | word frequencies, used only to choose and rank headwords; no frequency data is shipped | data **CC BY-SA 4.0**, code Apache-2.0 | Robyn Speer, *wordfreq* (Zenodo, doi:10.5281/zenodo.7199437) |

Not used, by design: any content from Oxford, Cambridge, Longman, Collins, Merriam-Webster or any other commercial dictionary. CEFR levels are **not** included because no openly licensed CEFR word list was found (the English Vocabulary Profile and the Oxford 3000/5000 are proprietary).

The WordNet 3.0 licence requires this notice to be kept:

> WordNet Release 3.0 This software and database is being provided to you, the LICENSEE, by Princeton University under the following license. By obtaining, using and/or copying this software and database, you agree that you have read, understood, and will comply with these terms and conditions.: Permission to use, copy, modify and distribute this software and database and its documentation for any purpose and without fee or royalty is hereby granted, provided that you agree to comply with the following copyright notice and statements, including the disclaimer, and that the same appear on ALL copies of the software, database and documentation, including modifications that you make for internal use or for distribution. WordNet 3.0 Copyright 2006 by Princeton University. All rights reserved. THIS SOFTWARE AND DATABASE IS PROVIDED "AS IS" AND PRINCETON UNIVERSITY MAKES NO REPRESENTATIONS OR WARRANTIES, EXPRESS OR IMPLIED. BY WAY OF EXAMPLE, BUT NOT LIMITATION, PRINCETON UNIVERSITY MAKES NO REPRESENTATIONS OR WARRANTIES OF MERCHANT- ABILITY OR FITNESS FOR ANY PARTICULAR PURPOSE OR THAT THE USE OF THE LICENSED SOFTWARE, DATABASE OR DOCUMENTATION WILL NOT INFRINGE ANY THIRD PARTY PATENTS, COPYRIGHTS, TRADEMARKS OR OTHER RIGHTS. The name of Princeton University or Princeton may not be used in advertising or publicity pertaining to distribution of the software and/or database. Title to copyright in this software, database and any associated documentation shall at all times remain with Princeton University and LICENSEE agrees to preserve same.

**Share-alike:** if you redistribute a modified version of the database you must license it under CC BY-SA 4.0 and keep the attributions above. The build scripts in `tools/dbbuild/` (MIT) let anyone rebuild it from the public sources.

## 2. Pronunciation voices (`speech/voices/`, `Unravel-Voices-<version>.zip`)

Both voices are **synthesized** by a neural text-to-speech model running on the user's computer. They are not recordings of human speakers, and the app labels them as synthesized.

| Accent | Model | Training data | Licence | Author |
|---|---|---|---|---|
| UK (British English) | `en_GB-cori-high` | ~24 h of public-domain LibriVox audiobook recordings; trained from scratch | dataset: **public domain**; model distributed in [rhasspy/piper-voices](https://huggingface.co/rhasspy/piper-voices) (repository licence: MIT) | Bryce Beattie |
| US (American English), since 1.0.1 | `en_US-kathleen-medium` | "Kathleen" recordings from the Open Home Foundation [voice-datasets](https://github.com/OHF-Voice/voice-datasets); fine-tuned from the `en_US-hifi_tts_92` base model, which was trained on reader 92 of the Hi-Fi Multi-Speaker English TTS Dataset (NVIDIA) | Kathleen dataset: **CC0**; Hi-Fi TTS dataset: **CC BY 4.0** (Bakhturina, Lavrukhin, Ginsburg and Zhang, *Hi-Fi Multi-Speaker English TTS Dataset*, Interspeech 2021); model distributed in rhasspy/piper-voices (repository licence: MIT) | Open Home Foundation / Piper contributors |
| UK backup model, since 1.0.2 | `en_GB-cori-medium` | the same reader, Cori Samuel: 27.3 h of her LibriVox recordings in the Hi-Fi Multi-Speaker English TTS Dataset (NVIDIA, reader 92); fine-tuned from the `hifi_tts_92` base model with British (`en-gb-x-rp`) phonemes. Used only for the few words the main British model cannot say cleanly | Hi-Fi TTS dataset: **CC BY 4.0** (Bakhturina, Lavrukhin, Ginsburg and Zhang, Interspeech 2021); model distributed in rhasspy/piper-voices (repository licence: MIT) | Piper contributors |
| US in 1.0.0 (replaced) | `en_US-ljspeech-high` | LJ Speech dataset (public domain) | — | Bryce Beattie |

The model cards are shipped next to the models (`*.MODEL_CARD.txt`). The American voice's `.onnx.json` is converted for Unravel (text-phoneme mode, the five diphthongs mapped to private-use characters); the original file is kept as `licenses/en_US-kathleen-medium.onnx.json.original`. The same is done for `en_GB-cori-medium` (original in `licenses/en_GB-cori-medium.onnx.json.original`).

Why the American voice changed in 1.0.1: `en_US-ljspeech-high` was trained on British-English eSpeak phonemes (its config says `"voice": "en"`), so it pronounced words such as *schedule*, *car* and *tomato* the British way, and it compressed isolated words ("love" lasted about 0.2 s). The two accents use two different models trained on two different speakers. No dialect-specific IPA was invented: IPA shown in entries comes only from the dictionary sources above.

## 3. Speech engine (`speech/piper/`)

| Component | Licence | Notes |
|---|---|---|
| **Piper** 2023.11.14-2 (`piper.exe`), Michael Hansen / Rhasspy | MIT | runs as a separate process |
| **piper-phonemize** (`piper_phonemize.dll`) | MIT | |
| **ONNX Runtime** (`onnxruntime.dll`) | MIT | Microsoft |
| **eSpeak NG** (`espeak-ng.dll`, `espeak-ng-data/`) | **GPL-3.0-or-later** | used by Piper to turn text into phonemes. Because it is distributed in binary form, the corresponding source code is published on every release page as `espeak-ng-source-GPL-3.0.zip` (rhasspy/espeak-ng commit 0f65aa301e0d6bae5e172cc74197d32a6182200f). Unravel's own code does not link to it; it is a separate program component. |

Licence texts are included in `speech/licenses/`.

## 4. Summary

| Part | Licence |
|---|---|
| Unravel application source code, build scripts, icon and artwork | MIT — Copyright (c) 2026 Moaz Negm |
| Dictionary database | CC BY-SA 4.0 (Wiktionary-derived), with CC BY 4.0 and WordNet 3.0 licence parts |
| Voices | British: public-domain training data; American: CC0 data on a CC BY 4.0 base dataset (attribution required); MIT-licensed model repository |
| Piper, ONNX Runtime, piper-phonemize | MIT |
| eSpeak NG | GPL-3.0-or-later (source on the release page) |
| .NET runtime, WPF, Microsoft.Data.Sqlite, System.Speech | MIT |
| SQLite | public domain |
