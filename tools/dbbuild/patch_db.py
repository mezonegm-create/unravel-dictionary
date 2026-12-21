#!/usr/bin/env python3
"""Patch a built Unravel dictionary database in place of a full rebuild (used for 2026.12.2).

Applies the 1.0.2 data fixes from build_db.py to an existing database, so nothing else changes
(same sources, same entries, same ids):

  H1  "dogs is the third-person singular of dog": a verb-form label on a word whose noun is a main part
      of the word (listed first, or with at least as many senses as the verb), with no other plural
      recorded, becomes "plural and third-person singular of ...".
  M1  only unlabelled IPA (shown as "IPA" with regional forms mixed in): the first one is shown
      as both British and American, the unlabelled extras are dropped. Entries that have British or
      American IPA lose their unlabelled extras too.
  M2  thesaurus lines ("Near-synonyms: timeline, timetable") stored as example sentences are removed;
      their words are added to the sense's synonyms/antonyms when missing.

The full-text index is rebuilt from the patched entries and meta is updated.

Usage: patch_db.py IN.db OUT.db --db-version 2026.12.2 [--report report.txt]
"""
import argparse
import json
import re
import shutil
import sqlite3
import sys
import time
import zlib
from collections import Counter

THESAURUS_LINE = re.compile(r"^(near[- ])?(synonyms?|antonyms?|hypernyms?|hyponyms?|coordinate terms?|meronyms?|holonyms?|"
                            r"troponyms?|see also)\s*:\s*(.*)$", re.IGNORECASE)


def decode(blob):
    return json.loads(zlib.decompress(blob))


def encode(data):
    raw = json.dumps(data, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    return zlib.compress(raw, 9)


def fix_ipa(data, st):
    pr = data.get("pr")
    if not pr or not pr.get("x"):
        return False
    if not pr.get("uk") and not pr.get("us"):
        first = pr["x"][:1]
        pr["uk"], pr["us"] = list(first), list(first)
        st["ipa_unlabelled_to_uk_us"] += 1
    else:
        st["ipa_extras_dropped"] += 1
    del pr["x"]
    return True


def fix_examples(data, st):
    changed = False
    for blk in data.get("pos", []):
        for s in blk.get("senses", []):
            exs = s.get("ex")
            if not exs:
                continue
            keep = []
            for e in exs:
                m = THESAURUS_LINE.match(e.get("t", ""))
                if not m:
                    keep.append(e)
                    continue
                changed = True
                st["thesaurus_lines_removed"] += 1
                kind = m.group(2).lower()
                target = "syn" if kind.startswith("synonym") else "ant" if kind.startswith("antonym") else None
                if target:
                    words = [w.strip() for w in re.split(r"[,;]", m.group(3)) if w.strip()]
                    lst = s.setdefault(target, [])
                    for w in words:
                        if w not in lst and len(w) <= 60:
                            lst.append(w)
                            st["thesaurus_words_moved"] += 1
            if keep:
                s["ex"] = keep
            else:
                del s["ex"]
    return changed


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("src")
    ap.add_argument("dst")
    ap.add_argument("--db-version", required=True)
    ap.add_argument("--report")
    a = ap.parse_args()
    shutil.copyfile(a.src, a.dst)
    con = sqlite3.connect(a.dst)
    st = Counter()
    samples = []

    # ---- entries: IPA and examples
    rows = con.execute("SELECT id, headword, data FROM entries").fetchall()
    updates = []
    fts_rows = []
    examples = 0
    for eid, hw, blob in rows:
        data = decode(blob)
        c1 = fix_ipa(data, st)
        c2 = fix_examples(data, st)
        if c1 or c2:
            updates.append((encode(data), eid))
            st["entries_changed"] += 1
            if len(samples) < 40 and c2:
                samples.append(f"examples: {hw}")
        defs, exs = [], []
        for blk in data.get("pos", []):
            for s in blk.get("senses", []):
                defs.append(s["d"])
                for e in s.get("ex", []):
                    exs.append(e["t"])
                    examples += 1
        fts_rows.append((eid, " ".join(defs), " ".join(exs)))
    con.executemany("UPDATE entries SET data=? WHERE id=?", updates)

    # ---- forms: plural vs third-person singular
    # Only where the noun is a main part of the word: listed first, or with at least as many senses as the verb.
    # (abate, take: the verb is the word; dog, book, eye, hand: the noun is.)
    def noun_is_main(eid):
        row = con.execute("SELECT pos, data FROM entries WHERE id=?", (eid,)).fetchone()
        if not row or "noun" not in (row[0] or "").split(","):
            return False
        if row[0].split(",")[0] == "noun":
            return True
        n = Counter()
        for blk in decode(row[1]).get("pos", []):
            n[blk["p"]] += len(blk.get("senses", []))
        return n["noun"] >= n["verb"]
    has_plural = {eid for (eid,) in con.execute("SELECT DISTINCT entry_id FROM forms WHERE label LIKE 'plural%'")}
    fixes = []
    for rowid, form, eid, label in con.execute(
            "SELECT rowid, form, entry_id, label FROM forms WHERE label LIKE 'third-person singular of %'"):
        if eid not in has_plural and noun_is_main(eid):
            base = label.split(" of ", 1)[1]
            fixes.append(("plural and third-person singular of " + base, rowid))
            if len(samples) < 80:
                samples.append(f"label: {form} -> plural and third-person singular of {base}")
    con.executemany("UPDATE forms SET label=? WHERE rowid=?", fixes)
    st["labels_plural_and_3sg"] = len(fixes)

    # ---- full-text index (contentless, so it is rebuilt from scratch)
    con.executescript("""
        DROP TABLE fts;
        CREATE VIRTUAL TABLE fts USING fts5(defs, examples, content='',
            tokenize='porter unicode61 remove_diacritics 2');
    """)
    con.executemany("INSERT INTO fts(rowid, defs, examples) VALUES (?,?,?)", fts_rows)
    con.execute("INSERT INTO fts(fts) VALUES('optimize')")

    # ---- meta
    meta = {
        "db_version": a.db_version,
        "built_utc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
        "examples": str(examples),
        "patched_from": con.execute("SELECT value FROM meta WHERE key='db_version'").fetchone()[0],
        "patch_note": "1.0.2 data fixes: plural labels, British/American IPA for unlabelled pronunciations, thesaurus lines removed from examples",
    }
    for k, v in meta.items():
        con.execute("INSERT OR REPLACE INTO meta(key, value) VALUES (?,?)", (k, v))
    con.commit()
    con.execute("VACUUM")
    ok = con.execute("PRAGMA integrity_check").fetchone()[0]
    con.close()
    out = [f"{k}: {v}" for k, v in sorted(st.items())] + [f"examples: {examples}", f"integrity: {ok}", ""] + samples
    print("\n".join(out))
    if a.report:
        with open(a.report, "w", encoding="utf-8") as f:
            f.write("\n".join(out) + "\n")
    if ok != "ok":
        sys.exit(1)


if __name__ == "__main__":
    main()
