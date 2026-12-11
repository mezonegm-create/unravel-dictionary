"""Reader for Open English WordNet (GWA LMF XML, e.g. english-wordnet-2025.xml.gz).

Open English WordNet is licensed under CC BY 4.0 (with parts derived from
Princeton WordNet 3.0 under the WordNet licence). See DATA_LICENSES.md.
"""
import gzip
import xml.etree.ElementTree as ET
from collections import defaultdict

from textnorm import clean

POS_MAP = {"n": "noun", "v": "verb", "a": "adjective", "s": "adjective", "r": "adverb"}


class OEWN:
    def __init__(self):
        # lemma -> list of (pos, sense_id, synset_id) in file order
        self.lemma_senses = defaultdict(list)
        self.sense_lemma = {}            # sense id -> lemma
        self.sense_antonyms = defaultdict(list)  # sense id -> [sense id]
        self.synset_def = {}             # synset -> definition
        self.synset_examples = defaultdict(list)
        self.synset_members = defaultdict(list)  # synset -> [lemma]
        self.lemma_pron = defaultdict(list)       # lemma -> [(variety, ipa)]
        self.version = ""

    @classmethod
    def load(cls, path):
        self = cls()
        opener = gzip.open if str(path).endswith(".gz") else open
        with opener(path, "rb") as fh:
            current_lemma = None
            current_pos = None
            for event, el in ET.iterparse(fh, events=("start", "end")):
                tag = el.tag
                if event == "start":
                    if tag == "Lexicon":
                        self.version = el.get("version", "")
                    continue
                if tag == "Lemma":
                    current_lemma = clean(el.get("writtenForm", ""))
                    current_pos = POS_MAP.get(el.get("partOfSpeech", ""), "")
                    for p in el.findall("Pronunciation"):
                        var = (p.get("variety") or "").upper()
                        if p.text:
                            self.lemma_pron[current_lemma].append((var, p.text.strip()))
                elif tag == "Sense":
                    sid = el.get("id")
                    syn = el.get("synset")
                    if current_lemma and sid:
                        self.lemma_senses[current_lemma].append((current_pos, sid, syn))
                        self.sense_lemma[sid] = current_lemma
                        self.synset_members[syn].append(current_lemma)
                        for rel in el.findall("SenseRelation"):
                            if rel.get("relType") == "antonym":
                                self.sense_antonyms[sid].append(rel.get("target"))
                elif tag == "LexicalEntry":
                    current_lemma = None
                    el.clear()
                elif tag == "Synset":
                    sid = el.get("id")
                    d = el.find("Definition")
                    if d is not None and d.text:
                        self.synset_def[sid] = clean(d.text)
                    for ex in el.findall("Example"):
                        if ex.text:
                            t = clean(ex.text).strip('"').strip()
                            if t:
                                self.synset_examples[sid].append(t)
                    el.clear()
        return self

    def has(self, lemma):
        return lemma in self.lemma_senses

    def synonyms(self, lemma, limit=30):
        out = []
        seen = {lemma.lower()}
        for _pos, _sid, syn in self.lemma_senses.get(lemma, []):
            for m in self.synset_members.get(syn, []):
                if m.lower() not in seen:
                    seen.add(m.lower())
                    out.append(m)
        return out[:limit]

    def antonyms(self, lemma, limit=20):
        out = []
        seen = set()
        for _pos, sid, _syn in self.lemma_senses.get(lemma, []):
            for tgt in self.sense_antonyms.get(sid, []):
                w = self.sense_lemma.get(tgt)
                if w and w.lower() not in seen:
                    seen.add(w.lower())
                    out.append(w)
        return out[:limit]

    def pos_blocks(self, lemma):
        """Build entry POS blocks purely from WordNet (used when Wiktionary lacks the word)."""
        blocks = {}
        order = []
        for pos, sid, syn in self.lemma_senses.get(lemma, []):
            if pos not in blocks:
                blocks[pos] = {"p": pos, "src": "O", "senses": []}
                order.append(pos)
            d = self.synset_def.get(syn)
            if not d:
                continue
            sense = {"d": d}
            ex = self.synset_examples.get(syn, [])[:2]
            if ex:
                sense["ex"] = [{"t": e} for e in ex]
            members = [m for m in self.synset_members.get(syn, []) if m.lower() != lemma.lower()][:8]
            if members:
                sense["syn"] = members
            ants = []
            for tgt in self.sense_antonyms.get(sid, []):
                w = self.sense_lemma.get(tgt)
                if w:
                    ants.append(w)
            if ants:
                sense["ant"] = ants
            blocks[pos]["senses"].append(sense)
        return [blocks[p] for p in order if blocks[p]["senses"]]

    def pron(self, lemma):
        uk, us = [], []
        for var, ipa in self.lemma_pron.get(lemma, []):
            ipa = ipa if ipa.startswith("/") else f"/{ipa}/"
            if var in ("GB", "UK", "RP"):
                uk.append(ipa)
            elif var in ("US", "GA"):
                us.append(ipa)
        return uk, us
