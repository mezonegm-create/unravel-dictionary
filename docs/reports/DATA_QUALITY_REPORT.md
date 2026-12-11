# Unravel dictionary database — data quality report

All numbers below were measured on the built database file by `tools/dbbuild/validate_db.py`. Nothing is estimated.

## Database

| Item | Value |
|---|---|
| db_version | 2026.12.1 |
| schema_version | 1 |
| built_utc | 2026-12-11T09:43:19Z |
| license | CC BY-SA 4.0 |
| sources | Wiktionary (via Wiktextract/Kaikki.org) CC BY-SA 4.0 & GFDL; Open English WordNet CC BY 4.0; wordfreq data CC BY-SA 4.0 (ranking only) |
| oewn_version | 2025 |
| source_note | Wiktionary: https://kaikki.org/dictionary/raw-wiktextract-data.jsonl.gz (Content-Length: 3082476978  Last-Modified: Fri, 30 Oct 2026 20:48:24 GMT  ); OEWN: https://github.com/globalwordnet/english-wordnet/releases/download/2025-edition/english-wordnet-2025.xml.gz |
| database file size | 150.2 MiB |

## Headwords, senses and forms

| Measure | Count |
|---|---|
| Distinct headwords (entries) | 171,639 |
| Single-word headwords | 83498 |
| Multiword headwords | 88141 |
| Unique spellings (normalised keys) | 170602 |
| Dictionary senses / definitions | 350743 |
| Example sentences | 225859 |
|   of which dated quotations with a source reference | 135,607 |
| Idiom headwords | 13,539 |
| Phrasal-verb headwords | 5,306 |
| Other multiword phrase headwords | 69,291 |
| Affix headwords (prefixes/suffixes) | 2,854 |
| Abbreviation headwords | 39 |
| Inflection / variant rows (form -> headword) | 264,115 |
| Distinct inflected or variant spellings that are not headwords themselves | 238,945 |
| Inflection mappings (plural, past, participles, comparatives...) | 191,447 |
| Spelling-variant mappings (colour -> color ...) | 72,668 |
| Irregular verb blocks | 349 |
| Synonym links | 518,302 |
| Antonym links | 35,112 |
| Word-family links | 125,763 |
| Idiom links from entries | 20,387 |
| Phrasal-verb links from entries | 5,895 |
| Compound / phrase links (shown as 'Phrases and compounds') | 217,781 |

Headwords are counted once per distinct spelling. Inflected forms (went, children...) are NOT counted as headwords; they are stored in the `forms` table and redirect to their base entry.

## Parts of speech (entries containing each part of speech)

| Part of speech | Entries |
|---|---|
| noun | 122,330 (71.3%) |
| adjective | 25,840 (15.1%) |
| verb | 25,345 (14.8%) |
| adverb | 5,451 (3.2%) |
| phrase | 2,876 (1.7%) |
| prepositional phrase | 2,562 (1.5%) |
| adj | 2,443 (1.4%) |
| prefix | 1,672 (1.0%) |
| interjection | 1,473 (0.9%) |
| suffix | 1,125 (0.7%) |
| proverb | 820 (0.5%) |
| preposition | 364 (0.2%) |
| adv | 276 (0.2%) |
| pronoun | 253 (0.1%) |
| conjunction | 158 (0.1%) |
| determiner | 143 (0.1%) |
| particle | 51 (0.0%) |
| contraction | 44 (0.0%) |
| infix | 42 (0.0%) |
| interfix | 23 (0.0%) |
| article | 7 (0.0%) |
| postposition | 4 (0.0%) |
| circumfix | 2 (0.0%) |

## Field coverage (share of headwords that have the field)

| Field | Entries | Coverage |
|---|---|---|
| British IPA | 22,868 | 13.3% |
| American IPA | 23,210 | 13.5% |
| Syllable division | 9,637 | 5.6% |
| At least one example | 76,181 | 44.4% |
| Synonyms | 83,616 | 48.7% |
| Antonyms | 10,360 | 6.0% |
| Word family | 30,930 | 18.0% |
| Idioms | 5,285 | 3.1% |
| Phrasal verbs | 1,934 | 1.1% |
| Phrases and compounds | 26,915 | 15.7% |
| Etymology | 76,259 | 44.4% |
| Alternative spellings | 15,737 | 9.2% |
| Grammar labels | 55,084 | 32.1% |
| Inflection table | 110,765 | 64.5% |
| Human pronunciation recordings | 0 | 0.0% |
| Synthesized pronunciation (offline voices, any headword) | 171,639 | 100% (generated on demand) |
| CEFR level | 0 | 0.0% (no openly licensed CEFR source was found) |
| Usage notes / common mistakes | 0 | 0.0% (not present in the source extract) |
| Collocations (dedicated) | 0 | 0.0% — multiword phrases from Wiktionary 'derived terms' are shown instead |

## Source records

| Source | Entries using it |
|---|---|
| Wiktionary (Wiktextract/Kaikki) | 144,482 |
| Open English WordNet | 109,411 |

Wiktionary records read in pass 1: 1,499,161. Words with at least one real (non form-of) sense: 616,227.

### Selection and duplicate removal

| Step | Count |
|---|---|
| merged into another headword: spelling/form variant (kept as a redirect) | 1,772 |
| rejected: below frequency threshold | 448,856 |
| rejected: characters | 2,703 |
| rejected: only obsolete/archaic senses | 18,414 |
| selected capitalised | 1,517 |
| selected frequency | 7,624 |
| selected kind:affix | 2,854 |
| selected kind:idiom | 13,539 |
| selected kind:phrasal_verb | 5,306 |
| selected phrase-frequency | 35,640 |
| selected phrase-wordnet | 19,234 |
| selected requested test word | 1 |
| selected wordnet | 58,767 |
| selected wordnet-only | 27,157 |

Wiktionary splits one spelling into several records (one per part of speech and etymology). These are merged into a single headword, so each spelling is counted once.

## Validation checks

- **PASS** SQLite integrity_check
- **PASS** required tables present
- **PASS** required meta keys
- **PASS** headword count matches meta (171639 vs 171639)
- **PASS** at least 50,000 headwords (171,639)
- **PASS** no duplicate headwords (0 duplicates)
- **PASS** no orphan inflection rows (0)
- **PASS** entry ids are contiguous (prev/next navigation)
- **PASS** every entry decodes (0 bad)
- **PASS** every entry has at least one sense (0 empty)
- **PASS** every sense has a definition (0 entries)
- **PASS** representative test words present
- **PASS** inflection mapping samples (went->go ...)
- **PASS** full-text search answers (1291 hits for 'affection')
