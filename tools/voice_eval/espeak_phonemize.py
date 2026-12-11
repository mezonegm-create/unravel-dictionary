"""Reference phonemiser: the same steps Unravel's EspeakPhonemizer (C#) performs, via ctypes.

It mirrors piper-phonemize (clause loop with terminators, NFD, language-flag removal, clause
punctuation) and then joins the five English diphthongs into single tokens, as the current Piper
does when training (voices whose config has "aɪ", "aʊ", "ɔɪ", "eɪ", "oʊ" in phoneme_id_map).

Usage: espeak_phonemize.py LIBESPEAK DATA_PARENT_DIR VOICE  (text lines on stdin, phonemes on stdout)
"""
import ctypes, sys, unicodedata

PUNCT = {0x80028: ".", 0x82028: "?", 0x8302D: "!", 0x41014: ", ", 0x4001E: ": ", 0x4101E: "; "}
PUA = {"aɪ": "", "aʊ": "", "ɔɪ": "", "eɪ": "", "oʊ": ""}

lib = ctypes.CDLL(sys.argv[1])
lib.espeak_Initialize.argtypes = [ctypes.c_int, ctypes.c_int, ctypes.c_char_p, ctypes.c_int]
assert lib.espeak_Initialize(1, 0, sys.argv[2].encode(), 0) > 0
lib.espeak_SetVoiceByName.argtypes = [ctypes.c_char_p]
assert lib.espeak_SetVoiceByName(sys.argv[3].encode()) == 0
f = lib.espeak_TextToPhonemesWithTerminator
f.restype = ctypes.c_char_p
f.argtypes = [ctypes.POINTER(ctypes.c_void_p), ctypes.c_int, ctypes.c_int, ctypes.POINTER(ctypes.c_int)]


def phonemize(text):
    buf = ctypes.create_string_buffer(text.encode("utf-8"))
    ptr = ctypes.c_void_p(ctypes.addressof(buf))
    term = ctypes.c_int(0)
    out = []
    while ptr.value:
        ph = unicodedata.normalize("NFD", f(ctypes.byref(ptr), 0, 0x02, ctypes.byref(term)).decode("utf-8"))
        flag = False
        for ch in ph:
            if flag:
                flag = ch != ")"
            elif ch == "(":
                flag = True
            else:
                out.append(ch)
        out.append(PUNCT.get(term.value & 0xFFFFF, ""))
        if term.value & 0x80000:
            out.append(" ")
    s = "".join(out).strip()
    for k, v in PUA.items():
        s = s.replace(k, v)
    return s


for line in sys.stdin:
    print(phonemize(line.rstrip("\n")), flush=True)
