#!/usr/bin/env python3
"""Build the Unravel dictionary database (SQLite) from open linguistic data.

Sources (all verified as redistributable, see DATA_LICENSES.md):
  * English Wiktionary, machine-readable extract by Wiktextract / Kaikki.org
    (text licensed CC BY-SA 4.0 and GFDL)
  * Open English WordNet (CC BY 4.0; parts derived from Princeton WordNet 3.0)
  * wordfreq word-frequency data (CC BY-SA 4.0) - used only for ranking/selection

Usage:
  python build_db.py --wiktionary kaikki-English.jsonl[.gz] --oewn english-wordnet-2025.xml.gz \
                     --out unravel-dictionary.db --db-version 2026.12.1

The script makes two passes over the Wiktionary JSONL so it never needs to hold
the whole dump in memory.
"""
import argparse
import gzip
import io
import json
import os
import re
import sqlite3
import sys
import time
import zlib
from collections import Counter, defaultdict

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from textnorm import clean, norm_key, tokens  # noqa: E402
from oewn import OEWN  # noqa: E402

try:
    from wordfreq import zipf_frequency
except ImportError:  # pragma: no cover - wordfreq is in requirements.txt
    def zipf_frequency(word, lang):
        return 0.0

SCHEMA_VERSION = 1

EXCLUDED_POS = {"name", "character", "symbol", "punct", "romanization", "syllable", "num"}
AFFIX_POS = {"prefix", "suffix", "infix", "interfix", "affix", "circumfix", "combining_form"}
PHRASE_POS = {"phrase", "prep_phrase", "proverb"}
PARTICLES = {"up", "down", "out", "off", "in", "on", "away", "back", "over", "through", "around",
             "about", "along", "by", "for", "after", "into", "with", "across", "apart", "aside",
             "ahead", "forward", "together", "under", "upon", "round", "behind", "past", "to"}
POS_NAMES = {
    "noun": "noun", "verb": "verb", "adj": "adjective", "adv": "adverb", "pron": "pronoun",
    "prep": "preposition", "conj": "conjunction", "intj": "interjection", "det": "determiner",
    "article": "article", "particle": "particle", "num": "numeral", "phrase": "phrase",
    "prep_phrase": "prepositional phrase", "proverb": "proverb", "prefix": "prefix",
    "suffix": "suffix", "infix": "infix", "interfix": "interfix", "affix": "affix",
    "combining_form": "combining form", "abbrev": "abbreviation", "contraction": "contraction",
    "postp": "postposition", "circumfix": "circumfix",
}
BAD_SENSE_TAGS = {"no-gloss", "misspelling", "form-of", "alt-of", "rare-form"}
DISPLAY_TAGS = {
    "informal", "formal", "colloquial", "slang", "vulgar", "offensive", "derogatory", "humorous",
    "figuratively", "literally", "literary", "poetic", "archaic", "obsolete", "dated", "rare",
    "British", "UK", "US", "Canada", "Australia", "Ireland", "Scotland", "New-Zealand", "India",
    "South-Africa", "Commonwealth", "regional", "dialectal", "nonstandard", "euphemistic",
    "countable", "uncountable", "transitive", "intransitive", "ditransitive", "ergative",
    "reflexive", "usually", "plural", "singular", "collective", "mass-noun", "not-comparable",
    "comparable", "auxiliary", "modal", "impersonal", "idiomatic", "historical", "technical",
    "Internet", "childish", "endearing", "pejorative", "ironic", "sarcastic", "proscribed",
    "abbreviation", "acronym", "initialism", "attributive", "predicative", "postpositional",
    "copulative", "stative", "with-infinitive", "with-gerund", "in-the-plural", "uncommon",
}
GRAMMAR_TAGS = {"countable", "uncountable", "transitive", "intransitive", "ditransitive",
                "reflexive", "ergative", "auxiliary", "modal", "impersonal", "not-comparable",
                "comparable", "plural-only", "singular-only", "collective", "attributive",
                "predicative", "copulative", "stative"}

