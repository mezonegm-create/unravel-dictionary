"""Transcribe every audio file in a folder with faster-whisper; write <name>.json (text + word timings)."""
import json, os, sys, glob
from faster_whisper import WhisperModel

model_name, src, dst = sys.argv[1], sys.argv[2], sys.argv[3]
m = WhisperModel(model_name, device="cpu", compute_type="int8")
files = sorted(f for f in glob.glob(os.path.join(src, "**", "*"), recursive=True)
               if f.lower().endswith((".mp3", ".wav", ".m4a", ".flac")))
summary = []
for f in files:
    segs, info = m.transcribe(f, language="en", beam_size=5, word_timestamps=True, vad_filter=False,
                              condition_on_previous_text=False)
    words, text = [], []
    for s in segs:
        text.append(s.text)
        for w in s.words or []:
            words.append([round(w.start, 3), round(w.end, 3), w.word, round(w.probability, 3)])
    rel = os.path.relpath(f, src)
    d = {"file": rel, "model": model_name, "duration": round(info.duration, 3), "text": "".join(text).strip(), "words": words}
    out = os.path.join(dst, rel + ".json")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    json.dump(d, open(out, "w"), indent=1)
    summary.append(f"{rel}\t{d['text']}")
    print(rel, "=>", d["text"], flush=True)
open(os.path.join(dst, "summary.tsv"), "w").write("\n".join(summary) + "\n")
