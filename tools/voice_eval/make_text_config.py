# Convert a piper 1.5 voice config into a text-phoneme config for the 2023 engine with PUA diphthongs
import json, sys
PUA = {'aɪ': '', 'aʊ': '', 'ɔɪ': '', 'eɪ': '', 'oʊ': ''}
d = json.load(open(sys.argv[1], encoding='utf-8'))
m = d['phoneme_id_map']
for k, c in PUA.items():
    if k in m: m[c] = m.pop(k)
bad = [k for k in m if len(k) != 1]
assert not bad, bad
d['unravel_phonemizer'] = {'espeak_voice': d['espeak']['voice'], 'merge': {k: v for k, v in PUA.items()}}
d['phoneme_type'] = 'text'
json.dump(d, open(sys.argv[2], 'w', encoding='utf-8'), ensure_ascii=False, indent=2)