FORM_LABELS = [
    ({"past", "participle"}, "past participle"),
    ({"present", "participle"}, "present participle"),
    ({"third-person", "singular", "present"}, "third-person singular"),
    ({"past"}, "past tense"),
    ({"plural"}, "plural"),
    ({"comparative"}, "comparative"),
    ({"superlative"}, "superlative"),
]
SKIP_FORM_TAGS = {"table-tags", "inflection-template", "canonical", "romanization", "class",
                  "obsolete", "archaic", "dialectal", "nonstandard", "misspelling", "rare"}

MINOR_FORM_TAGS = {"obsolete", "archaic", "dialectal", "nonstandard", "rare", "proscribed", "colloquial"}

CITATION = re.compile(r"^(c\. )?\d{3,4}(s)?[,:\-–]")
# Wiktionary puts thesaurus lines such as "Near-synonyms: timeline, timetable" among the usage examples (1.0.2).
THESAURUS_LINE = re.compile(r"^(near[- ])?(synonyms?|antonyms?|hypernyms?|hyponyms?|coordinate terms?|meronyms?|holonyms?|"
                            r"troponyms?|see also)\s*:", re.IGNORECASE)
VARIANT_GLOSS = re.compile(r"^(?:(?:.*?)\b(?:spelling|form|variant)s? of) ([A-Za-z\u00C0-\u024F' \-]+?)\.?$", re.IGNORECASE)
ALLOWED_CHARS = re.compile(r"^[A-Za-zÀ-ɏ' .\-]+$")


def open_text(path):
    if path.endswith(".gz"):
        return io.TextIOWrapper(gzip.open(path, "rb"), encoding="utf-8")
    return open(path, "r", encoding="utf-8")


def iter_records(path):
    with open_text(path) as fh:
        for line in fh:
            line = line.strip()
            if not line:
                continue
            try:
                rec = json.loads(line)
            except json.JSONDecodeError:
                continue
            lc = rec.get("lang_code")
            if lc is not None and lc != "en":
                continue
            if "redirect" in rec or not rec.get("word"):
                continue
            yield rec


def cat_names(obj):
    out = []
    for c in obj.get("categories") or []:
        if isinstance(c, str):
            out.append(c)
        elif isinstance(c, dict) and c.get("name"):
            out.append(c["name"])
    return out


def sense_is_real(s):
    tags = set(s.get("tags") or [])
    if tags & BAD_SENSE_TAGS:
        return False
    if s.get("form_of") or s.get("alt_of"):
        return False
    gl = s.get("glosses") or []
    return bool(gl and gl[-1].strip())


def form_label(tags):
    t = set(tags)
    for need, label in FORM_LABELS:
        if need <= t:
            return label
    return None


def word_ok(word):
    if not ALLOWED_CHARS.match(word):
        return False
    if len(word) > 60 or len(word) < 1:
        return False
    return any(c.isalpha() for c in word)


# ---------------------------------------------------------------------------
# Pass 1: survey every English record
# ---------------------------------------------------------------------------
class Survey:
    def __init__(self):
        self.real_senses = Counter()       # word -> number of real senses
        self.real_pos = defaultdict(set)
        self.idiom = set()
        self.phrasal = set()
        self.abbrev = set()
        self.all_old = {}                  # word -> bool (all real senses obsolete/archaic)
        self.form_of = defaultdict(list)   # form -> [(base, label)]
        self.variant_senses = Counter()    # word -> real senses that only say "X spelling of Y"
        self.variant_targets = defaultdict(list)  # word -> [(target, label)]
        self.alt_of = defaultdict(list)    # variant -> [(base, label)]
        self.records = 0


