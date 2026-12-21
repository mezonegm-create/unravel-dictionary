"""Audit: synthesize a word list with one voice the way Unravel 1.0.1 does, measure and transcribe.
Usage: audit_scan.py PIPER_DIR MODEL WORDS OUT_DIR MODE   (MODE: text = plain text like the UK voice,
       phon = Unravel's own en-us phonemiser like the US voice)"""
import json, math, os, struct, subprocess, sys, wave
piper_dir, model, words_file, out, mode = sys.argv[1:6]
os.makedirs(out, exist_ok=True)
words = [w for w in open(words_file).read().split() if w]
here = os.path.dirname(os.path.abspath(__file__))
inputs = words
if mode == "phon":
    r = subprocess.run([sys.executable, os.path.join(here, "espeak_phonemize.py"), os.path.join(piper_dir, "libespeak-ng.so.1"), piper_dir, "en-us"],
                       input="\n".join(words) + "\n", capture_output=True, text=True, check=True)
    inputs = r.stdout.split("\n")[:len(words)]
with open(os.path.join(out, "in.jsonl"), "w") as f:
    for i, t in enumerate(inputs):
        f.write(json.dumps({"text": t, "output_file": os.path.join(out, f"{i:04d}.wav")}) + "\n")
subprocess.run([os.path.join(piper_dir, "piper"), "--model", model, "--json-input", "--sentence_silence", "0.1"],
               stdin=open(os.path.join(out, "in.jsonl")), stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True)
from faster_whisper import WhisperModel
asr = WhisperModel("small.en", device="cpu", compute_type="int8")
rows = []
for i, w in enumerate(words):
    p = os.path.join(out, f"{i:04d}.wav")
    x = wave.open(p); n = x.getnframes(); sr = x.getframerate(); s = struct.unpack("<%dh" % n, x.readframes(n))
    hop = sr // 200; db = []
    for k in range(0, n, hop):
        seg = s[k:k + hop]; db.append(10 * math.log10(sum(v * v for v in seg) / len(seg) / 32768 ** 2 + 1e-18))
    pk = max(db); act = [k for k, v in enumerate(db) if v > pk - 40]
    speech = (act[-1] - act[0] + 1) * hop / sr if act else 0
    segs, _ = asr.transcribe(p, beam_size=5, language="en", vad_filter=False)
    text = " ".join(t.text.strip() for t in segs).strip()
    norm = "".join(c for c in text.lower() if c.isalpha())
    rows.append({"word": w, "total_s": round(n / sr, 2), "speech_s": round(speech, 2), "heard": text, "match": norm == w})
    print(f"{w:16s} {n/sr:5.2f}s speech={speech:5.2f}s heard='{text}'", flush=True)
json.dump(rows, open(os.path.join(out, "scan.json"), "w"), indent=1)
long = [r for r in rows if r["speech_s"] > 1.5 and len(r["word"]) <= 6]
print(f"SUMMARY words={len(rows)} exact_transcript_match={sum(r['match'] for r in rows)} speech_over_1.5s_for_<=6_letters={len(long)}")
