"""Audit: evaluate one British voice on the common-word list.
Usage: uk_candidates.py PIPER_DIR MODEL WORDS OUT_DIR PERIOD(0/1) GUARD(0/1)
GUARD: up to 9 candidates per word; the first whose speech fits 0.55 s + 0.11 s per letter is kept."""
import json, math, os, struct, subprocess, sys, wave
piper_dir, model, words_file, out, period, guard = sys.argv[1:7]
period, guard = period == "1", guard == "1"
os.makedirs(out, exist_ok=True)
here = os.path.dirname(os.path.abspath(__file__))
words = [w for w in open(words_file).read().split() if w]
cfg = json.load(open(model + ".json", encoding="utf-8"))
multi = [k for k in cfg["phoneme_id_map"] if len(k) != 1]
use_model = model
phon = None
if multi:
    conv = os.path.join(out, "model.onnx")
    if not os.path.exists(conv): os.symlink(os.path.abspath(model), conv)
    subprocess.run([sys.executable, os.path.join(here, "make_text_config.py"), model + ".json", conv + ".json"], check=True)
    use_model = conv
    voice = cfg["espeak"]["voice"]
    texts = [w + ("." if period else "") for w in words]
    r = subprocess.run([sys.executable, os.path.join(here, "espeak_phonemize.py"), os.path.join(piper_dir, "libespeak-ng.so.1"), piper_dir, voice],
                       input="\n".join(texts) + "\n", capture_output=True, text=True, check=True)
    phon = r.stdout.split("\n")[:len(words)]
def inp(i): return phon[i] if phon else words[i] + ("." if period else "")
def speech(p):
    x = wave.open(p); n = x.getnframes(); sr = x.getframerate(); s = struct.unpack("<%dh" % n, x.readframes(n)); hop = sr // 200
    db = [10 * math.log10(sum(a * a for a in s[k:k + hop]) / len(s[k:k + hop]) / 32768 ** 2 + 1e-18) for k in range(0, n, hop)]
    pk = max(db); act = [k for k, d in enumerate(db) if d > pk - 40]
    return (act[-1] - act[0] + 1) * hop / sr if act else 0
def run(items):
    with open(os.path.join(out, "in.jsonl"), "w", encoding="utf-8") as f:
        for t, o in items: f.write(json.dumps({"text": t, "output_file": o}, ensure_ascii=False) + "\n")
    subprocess.run([os.path.join(piper_dir, "piper"), "--model", use_model, "--json-input", "--sentence_silence", "0.1"],
                   stdin=open(os.path.join(out, "in.jsonl"), encoding="utf-8"), stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True)
chosen = {}
pending = list(range(len(words)))
batches = 3 if guard else 1
per = 3 if guard else 1
for b in range(batches):
    if not pending: break
    run([(inp(i), os.path.join(out, f"{i:04d}-{b}-{k}.wav")) for i in pending for k in range(per)])
    still = []
    for i in pending:
        cands = [os.path.join(out, f"{i:04d}-{b}-{k}.wav") for k in range(per)]
        lim = 0.55 + 0.11 * sum(c.isalnum() for c in words[i])
        good = [c for c in cands if speech(c) <= lim]
        if good or not guard: chosen[i] = (good or cands)[0]
        else:
            chosen[i] = min(cands, key=speech); still.append(i)
    pending = still
from faster_whisper import WhisperModel
asr = WhisperModel("small.en", device="cpu", compute_type="int8")
rows = []
for i, w in enumerate(words):
    p = chosen[i]; sp = speech(p)
    segs, _ = asr.transcribe(p, beam_size=5, language="en", vad_filter=False)
    text = " ".join(t.text.strip() for t in segs).strip()
    rows.append({"word": w, "speech_s": round(sp, 2), "heard": text, "match": "".join(c for c in text.lower() if c.isalpha()) == w, "file": os.path.basename(p)})
json.dump(rows, open(os.path.join(out, "scan.json"), "w"), indent=1)
long = [r for r in rows if r["speech_s"] > 1.5 and len(r["word"]) <= 6]
print(f"SUMMARY model={os.path.basename(model)} period={period} guard={guard} words={len(rows)} match={sum(r['match'] for r in rows)} long={len(long)} unresolved={len(pending)} long_list={[r['word'] for r in long]}")