def survey(path):
    sv = Survey()
    for rec in iter_records(path):
        sv.records += 1
        word = clean(rec["word"])
        pos = rec.get("pos", "")
        senses = rec.get("senses") or []
        cats = " ".join(cat_names(rec)).lower()
        real = 0
        old = True
        for s in senses:
            tags = set(s.get("tags") or [])
            scats = " ".join(cat_names(s)).lower()
            if s.get("form_of") and "misspelling" not in tags:
                lab = form_label(tags) or "form"
                minor = tags & MINOR_FORM_TAGS
                if minor:
                    lab = sorted(minor)[0] + " " + lab
                for f in s["form_of"]:
                    if f.get("word"):
                        sv.form_of[word].append((clean(f["word"]), lab))
            if s.get("alt_of") and "misspelling" not in tags:
                lab = "alternative spelling"
                if tags & {"British", "UK"}:
                    lab = "British spelling"
                elif "US" in tags:
                    lab = "American spelling"
                for f in s["alt_of"]:
                    if f.get("word"):
                        sv.alt_of[word].append((clean(f["word"]), lab))
            if pos in EXCLUDED_POS or not sense_is_real(s):
                continue
            real += 1
            vm = VARIANT_GLOSS.match(clean((s.get("glosses") or [""])[-1]))
            if vm:
                gloss = clean(s["glosses"][-1]).rstrip(".")
                target = clean(vm.group(1))
                prefix = gloss[: gloss.lower().rfind(" of ")].strip()
                if target and target != word and len(prefix) < 80:
                    sv.variant_senses[word] += 1
                    sv.variant_targets[word].append((target, prefix[:1].lower() + prefix[1:] if not prefix[:2].isupper() else prefix))
            if not tags & {"obsolete", "archaic"}:
                old = False
            if "idiomatic" in tags or "idioms" in scats:
                sv.idiom.add(word)
            if "phrasal verbs" in scats:
                sv.phrasal.add(word)
            if tags & {"abbreviation", "acronym", "initialism"}:
                sv.abbrev.add(word)
        if real:
            sv.real_senses[word] += real
            sv.real_pos[word].add(pos)
            sv.all_old[word] = sv.all_old.get(word, True) and old
            if "idioms" in cats or pos in PHRASE_POS:
                sv.idiom.add(word)
            if "phrasal verbs" in cats:
                sv.phrasal.add(word)
            if pos == "abbrev":
                sv.abbrev.add(word)
    return sv


def classify(word, sv):
    pos = sv.real_pos.get(word, set())
    toks = word.split()
    multi = len(toks) > 1
    if multi and word in sv.phrasal:
        return "phrasal_verb"
    if multi and (word in sv.idiom or (pos and pos <= PHRASE_POS)):
        return "idiom"
    if multi and "verb" in pos and len(toks) in (2, 3) and toks[1].lower() in PARTICLES:
        return "phrasal_verb"
    if pos and pos <= AFFIX_POS:
        return "affix"
    if word in sv.abbrev and pos <= {"abbrev", "noun", "adj", "adv", "verb", "intj", "phrase"}:
        return "abbreviation"
    return "phrase" if multi else "word"


def select_headwords(sv, wn, args):
    selected = {}
    reasons = Counter()
    samples = defaultdict(list)
    zipf_cache = {}

    def z(w):
        if w not in zipf_cache:
            zipf_cache[w] = zipf_frequency(w, "en")
        return zipf_cache[w]

    for word, n in sv.real_senses.items():
        if not word_ok(word):
            reasons["rejected: characters"] += 1
            continue
        if sv.variant_senses.get(word, 0) >= n and any(t in sv.real_senses and t != word for t, _ in sv.variant_targets[word]):
            reasons["merged into another headword: spelling/form variant (kept as a redirect)"] += 1
            continue
        kind = classify(word, sv)
        zf = z(word)
        multi = " " in word or "-" in word.strip("-")
        in_wn = wn is not None and wn.has(word)
        cap = word[:1].isupper() and not word.isupper()
        if sv.all_old.get(word) and zf < 3.0 and not in_wn:
            reasons["rejected: only obsolete/archaic senses"] += 1
            continue
        keep = False
        if kind in ("idiom", "phrasal_verb"):
            keep, why = True, f"kind:{kind}"
        elif kind == "affix":
            keep, why = (len(word.strip("-")) >= 2), "kind:affix"
        elif multi:
            keep, why = (in_wn or (len(re.split(r"[ -]", word)) <= 3 and zf >= args.min_zipf_phrase)), ("phrase-wordnet" if in_wn else "phrase-frequency")
        elif cap:
            keep, why = (zf >= args.min_zipf_capitalised or (in_wn and zf >= 1.5)), "capitalised"
        else:
            keep, why = (zf >= args.min_zipf or in_wn), ("wordnet" if in_wn else "frequency")
        if not keep and word in args.always:
            keep, why = True, "requested test word"
        if keep:
            selected[word] = (kind, zf)
            reasons["selected " + why] += 1
            samples[why].append(word)
        else:
            reasons["rejected: below frequency threshold"] += 1
    # WordNet-only lemmas (not present in Wiktionary with a real sense)
    if wn is not None:
        for lemma in wn.lemma_senses:
            if lemma in selected or lemma in sv.real_senses or not word_ok(lemma):
                continue
            multi = " " in lemma
            zf = z(lemma)
            cap = lemma[:1].isupper()
            if (not cap and (multi or zf >= args.min_zipf_wn_only)) or (cap and zf >= args.min_zipf_capitalised):
                selected[lemma] = ("phrase" if multi else "word", zf)
                reasons["selected wordnet-only"] += 1
                samples["wordnet-only"].append(lemma)
    import random
    rnd = random.Random(7)
    for why, words in sorted(samples.items()):
        pick = rnd.sample(words, min(25, len(words)))
        print(f"  sample [{why}]: " + " | ".join(pick))
    return selected, reasons


