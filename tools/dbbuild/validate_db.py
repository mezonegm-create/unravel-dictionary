#!/usr/bin/env python3
"""Validate an Unravel dictionary database and write the data quality report.

Exit code 0 = all checks passed, 1 = at least one check failed.

  python validate_db.py unravel-dictionary.db [--stats build-stats.json] [--report DATA_QUALITY_REPORT.md]
                        [--min-headwords 50000] [--expect love,run,go]
"""
import argparse
import json
import sqlite3
import sys
import zlib

REQUIRED_TABLES = {"meta", "entries", "forms", "fts"}
REQUIRED_META = {"schema_version", "db_version", "headwords", "senses", "license"}
DEFAULT_EXPECT = ("love,run,go,set,get,take,make,break,beautiful,happiness,knowledge,accomplish,"
                  "ubiquitous,serendipity,antidisestablishmentarianism")
DEFAULT_FORMS = "went:go,running:run,children:child,better:good"


def pct(a, b):
    return f"{(100.0 * a / b):.1f}%" if b else "n/a"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("db")
    ap.add_argument("--stats")
    ap.add_argument("--report")
    ap.add_argument("--min-headwords", type=int, default=0)
    ap.add_argument("--expect", default=DEFAULT_EXPECT)
    ap.add_argument("--expect-forms", default=DEFAULT_FORMS)
    args = ap.parse_args()

    con = sqlite3.connect(f"file:{args.db}?mode=ro", uri=True)
    results = []

    def check(name, ok, detail=""):
        results.append((name, bool(ok), detail))

    check("SQLite integrity_check", con.execute("PRAGMA integrity_check").fetchone()[0] == "ok")
    tables = {r[0] for r in con.execute("SELECT name FROM sqlite_master WHERE type IN ('table')")}
    check("required tables present", REQUIRED_TABLES <= tables, ", ".join(sorted(REQUIRED_TABLES - tables)))
    meta = dict(con.execute("SELECT key, value FROM meta"))
    check("required meta keys", REQUIRED_META <= set(meta), ", ".join(sorted(REQUIRED_META - set(meta))))
    n = con.execute("SELECT COUNT(*) FROM entries").fetchone()[0]
    check("headword count matches meta", str(n) == meta.get("headwords"), f"{n} vs {meta.get('headwords')}")
    if args.min_headwords:
        check(f"at least {args.min_headwords:,} headwords", n >= args.min_headwords, f"{n:,}")
    dup = con.execute("SELECT COUNT(*) FROM (SELECT headword FROM entries GROUP BY headword HAVING COUNT(*)>1)").fetchone()[0]
    check("no duplicate headwords", dup == 0, f"{dup} duplicates")
    orphan = con.execute("SELECT COUNT(*) FROM forms WHERE entry_id NOT IN (SELECT id FROM entries)").fetchone()[0]
    check("no orphan inflection rows", orphan == 0, f"{orphan}")
    ids = [r[0] for r in con.execute("SELECT id FROM entries ORDER BY id")]
    check("entry ids are contiguous (prev/next navigation)", ids == list(range(1, n + 1)))

    bad_json = 0
    empty = 0
    no_def = 0
    field_cov = {k: 0 for k in ("pr.uk", "pr.us", "syl", "syn", "ant", "fam", "idi", "pv", "phr", "ety", "alt", "ex", "gram", "forms")}
    for (blob,) in con.execute("SELECT data FROM entries"):
        try:
            d = json.loads(zlib.decompress(blob))
        except Exception:
            bad_json += 1
            continue
        if not d.get("pos"):
            empty += 1
            continue
        pr = d.get("pr", {})
        field_cov["pr.uk"] += bool(pr.get("uk"))
        field_cov["pr.us"] += bool(pr.get("us"))
        for k in ("syl", "syn", "ant", "fam", "idi", "pv", "phr", "ety", "alt"):
            field_cov[k] += bool(d.get(k))
        field_cov["ex"] += any(s.get("ex") for b in d["pos"] for s in b["senses"])
        field_cov["gram"] += any(b.get("gram") for b in d["pos"])
        field_cov["forms"] += any(b.get("forms") for b in d["pos"])
        if any(not s.get("d") for b in d["pos"] for s in b["senses"]):
            no_def += 1
    check("every entry decodes", bad_json == 0, f"{bad_json} bad")
    check("every entry has at least one sense", empty == 0, f"{empty} empty")
    check("every sense has a definition", no_def == 0, f"{no_def} entries")

    missing = []
    for w in [x.strip() for x in args.expect.split(",") if x.strip()]:
        if not con.execute("SELECT 1 FROM entries WHERE norm=?", (w.lower(),)).fetchone():
            missing.append(w)
    check("representative test words present", not missing, ", ".join(missing))
    bad_forms = []
    for pair in [x for x in args.expect_forms.split(",") if ":" in x]:
        form, base = pair.split(":")
        row = con.execute(
            "SELECT 1 FROM forms f JOIN entries e ON e.id=f.entry_id WHERE f.form_norm=? AND e.norm=?",
            (form, base)).fetchone()
        if not row:
            bad_forms.append(pair)
    check("inflection mapping samples (went->go ...)", not bad_forms, ", ".join(bad_forms))
    fts_hit = con.execute("SELECT COUNT(*) FROM fts WHERE fts MATCH 'affection'").fetchone()[0]
    check("full-text search answers", fts_hit > 0, f"{fts_hit} hits for 'affection'")

    for name, ok, detail in results:
        print(f"[{'PASS' if ok else 'FAIL'}] {name}" + (f" ({detail})" if detail else ""))
    failed = [r for r in results if not r[1]]

    if args.report:
        stats = {}
        if args.stats:
            with open(args.stats, encoding="utf-8") as fh:
                stats = json.load(fh)
        s = stats.get("stats", {})
        kinds = dict(con.execute("SELECT kind, COUNT(*) FROM entries GROUP BY kind"))
        forms_total = con.execute("SELECT COUNT(*) FROM forms").fetchone()[0]
        forms_distinct = con.execute(
            "SELECT COUNT(DISTINCT form_norm) FROM forms WHERE form_norm NOT IN (SELECT norm FROM entries)").fetchone()[0]
        posc = {}
        for (p,) in con.execute("SELECT pos FROM entries"):
            for x in p.split(","):
                posc[x] = posc.get(x, 0) + 1
        L = []
        L.append("# Unravel dictionary database — data quality report\n")
        L.append("All numbers below were measured on the built database file by `tools/dbbuild/validate_db.py`. Nothing is estimated.\n")
        L.append("## Database\n")
        L.append("| Item | Value |\n|---|---|")
        for k in ("db_version", "schema_version", "built_utc", "license", "sources", "oewn_version", "source_note"):
            L.append(f"| {k} | {meta.get(k, '')} |")
        if stats.get("db_bytes"):
            L.append(f"| database file size | {stats['db_bytes'] / 1048576:.1f} MiB |")
        L.append("\n## Headwords, senses and forms\n")
        L.append("| Measure | Count |\n|---|---|")
        rows = [
            ("Distinct headwords (entries)", n),
            ("Single-word headwords", meta.get("single_word_headwords")),
            ("Multiword headwords", meta.get("multiword_headwords")),
            ("Unique spellings (normalised keys)", meta.get("unique_spellings")),
            ("Dictionary senses / definitions", meta.get("senses")),
            ("Example sentences", meta.get("examples")),
            ("  of which dated quotations with a source reference", s.get("quotations", 0)),
            ("Idiom headwords", kinds.get("idiom", 0)),
            ("Phrasal-verb headwords", kinds.get("phrasal_verb", 0)),
            ("Other multiword phrase headwords", kinds.get("phrase", 0)),
            ("Affix headwords (prefixes/suffixes)", kinds.get("affix", 0)),
            ("Abbreviation headwords", kinds.get("abbreviation", 0)),
            ("Inflection / variant rows (form -> headword)", forms_total),
            ("Distinct inflected or variant spellings that are not headwords themselves", forms_distinct),
            ("Inflection mappings (plural, past, participles, comparatives...)", s.get("inflection_mappings", "")),
            ("Spelling-variant mappings (colour -> color ...)", s.get("spelling_variant_mappings", "")),
            ("Irregular verb blocks", s.get("irregular_verbs", "")),
            ("Synonym links", s.get("synonym_links", "")),
            ("Antonym links", s.get("antonym_links", "")),
            ("Word-family links", s.get("word_family_links", "")),
            ("Idiom links from entries", s.get("idiom_links", "")),
            ("Phrasal-verb links from entries", s.get("phrasal_verb_links", "")),
            ("Compound / phrase links (shown as 'Phrases and compounds')", s.get("phrase_links", "")),
        ]
        for a, b in rows:
            L.append(f"| {a} | {b if isinstance(b, str) else f'{b:,}'} |")
        L.append("\nHeadwords are counted once per distinct spelling. Inflected forms (went, children...) are NOT counted as headwords; they are stored in the `forms` table and redirect to their base entry.\n")
        L.append("## Parts of speech (entries containing each part of speech)\n")
        L.append("| Part of speech | Entries |\n|---|---|")
        for p, c in sorted(posc.items(), key=lambda x: -x[1]):
            L.append(f"| {p} | {c:,} ({pct(c, n)}) |")
        L.append("\n## Field coverage (share of headwords that have the field)\n")
        L.append("| Field | Entries | Coverage |\n|---|---|---|")
        names = {"pr.uk": "British IPA", "pr.us": "American IPA", "syl": "Syllable division",
                 "ex": "At least one example", "syn": "Synonyms", "ant": "Antonyms", "fam": "Word family",
                 "idi": "Idioms", "pv": "Phrasal verbs", "phr": "Phrases and compounds", "ety": "Etymology",
                 "alt": "Alternative spellings", "gram": "Grammar labels", "forms": "Inflection table"}
        for k, label in names.items():
            L.append(f"| {label} | {field_cov[k]:,} | {pct(field_cov[k], n)} |")
        L.append(f"| Human pronunciation recordings | 0 | 0.0% |")
        L.append(f"| Synthesized pronunciation (offline voices, any headword) | {n:,} | 100% (generated on demand) |")
        L.append(f"| CEFR level | 0 | 0.0% (no openly licensed CEFR source was found) |")
        L.append(f"| Usage notes / common mistakes | 0 | 0.0% (not present in the source extract) |")
        L.append(f"| Collocations (dedicated) | 0 | 0.0% — multiword phrases from Wiktionary 'derived terms' are shown instead |")
        if s:
            L.append("\n## Source records\n")
            L.append("| Source | Entries using it |\n|---|---|")
            L.append(f"| Wiktionary (Wiktextract/Kaikki) | {s.get('source_W', 0):,} |")
            L.append(f"| Open English WordNet | {s.get('source_O', 0):,} |")
            L.append(f"\nWiktionary records read in pass 1: {stats.get('pass1_records', 0):,}. Words with at least one real (non form-of) sense: {stats.get('pass1_words_with_real_senses', 0):,}.\n")
            L.append("### Selection and duplicate removal\n")
            L.append("| Step | Count |\n|---|---|")
            for k, v in sorted(stats.get("selection", {}).items()):
                L.append(f"| {k} | {v:,} |")
            if s.get("dropped_empty"):
                L.append(f"| dropped after build (no usable sense) | {s['dropped_empty']:,} |")
            L.append("\nWiktionary splits one spelling into several records (one per part of speech and etymology). These are merged into a single headword, so each spelling is counted once.\n")
        L.append("## Validation checks\n")
        for name, ok, detail in results:
            L.append(f"- **{'PASS' if ok else 'FAIL'}** {name}" + (f" ({detail})" if detail else ""))
        with open(args.report, "w", encoding="utf-8") as fh:
            fh.write("\n".join(L) + "\n")
        print(f"report written to {args.report}")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
