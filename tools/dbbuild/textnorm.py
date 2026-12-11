"""Text normalisation shared by the Unravel database builder.

The C# side (Unravel.Core/TextNormalizer.cs) implements exactly the same rules,
so a search key produced here matches a key produced by the application.
"""
import re
import unicodedata

_APOS = {"’": "'", "‘": "'", "ʼ": "'", "`": "'", "´": "'"}
_DASH = {"‐": "-", "‑": "-", "‒": "-", "–": "-", "—": "-", "−": "-"}
_WS = re.compile(r"\s+")


def clean(text: str) -> str:
    """Unicode-normalise (NFC), unify quotes/dashes and collapse whitespace."""
    if text is None:
        return ""
    t = unicodedata.normalize("NFC", text)
    for a, b in _APOS.items():
        t = t.replace(a, b)
    for a, b in _DASH.items():
        t = t.replace(a, b)
    return _WS.sub(" ", t).strip()


def norm_key(text: str) -> str:
    """Search key: lower case, accents removed, quotes/dashes unified."""
    t = clean(text).lower()
    t = unicodedata.normalize("NFD", t)
    t = "".join(c for c in t if unicodedata.category(c) != "Mn")
    return unicodedata.normalize("NFC", t)


_TOKEN = re.compile(r"[A-Za-z][A-Za-z'\-]*")


def tokens(text: str):
    return _TOKEN.findall(text or "")
