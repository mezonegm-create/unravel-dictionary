"""Measure Piper voice output: total length, speech span, onset/offset silence, peak level.

Usage: measure.py OUT.json WAV [WAV ...]
"""
import json, math, struct, sys, wave


def analyse(path, thr_db=-40.0, win=0.005):
    w = wave.open(path)
    sr, ch, sw, n = w.getframerate(), w.getnchannels(), w.getsampwidth(), w.getnframes()
    raw = w.readframes(n)
    hdr = open(path, "rb").read(64)
    data_off = hdr.find(b"data") + 8 if b"data" in hdr else -1
    samples = struct.unpack("<%dh" % (len(raw) // 2), raw)
    hop = max(1, int(sr * win))
    frames = []
    for i in range(0, len(samples), hop):
        seg = samples[i:i + hop]
        rms = math.sqrt(sum(x * x for x in seg) / max(1, len(seg))) / 32768.0
        frames.append(20 * math.log10(rms + 1e-9))
    peak = max(frames) if frames else -180
    active = [i for i, f in enumerate(frames) if f > peak + thr_db]
    start = active[0] * win if active else 0.0
    end = (active[-1] + 1) * win if active else 0.0
    return {
        "file": path.split("/")[-1], "sample_rate": sr, "channels": ch, "bits": sw * 8,
        "header_bytes": data_off, "total_s": round(n / sr, 3), "speech_s": round(end - start, 3),
        "lead_silence_s": round(start, 3), "tail_silence_s": round(n / sr - end, 3),
        "first_sample_abs": abs(samples[0]) if samples else 0,
        "peak_dbfs": round(peak, 1),
    }


if __name__ == "__main__":
    rows = [analyse(p) for p in sys.argv[2:]]
    json.dump(rows, open(sys.argv[1], "w"), indent=1)
    for r in rows:
        print(f"{r['file']:48s} {r['sample_rate']}Hz total={r['total_s']:.3f}s speech={r['speech_s']:.3f}s lead={r['lead_silence_s']:.3f}s")
