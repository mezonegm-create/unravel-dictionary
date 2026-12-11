"""Transcribe every WAV in a folder with Whisper (faster-whisper) as an intelligibility check.

Usage: transcribe.py FOLDER OUT.json
"""
import json, os, re, sys
from faster_whisper import WhisperModel

model = WhisperModel("small.en", device="cpu", compute_type="int8")
out = {}
for f in sorted(os.listdir(sys.argv[1])):
    if not f.endswith(".wav"):
        continue
    segs, _ = model.transcribe(os.path.join(sys.argv[1], f), beam_size=5, language="en", vad_filter=False)
    text = " ".join(s.text.strip() for s in segs).strip()
    out[f] = text
    print(f"{f:55s} -> {text}")
json.dump(out, open(sys.argv[2], "w"), indent=1)
