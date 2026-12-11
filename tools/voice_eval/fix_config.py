"""Make a newer Piper voice config readable by the Piper 2023.11.14-2 engine that Unravel ships.

Configs re-exported by newer Piper releases (piper_version 1.5.x) add phoneme_id_map entries whose
key is more than one character (for example "aɪ"). The 2023 engine rejects such entries, and it never
produces them (its eSpeak phonemiser emits one code point per phoneme). This script removes only those
entries and reports whether the remaining map is the standard 157-symbol map the models were trained with.

Usage: fix_config.py IN.onnx.json OUT.onnx.json [REFERENCE.onnx.json]
"""
import json
import sys

src = json.load(open(sys.argv[1], encoding="utf-8"))
m = src["phoneme_id_map"]
multi = {k: v for k, v in m.items() if len(k) != 1}
src["phoneme_id_map"] = {k: v for k, v in m.items() if len(k) == 1}
if len(sys.argv) > 3:
    ref = json.load(open(sys.argv[3], encoding="utf-8"))["phoneme_id_map"]
    same = ref == src["phoneme_id_map"]
    print(f"{sys.argv[1]}: removed {len(multi)} multi-character entries {sorted(multi)}; "
          f"remaining map identical to reference: {same}")
json.dump(src, open(sys.argv[2], "w", encoding="utf-8"), ensure_ascii=False, indent=2)
