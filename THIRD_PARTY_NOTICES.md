# Third-party notices

Unravel — Advanced English Dictionary. Copyright (c) 2026 Moaz Negm. Application code: MIT License.

Unravel includes or uses the following third-party components. Their licences are not changed by Unravel's MIT License. Dictionary and voice data are described in detail in [DATA_LICENSES.md](DATA_LICENSES.md).

## Bundled with the application

| Component | Version | Licence | Copyright / source |
|---|---|---|---|
| .NET runtime and Windows Presentation Foundation (WPF), Windows Forms | 10.0 | MIT | .NET Foundation and Contributors — https://github.com/dotnet |
| Microsoft.Data.Sqlite | 10.0.16 | MIT | .NET Foundation |
| SQLitePCLRaw (e_sqlite3 bundle) | via Microsoft.Data.Sqlite | Apache-2.0 | Eric Sink — https://github.com/ericsink/SQLitePCL.raw |
| SQLite | bundled by SQLitePCLRaw | Public domain | https://sqlite.org |
| System.Speech | 10.0.16 | MIT | .NET Foundation (used only as a fallback when the bundled voices are missing) |
| Piper text-to-speech | 2023.11.14-2 | MIT | Copyright (c) 2022 Michael Hansen — https://github.com/rhasspy/piper |
| piper-phonemize | bundled with Piper | MIT | Michael Hansen — https://github.com/rhasspy/piper-phonemize |
| ONNX Runtime | bundled with Piper | MIT | Copyright (c) Microsoft Corporation |
| eSpeak NG | bundled with Piper | GPL-3.0-or-later | eSpeak NG contributors — source code: `espeak-ng-source-GPL-3.0.zip` on the release page |
| Piper voice `en_GB-cori-high` | piper-voices | see DATA_LICENSES.md | Bryce Beattie; training data public domain (LibriVox) |
| Piper voice `en_GB-cori-medium` (since 1.0.2, backup British model) | piper-voices | see DATA_LICENSES.md | Hi-Fi TTS reader 92, Cori Samuel (NVIDIA, CC BY 4.0) |
| Piper voice `en_US-kathleen-medium` (since 1.0.1) | piper-voices | see DATA_LICENSES.md | Open Home Foundation voice-datasets (CC0); base model trained on Hi-Fi TTS reader 92 (NVIDIA, CC BY 4.0) |

## Data used to build the dictionary

| Data | Licence |
|---|---|
| English Wiktionary via Wiktextract / Kaikki.org | CC BY-SA 4.0 (and GFDL) |
| Open English WordNet 2025 | CC BY 4.0 (+ Princeton WordNet 3.0 licence) |
| wordfreq 3.1.1 (ranking only, not shipped) | data CC BY-SA 4.0, code Apache-2.0 |

## Build and test tools (not shipped)

Inno Setup (Inno Setup licence, Jordan Russell), xUnit (Apache-2.0), Microsoft.NET.Test.Sdk (MIT), Python 3 (PSF licence), Pillow (MIT-CMU, icon drawing), FFmpeg (LGPL/GPL, used only by CI to record the demo video), GitHub Actions.

## Trademarks

Unravel is an independent project. It is not affiliated with, endorsed by or connected to Oxford University Press, the "Oxford Genie" product or any dictionary publisher. "Windows", "Microsoft Word" and "Microsoft Edge" are trademarks of Microsoft Corporation; "Chrome" of Google LLC; "Firefox" of the Mozilla Foundation. They are named only to describe compatibility.

---

### MIT License (Piper, piper-phonemize)

```
MIT License

Copyright (c) 2022 Michael Hansen

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

The full licence texts of Piper, piper-phonemize, ONNX Runtime and eSpeak NG (GPL-3.0) are installed in `speech/licenses/`.