# ---------------------------------------------------------------------------
# Pass 2: build entries
# ---------------------------------------------------------------------------
UK_TAGS = {"Received-Pronunciation", "RP", "UK", "British", "Southern-England", "Standard-Southern-British", "England"}
US_TAGS = {"General-American", "US", "American", "GenAm", "General-American-English"}
OTHER_ACCENT_TAGS = {"Australia", "New-Zealand", "Canada", "Scotland", "Ireland", "India", "South-Africa",
                     "Northern-England", "Wales", "Cockney", "Jamaica", "Singapore", "Philippines", "Nigeria",
                     "dialectal", "obsolete", "archaic", "nonstandard", "Southern-US", "AAVE", "New-York-City"}


def pick_ipa(sounds):
    uk, us, other = [], [], []
    for s in sounds or []:
        ipa = s.get("ipa")
        if not ipa:
            continue
        ipa = clean(ipa)
        tags = set(s.get("tags") or []) | {t.replace(" ", "-") for t in (s.get("raw_tags") or [])}
        targets = []
        if tags & UK_TAGS:
            targets.append(uk)
        if tags & US_TAGS:
            targets.append(us)
        if not targets and not (tags & OTHER_ACCENT_TAGS):
            targets.append(other)
        for target in targets:
            if ipa not in target:
                target.append(ipa)
    def tidy(lst):
        phonemic = [x for x in lst if x.startswith("/")]
        return (phonemic or lst)[:3]
    uk, us, other = tidy(uk), tidy(us), tidy(other)
    # 1.0.2: Wiktionary gives one unlabelled IPA when British and American agree. Show it for both, and drop the
    # unlabelled extras, which are mostly regional forms (make /meɪk/ /mɛk/ /mæk/) that looked as standard as the first.
    if not uk and not us and other:
        uk, us = other[:1], other[:1]
    return uk, us, []


def hyphenation(rec):
    h = rec.get("hyphenations")
    if isinstance(h, list) and h:
        first = h[0]
        if isinstance(first, dict) and first.get("parts"):
            return "·".join(first["parts"])
    h = rec.get("hyphenation")
    if isinstance(h, list) and h and all(isinstance(x, str) for x in h):
        return "·".join(h)
    return None


def take_words(items, limit=40):
    out = []
    seen = set()
    for it in items or []:
        w = it.get("word") if isinstance(it, dict) else it
        if not w:
            continue
        w = clean(w)
        if w.startswith("Thesaurus:"):
            w = w.split(":", 1)[1]
        k = w.lower()
        if k in seen or len(w) > 60:
            continue
        seen.add(k)
        out.append(w)
        if len(out) >= limit:
            break
    return out


