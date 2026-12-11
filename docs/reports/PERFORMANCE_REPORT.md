# Performance report

Application 1.0.0 · tested 2026-12-11 10:21:55Z · Microsoft Windows NT 10.0.26100.0 · 4 CPUs (GitHub-hosted Windows runner)

Source run: https://github.com/mezonegm-create/unravel-dictionary/actions/runs/48761965970

GitHub's standard Windows runners are modest virtual machines; a typical desktop PC is usually faster.

## Application measurements

| Metric | Value |
|---|---|
| startup_ms_to_index_ready | 2060 |
| index_load_ms | 534 |
| working_set_mb_after_start | 222.6 |
| headwords | 171639 |
| db_version | 2026.12.1 |
| work_area | 1920x1032 |
| dpi_scale | 1 |
| default_window | 1000x900 |
| tts_first_word_ms | 1560 |
| tts_us_word_ms | 1540 |
| update_check_result |  \| Updates are optional. Unra… |
| suggest_avg_ms | 1.06 |
| resolve_avg_ms | 0.34 |
| fuzzy_ms | 99 |
| full_search_ms | 367 |
| render_set_ms | 427 |
| render_go_ms | 389 |
| working_set_mb | 420.7 |
| managed_heap_mb | 60 |
| idle_cpu_percent_reading | 0 |
| idle_cpu_percent_search_box_focused | 2.54 |
| working_set_mb_at_end | 336.3 |
| selftest_seconds | 163.7 |

## Checks

| Result | Check | Detail |
|---|---|---|
| PASS | Dictionary opened |  |
| PASS | Search index loaded | 534 ms |
| PASS | Typing suggestions under 50 ms on average | 1.06 ms |
| PASS | Long entries ('set', 'go') display in under 1 second | set 427 ms, go 389 ms |
| PASS | Startup to ready under 5 seconds | 2060 ms |
| PASS | Fuzzy correction under 400 ms | 99 ms |
| PASS | Low idle CPU while an entry is open (10 s, after 6 s settling) | 0.00% of all 4 CPUs |
| PASS | No unhandled exceptions during the test |  |

## Time to display test words

From pressing Enter until the entry is laid out (includes database read, decompression and rendering).

| Word | Detail |
|---|---|
| love | 24 senses, 3 parts of speech, 861 ms to display |
| run | 117 senses, 3 parts of speech, 784 ms to display |
| go | 85 senses, 4 parts of speech, 1575 ms to display |
| set | 94 senses, 5 parts of speech, 1328 ms to display |
| get | 40 senses, 4 parts of speech, 885 ms to display |
| take | 102 senses, 2 parts of speech, 731 ms to display |
| make | 60 senses, 5 parts of speech, 682 ms to display |
| break | 103 senses, 4 parts of speech, 633 ms to display |
| beautiful | 6 senses, 2 parts of speech, 143 ms to display |
| happiness | 4 senses, 1 parts of speech, 95 ms to display |
| knowledge | 13 senses, 2 parts of speech, 165 ms to display |
| accomplish | 6 senses, 1 parts of speech, 67 ms to display |
| ubiquitous | 3 senses, 1 parts of speech, 45 ms to display |
| serendipity | 3 senses, 1 parts of speech, 127 ms to display |
| antidisestablishmentarianism | 1 senses, 1 parts of speech, 59 ms to display |

## Core library benchmark against the real database

```
index_load_ms=511 headwords=171639
love: lookup+decode_ms=40.6 pos=3 senses=24 uk=/lʌv/ us=/lʌv/
run: lookup+decode_ms=2.9 pos=3 senses=117 uk=/ɹʌn/ us=/ɹʌn/
go: lookup+decode_ms=1.3 pos=4 senses=85 uk=/ɡəʊ/ us=/ɡoʊ/
set: lookup+decode_ms=2.1 pos=5 senses=94 uk=- us=-
get: lookup+decode_ms=1.5 pos=4 senses=40 uk=/ɡɛt/ us=/ɡɛt/
take: lookup+decode_ms=2.5 pos=2 senses=102 uk=- us=-
make: lookup+decode_ms=1.0 pos=5 senses=60 uk=- us=-
break: lookup+decode_ms=2.6 pos=4 senses=103 uk=/bɹeɪk/ us=/bɹeɪk/
beautiful: lookup+decode_ms=0.5 pos=2 senses=6 uk=/ˈbjuːtɪ.fəl/ us=/ˈbju.tɪ.fəl/
happiness: lookup+decode_ms=0.5 pos=1 senses=4 uk=- us=-
knowledge: lookup+decode_ms=0.6 pos=2 senses=13 uk=/ˈnɒl.ɪdʒ/ us=/ˈnɑ.lɪdʒ/
accomplish: lookup+decode_ms=0.5 pos=1 senses=6 uk=/əˈkʌm.plɪʃ/ us=/əˈkɑm.plɪʃ/
ubiquitous: lookup+decode_ms=0.4 pos=1 senses=3 uk=/juːˈbɪkwɪtəs/ us=/juˈbɪkwɪtəs/
serendipity: lookup+decode_ms=0.4 pos=1 senses=3 uk=/ˌsɛɹ.ənˈdɪp.ɪ.ti/ us=/ˌsɛɹ.ənˈdɪp.ɪ.ti/
antidisestablishmentarianism: lookup+decode_ms=0.4 pos=1 senses=1 uk=- us=-
resolve went -> go (Inflection past tense of go)
resolve running -> running (Exact )
resolve children -> child (Inflection plural of child)
resolve better -> better (Exact )
resolve colour -> color (Variant commonwealth and Ireland standard spelling of color)
resolve organisation -> organization (Variant non-Oxford British English and Australian standard spelling of organization)
fuzzy_ms=171 serendipty -> serendipity, serenity, heredity
suggest_avg_ms=0.95
fulltext_ms=8 hits=50
full_search_ms=388 hits=68
```

