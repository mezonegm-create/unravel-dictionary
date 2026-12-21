Unravel offline voices
======================

piper/    Piper text-to-speech engine 2023.11.14-2 for Windows x64 (MIT licence).
          Contains eSpeak NG (GPL-3.0-or-later) for phonemisation; its source code is
          published on the Unravel release page as espeak-ng-source-GPL-3.0.zip.
voices/   en_GB-cori-high      British English voice (Bryce Beattie; trained on public-domain LibriVox audio)
          en_GB-cori-medium    Backup model of the same British reader (Cori Samuel), from the Hi-Fi TTS
                               dataset (NVIDIA, CC BY 4.0). Used only for the few words the main British
                               model cannot say cleanly. Its .onnx.json is converted for Unravel; the
                               original is in licenses/.
          en_US-kathleen-medium  American English voice (Open Home Foundation voice-datasets, CC0;
                               base model trained on Hi-Fi TTS reader 92, NVIDIA, CC BY 4.0).
                               Its .onnx.json is converted for Unravel; the original is in licenses/.
licenses/ Licence texts.

Both voices are synthesized speech generated on your computer. No internet connection is used.