def build_sense(s, word):
    gl = [clean(g) for g in s.get("glosses") or [] if g and g.strip()]
    if not gl:
        return None
    sense = {"d": gl[-1]}
    if len(gl) > 1:
        sense["parent"] = gl[0]
    tags = [t for t in (s.get("tags") or []) if t in DISPLAY_TAGS]
    if tags:
        sense["tags"] = sorted(set(tags), key=tags.index)
    topics = s.get("topics") or []
    if topics:
        sense["topics"] = topics[:3]
    exs = []
    quotes = []
    for e in s.get("examples") or []:
        t = clean(e.get("text", ""))
        if not t or len(t) < 3 or CITATION.match(t) or THESAURUS_LINE.match(t):
            continue
        if e.get("type") == "quotation" or e.get("ref"):
            if len(t) <= 220:
                quotes.append({"t": t, "ref": clean(e.get("ref", ""))[:160]})
        elif len(t) <= 300:
            exs.append({"t": t})
    chosen = exs[:4]
    if len(chosen) < 2:
        chosen += quotes[: 2 - len(chosen)]
    if chosen:
        sense["ex"] = chosen
    syn = take_words(s.get("synonyms"), 15)
    if syn:
        sense["syn"] = syn
    ant = take_words(s.get("antonyms"), 10)
    if ant:
        sense["ant"] = ant
    return sense


class EntryBuilder:
    def __init__(self, word, kind, zipf):
        self.word = word
        self.kind = kind
        self.zipf = zipf
        self.blocks = []
        self.ipa_uk, self.ipa_us, self.ipa_other = [], [], []
        self.syl = None
        self.ety = []
        self.syn, self.ant, self.der, self.rel, self.alt = [], [], [], [], []
        self.forms = []          # (form, label)
        self.src = set()
        self.irregular = False

    def add_record(self, rec):
        pos = rec.get("pos", "")
        if pos in EXCLUDED_POS:
            return
        senses = []
        for s in rec.get("senses") or []:
            if not sense_is_real(s):
                continue
            b = build_sense(s, self.word)
            if b:
                senses.append(b)
        if not senses:
            return
        self.src.add("W")
        block = {"p": POS_NAMES.get(pos, pos), "senses": senses}
        gram = []
        for s in rec.get("senses") or []:
            for t in s.get("tags") or []:
                if t in GRAMMAR_TAGS and t not in gram:
                    gram.append(t)
        if gram:
            block["gram"] = gram
        cats = " ".join(cat_names(rec)).lower()
        if pos == "verb" and "irregular verbs" in cats:
            block["irregular"] = True
            self.irregular = True
        flist = []
        seen = set()
        for f in rec.get("forms") or []:
            form = clean(f.get("form", ""))
            tags = set(f.get("tags") or [])
            if not form or form == self.word or tags & SKIP_FORM_TAGS:
                continue
            if "alternative" in tags:
                if form not in self.alt and word_ok(form) and (" " in form) == (" " in self.word) and "notes" not in form.lower():
                    self.alt.append(form)
                continue
            lab = form_label(tags)
            if not lab or (lab, form) in seen or not word_ok(form):
                continue
            seen.add((lab, form))
            flist.append([lab, form])
            self.forms.append((form, lab))
        if flist:
            block["forms"] = flist
        ety = clean(rec.get("etymology_text", ""))
        if ety:
            if ety not in self.ety:
                self.ety.append(ety)
            block["ety"] = self.ety.index(ety) + 1
        uk, us, other = pick_ipa(rec.get("sounds"))
        for src, dst in ((uk, self.ipa_uk), (us, self.ipa_us), (other, self.ipa_other)):
            for i in src:
                if i not in dst and len(dst) < 3:
                    dst.append(i)
        if not self.syl:
            self.syl = hyphenation(rec)
        self.syn += take_words(rec.get("synonyms"), 30)
        self.ant += take_words(rec.get("antonyms"), 20)
        self.der += take_words(rec.get("derived"), 150)
        self.rel += take_words(rec.get("related"), 60)
        self.blocks.append(block)

    def add_wordnet(self, wn):
        if wn is None or not wn.has(self.word):
            return
        self.src.add("O")
        if not self.blocks:
            self.blocks = wn.pos_blocks(self.word)
        self.syn = wn.synonyms(self.word) + self.syn
        self.ant = wn.antonyms(self.word) + self.ant
        if not self.ipa_uk and not self.ipa_us:
            uk, us = wn.pron(self.word)
            self.ipa_uk += uk[:2]
            self.ipa_us += us[:2]

    def finish(self, headset, kinds):
        def dedupe(xs, exclude=()):
            out, seen = [], {self.word.lower(), *exclude}
            for x in xs:
                k = x.lower()
                if k not in seen:
                    seen.add(k)
                    out.append(x)
            return out

        syn = dedupe(self.syn)[:40]
        ant = dedupe(self.ant)[:20]
        fam, idi, pv, phr = [], [], [], []
        stem = self.word.lower()[: max(3, min(5, len(self.word) - 1))]
        for d in dedupe(self.der):
            k = kinds.get(d)
            if " " in d or "-" in d.strip("-"):
                if k == "phrasal_verb":
                    pv.append(d)
                elif k == "idiom":
                    idi.append(d)
                elif d in headset or len(phr) < 40:
                    phr.append(d)
            elif d.lower().startswith(stem):
                fam.append(d)
            elif d in headset:
                fam.append(d)
        rel = [r for r in dedupe(self.rel) if r not in fam][:40]
        data = {"w": self.word, "k": self.kind}
        if self.ipa_uk or self.ipa_us or self.ipa_other:
            data["pr"] = {k: v for k, v in (("uk", self.ipa_uk), ("us", self.ipa_us), ("x", self.ipa_other)) if v}
        if self.syl:
            data["syl"] = self.syl
        if self.alt:
            data["alt"] = dedupe(self.alt)[:10]
        data["pos"] = self.blocks
        for key, val in (("syn", syn), ("ant", ant), ("fam", fam[:60]), ("idi", idi[:80]),
                         ("pv", pv[:80]), ("phr", phr[:80]), ("rel", rel)):
            if val:
                data[key] = val
        if self.ety:
            data["ety"] = self.ety
        data["src"] = sorted(self.src)
        return data


def compress(obj):
    raw = json.dumps(obj, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    return zlib.compress(raw, 9), len(raw)


def create_schema(con):
    con.executescript(
        """
        PRAGMA journal_mode=OFF;
        PRAGMA synchronous=OFF;
        CREATE TABLE meta(key TEXT PRIMARY KEY, value TEXT NOT NULL);
        CREATE TABLE entries(
            id INTEGER PRIMARY KEY,
            headword TEXT NOT NULL,
            norm TEXT NOT NULL,
            kind TEXT NOT NULL,
            pos TEXT NOT NULL,
            zipf REAL NOT NULL,
            senses INTEGER NOT NULL,
            data BLOB NOT NULL
        );
        CREATE TABLE forms(
            form_norm TEXT NOT NULL,
            form TEXT NOT NULL,
            entry_id INTEGER NOT NULL REFERENCES entries(id),
            label TEXT NOT NULL
        );
        CREATE VIRTUAL TABLE fts USING fts5(defs, examples, content='',
            tokenize='porter unicode61 remove_diacritics 2');
        """
    )


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--wiktionary", required=True, help="Kaikki/Wiktextract English JSONL(.gz)")
    ap.add_argument("--oewn", help="Open English WordNet LMF XML(.gz)")
    ap.add_argument("--out", required=True)
    ap.add_argument("--db-version", default=time.strftime("%Y.%m.%d"))
    ap.add_argument("--source-note", default="", help="free text recorded in meta (dump date, URLs)")
    ap.add_argument("--min-zipf", type=float, default=2.3)
    ap.add_argument("--min-zipf-phrase", type=float, default=4.0)
    ap.add_argument("--always-include", default="antidisestablishmentarianism,serendipity,ubiquitous,accomplish",
                    help="comma-separated words kept regardless of frequency (if Wiktionary has a real sense)")
    ap.add_argument("--min-zipf-capitalised", type=float, default=4.5)
    ap.add_argument("--min-zipf-wn-only", type=float, default=2.0)
    ap.add_argument("--stats-json", help="write build statistics here")
    args = ap.parse_args()
    args.always = {w.strip() for w in args.always_include.split(",") if w.strip()}

    t0 = time.time()
    wn = None
    if args.oewn:
        print("Loading Open English WordNet ...", flush=True)
        wn = OEWN.load(args.oewn)
        print(f"  {len(wn.lemma_senses):,} lemmas, version {wn.version}", flush=True)

    print("Pass 1: surveying Wiktionary ...", flush=True)
    sv = survey(args.wiktionary)
    print(f"  {sv.records:,} English records, {len(sv.real_senses):,} words with real senses", flush=True)

    selected, reasons = select_headwords(sv, wn, args)
    print(f"  selected {len(selected):,} headwords", flush=True)
    for k, v in sorted(reasons.items()):
        print(f"    {k}: {v:,}")
    kinds = {w: k for w, (k, _z) in selected.items()}
    headset = set(selected)

    print("Pass 2: building entries ...", flush=True)
    builders = {}
    for rec in iter_records(args.wiktionary):
        w = clean(rec["word"])
        if w in selected:
            b = builders.get(w)
            if b is None:
                kind, zf = selected[w]
                b = builders[w] = EntryBuilder(w, kind, zf)
            b.add_record(rec)
    for w, (kind, zf) in selected.items():
        if w not in builders:
            builders[w] = EntryBuilder(w, kind, zf)

    if os.path.exists(args.out):
        os.remove(args.out)
    con = sqlite3.connect(args.out)
    create_schema(con)

    ordered = sorted(builders, key=lambda w: (norm_key(w), w))
    stats = Counter()
    pos_counter = Counter()
    raw_bytes = 0
    ids = {}
    rows = []
    fts_rows = []
    for w in ordered:
        b = builders[w]
        b.add_wordnet(wn)
        data = b.finish(headset, kinds)
        if not data["pos"]:
            stats["dropped_empty"] += 1
            continue
        eid = len(rows) + 1
        ids[w] = eid
        senses = sum(len(blk["senses"]) for blk in data["pos"])
        defs = []
        exs = []
        for blk in data["pos"]:
            pos_counter[blk["p"]] += 1
            for s in blk["senses"]:
                defs.append(s["d"])
                stats["synonym_links"] += len(s.get("syn", []))
                stats["antonym_links"] += len(s.get("ant", []))
                for e in s.get("ex", []):
                    exs.append(e["t"])
                    stats["examples"] += 1
                    if e.get("ref"):
                        stats["quotations"] += 1
            if blk.get("forms"):
                stats["entries_with_inflection_table"] += 1
            if blk.get("irregular"):
                stats["irregular_verbs"] += 1
        blob, n = compress(data)
        raw_bytes += n
        stats["senses"] += senses
        stats["kind_" + data["k"]] += 1
        stats["synonym_links"] += len(data.get("syn", []))
        stats["antonym_links"] += len(data.get("ant", []))
        stats["word_family_links"] += len(data.get("fam", []))
        stats["idiom_links"] += len(data.get("idi", []))
        stats["phrasal_verb_links"] += len(data.get("pv", []))
        stats["phrase_links"] += len(data.get("phr", []))
        for key, name in (("syn", "with_synonyms"), ("ant", "with_antonyms"), ("ety", "with_etymology"),
                          ("syl", "with_syllables"), ("fam", "with_word_family"), ("idi", "with_idioms"),
                          ("pv", "with_phrasal_verbs"), ("phr", "with_phrases")):
            if data.get(key):
                stats[name] += 1
        pr = data.get("pr", {})
        if pr.get("uk"):
            stats["with_uk_ipa"] += 1
        if pr.get("us"):
            stats["with_us_ipa"] += 1
        if pr:
            stats["with_any_ipa"] += 1
        if any(s.get("ex") for blk in data["pos"] for s in blk["senses"]):
            stats["with_examples"] += 1
        for src in data["src"]:
            stats["source_" + src] += 1
        rows.append((eid, w, norm_key(w), data["k"], ",".join(dict.fromkeys(b["p"] for b in data["pos"])),
                     round(b.zipf, 2), senses, blob))
        fts_rows.append((eid, " ".join(defs), " ".join(exs)))
    con.executemany("INSERT INTO entries VALUES (?,?,?,?,?,?,?,?)", rows)
    con.executemany("INSERT INTO fts(rowid, defs, examples) VALUES (?,?,?)", fts_rows)

    # Inflections and spelling variants
    form_rows = set()
    for w, b in builders.items():
        if w not in ids:
            continue
        for form, lab in b.forms:
            if form != w:
                form_rows.add((norm_key(form), form, ids[w], f"{lab} of {w}"))
        for a in b.alt:
            form_rows.add((norm_key(a), a, ids[w], f"alternative form of {w}"))
    for form, targets in sv.form_of.items():
        for base, lab in targets:
            if base in ids and form != base:
                form_rows.add((norm_key(form), form, ids[base], f"{lab} of {base}"))
    for form, targets in sv.variant_targets.items():
        if form in ids:
            continue
        for base, lab in targets:
            if base in ids:
                form_rows.add((norm_key(form), form, ids[base], f"{lab} of {base}"))
    for form, targets in sv.alt_of.items():
        for base, lab in targets:
            if base in ids and form != base:
                form_rows.add((norm_key(form), form, ids[base], f"{lab} of {base}"))
    # one row per (form, headword): keep the most informative label, merge past tense + past participle
    priority = ["past tense", "past participle", "present participle", "third-person singular", "plural",
                "comparative", "superlative"]
    best = {}
    for fn, form, eid, label in form_rows:
        if not fn:
            continue
        key = (fn, eid)
        kind = label.rsplit(" of ", 1)[0]
        rank = priority.index(kind) if kind in priority else len(priority) + (0 if "spelling" in kind else 1)
        best.setdefault(key, []).append((rank, form, label, kind))
    form_rows = []
    for (fn, eid), lst in best.items():
        lst.sort()
        rank, form, label, kind = lst[0]
        kinds = {k for _, _, _, k in lst}
        if {"past tense", "past participle"} <= kinds:
            label = "past tense and past participle of " + label.rsplit(" of ", 1)[1]
        elif {"third-person singular", "plural"} <= kinds:
            # dogs, books: both the plural of the noun and a verb form (1.0.2; before, only the verb form was kept)
            label = "plural and third-person singular of " + label.rsplit(" of ", 1)[1]
        form_rows.append((fn, form, eid, label))
    form_rows.sort()
    con.executemany("INSERT INTO forms VALUES (?,?,?,?)", form_rows)
    stats["inflection_mappings"] = sum(1 for r in form_rows if r[3].rsplit(" of ", 1)[0] in priority
                                       or r[3].startswith(("past tense and", "plural and")))
    stats["spelling_variant_mappings"] = len(form_rows) - stats["inflection_mappings"]
    head_norms = {r[2] for r in rows}
    stats["distinct_inflected_forms"] = len({r[0] for r in form_rows if r[0] not in head_norms})

    con.executescript(
        """
        CREATE INDEX ix_entries_norm ON entries(norm);
        CREATE INDEX ix_entries_kind ON entries(kind, zipf);
        CREATE INDEX ix_forms_norm ON forms(form_norm);
        CREATE INDEX ix_forms_entry ON forms(entry_id);
        INSERT INTO fts(fts) VALUES('optimize');
        """
    )
    headwords = len(rows)
    single = sum(1 for r in rows if " " not in r[1])
    meta = {
        "schema_version": str(SCHEMA_VERSION),
        "db_version": args.db_version,
        "built_utc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
        "headwords": str(headwords),
        "single_word_headwords": str(single),
        "multiword_headwords": str(headwords - single),
        "unique_spellings": str(len({r[2] for r in rows})),
        "senses": str(stats["senses"]),
        "examples": str(stats["examples"]),
        "idioms": str(stats["kind_idiom"]),
        "phrasal_verbs": str(stats["kind_phrasal_verb"]),
        "inflection_mappings": str(stats["inflection_mappings"]),
        "oewn_version": wn.version if wn else "",
        "sources": "Wiktionary (via Wiktextract/Kaikki.org) CC BY-SA 4.0 & GFDL; Open English WordNet CC BY 4.0; wordfreq data CC BY-SA 4.0 (ranking only)",
        "license": "CC BY-SA 4.0",
        "source_note": args.source_note,
    }
    con.executemany("INSERT INTO meta VALUES (?,?)", meta.items())
    con.commit()
    con.execute("VACUUM")
    con.close()

    out = {
        "meta": meta,
        "pass1_records": sv.records,
        "pass1_words_with_real_senses": len(sv.real_senses),
        "selection": dict(reasons),
        "stats": dict(stats),
        "pos_blocks": dict(pos_counter),
        "uncompressed_json_bytes": raw_bytes,
        "db_bytes": os.path.getsize(args.out),
        "seconds": round(time.time() - t0, 1),
    }
    print(json.dumps(out, indent=2))
    if args.stats_json:
        with open(args.stats_json, "w", encoding="utf-8") as fh:
            json.dump(out, fh, indent=2)


if __name__ == "__main__":
    main()
