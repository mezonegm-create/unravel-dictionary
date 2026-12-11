# Functional test report

Application 1.0.0 · tested 2026-12-11 10:21:55Z · Microsoft Windows NT 10.0.26100.0 · 4 CPUs (GitHub-hosted Windows runner)

Source run: https://github.com/mezonegm-create/unravel-dictionary/actions/runs/48761965970

The automated self-test (`Unravel.exe --selftest`) drives the real application on Windows. It ran twice: **online**, and **offline** with outbound connections of `Unravel.exe` and the voice engine blocked by Windows Firewall.

- Online run: **PASS 119 · FAIL 0 · NOT TESTED 6**
- Offline run (firewall-blocked): **PASS 119 · FAIL 0 · NOT TESTED 6**
- Unit tests: **41 of 41 passed on Linux; all Windows unit tests and real-database tests passed**

NOT TESTED means the check could not be performed on the test machine; the reason is given.

## Startup

| Online | Check | Offline | Detail |
|---|---|---|---|
| PASS | Dictionary opened | PASS |  |
| PASS | Search index loaded | PASS | 534 ms |

## Window

| Online | Check | Offline | Detail |
|---|---|---|---|
| PASS | Default size follows 1000x900 target within the work area | PASS | window 1000x900, work area 1920x1032 |
| PASS | Window fits inside the work area | PASS |  |
| PASS | Maximize | PASS | 1920x1032 |
| PASS | Restore | PASS |  |
| PASS | Full-screen reading mode | PASS |  |
| PASS | Always on top | PASS |  |

## Search

| Online | Check | Offline | Detail |
|---|---|---|---|
| PASS | Entry 'love' opens and renders | PASS | 24 senses, 3 parts of speech, 861 ms to display |
| PASS | Entry 'run' opens and renders | PASS | 117 senses, 3 parts of speech, 784 ms to display |
| PASS | Entry 'go' opens and renders | PASS | 85 senses, 4 parts of speech, 1575 ms to display |
| PASS | Entry 'set' opens and renders | PASS | 94 senses, 5 parts of speech, 1328 ms to display |
| PASS | Entry 'get' opens and renders | PASS | 40 senses, 4 parts of speech, 885 ms to display |
| PASS | Entry 'take' opens and renders | PASS | 102 senses, 2 parts of speech, 731 ms to display |
| PASS | Entry 'make' opens and renders | PASS | 60 senses, 5 parts of speech, 682 ms to display |
| PASS | Entry 'break' opens and renders | PASS | 103 senses, 4 parts of speech, 633 ms to display |
| PASS | Entry 'beautiful' opens and renders | PASS | 6 senses, 2 parts of speech, 143 ms to display |
| PASS | Entry 'happiness' opens and renders | PASS | 4 senses, 1 parts of speech, 95 ms to display |
| PASS | Entry 'knowledge' opens and renders | PASS | 13 senses, 2 parts of speech, 165 ms to display |
| PASS | Entry 'accomplish' opens and renders | PASS | 6 senses, 1 parts of speech, 67 ms to display |
| PASS | Entry 'ubiquitous' opens and renders | PASS | 3 senses, 1 parts of speech, 45 ms to display |
| PASS | Entry 'serendipity' opens and renders | PASS | 3 senses, 1 parts of speech, 127 ms to display |
| PASS | Entry 'antidisestablishmentarianism' opens and renders | PASS | 1 senses, 1 parts of speech, 59 ms to display |
| PASS | Words with many meanings: 'set' has many senses | PASS | 94 senses |
| PASS | Multiple parts of speech: 'love' has noun and verb | PASS |  |
| PASS | 'love' shows noun and verb blocks | PASS | noun, verb, noun |
| PASS | 'running' shows its own entry and links to 'run' (present participle) | PASS | opened running |
| PASS | 'saw' (tool) also links to 'see' (past tense) | PASS | opened saw |
| PASS | 'went' opens 'go' | PASS | opened go |
| PASS | 'mice' opens 'mouse' | PASS | opened mouse |
| PASS | 'children' opens 'child' | PASS | opened child |
| PASS | 'better' opens 'better' | PASS | opened better |
| PASS | 'colour' opens 'color' | PASS | opened color |
| PASS | 'organisation' opens 'organization' | PASS | opened organization |
| PASS | 'color' opens 'color' | PASS | opened color |
| PASS | 'organization' opens 'organization' | PASS | opened organization |
| PASS | 'better' also offers 'good' (comparative) | PASS | better, good, well, bettor, better for it, better-to-do |
| PASS | British spelling 'organisation' resolves | PASS | organization non-Oxford British English and Australian standard spelling of organization |
| PASS | Misspelling 'serendipty' suggests 'serendipity' | PASS |  |
| PASS | Nonexistent word shows a clear message and no invented entry | PASS | Results for “qwxzzyplort” No … |
| PASS | Phrasal verb 'give up' opens | PASS | phrasal_verb |
| PASS | Idiom 'fall in love' opens | PASS | phrasal_verb |
| PASS | Search within definitions | PASS | brain blast, eureka moment |
| PASS | Search within examples | PASS | someone's cup of tea, gasping, stop in, cup of tea, soothingly |
| PASS | Autocomplete suggestions for 'accom' | PASS | accommodation, accompanied, accomplished, accomplished fact, accomplish |
| PASS | Idiom search 'piece of cake' | PASS | piece of cake, cake and gingerbread, duck soup, have one's cake and eat it too |

## Entry

| Online | Check | Offline | Detail |
|---|---|---|---|
| PASS | Sections shown for 'love' | PASS | Definitions, Synonyms, Antonyms, Idioms, Phrasal verbs, Phrases, Word family, Related, Etymology |
| PASS | Synonyms present for 'love' | PASS |  |
| PASS | Idioms present for 'love' | PASS |  |
| PASS | Collapsible sections | PASS |  |

## Grammar

| Online | Check | Offline | Detail |
|---|---|---|---|
| PASS | Irregular verb 'go' lists 'went' and 'gone' | PASS |  |

## Navigation

| Online | Check | Offline | Detail |
|---|---|---|---|
| PASS | Definitions contain clickable words | PASS | The |
| PASS | Clicking a word opens its entry | PASS | happiness -> the (clicked 'The') |
| PASS | Back returns to the previous entry | PASS | happiness |
| PASS | Forward goes to the next entry again | PASS | the |
| PASS | Next dictionary word | PASS | knowledge base |
| PASS | Previous dictionary word | PASS | knowledge |
| PASS | Recently viewed words recorded | PASS | knowledge, knowledge base, the, happiness, fall in love |

## Personal

| Online | Check | Offline | Detail |
|---|---|---|---|
| PASS | Favorite added | PASS |  |
| PASS | Personal note shown in the entry | PASS |  |
| PASS | Vocabulary list created | PASS |  |
| PASS | Backup and restore | PASS |  |
| PASS | CSV export | PASS |  |

## Audio

| Online | Check | Offline | Detail |
|---|---|---|---|
| PASS | British voice installed | PASS | D:\a\unravel-dictionary\unravel-dictionary\out\Unravel\speech\voices\en_GB-cori-high.onnx |
| PASS | American voice installed | PASS | D:\a\unravel-dictionary\unravel-dictionary\out\Unravel\speech\voices\en_US-ljspeech-high.onnx |
| PASS | UK word synthesized | PASS | 1.06 s, Cori (British English) |
| PASS | US word synthesized | PASS | 1.08 s, LJ (American English) |
| PASS | UK and US use different voices (different audio) | PASS |  |
| PASS | Speed setting changes duration | PASS | 60%: 1.77 s, 140%: 0.89 s |
| PASS | Repeated pronunciation served from cache | PASS | 0 ms |
| PASS | Example sentence playback (US) | PASS | 3.73 s |
| PASS | Idiom / phrase playback (UK) | PASS | 2.67 s |
| PASS | Long phrase playback | PASS | 7.72 s |
| PASS | Playback through the sound device started without error | PASS |  |
| PASS | Repeat button replays the last pronunciation | PASS |  |
| NOT TESTED | Audible quality judged by a human listener | NOT TESTED | CI machines have no speakers; audio files were generated and measured |

## Learning

| Online | Check | Offline | Detail |
|---|---|---|---|
| PASS | Meaning quiz builds questions from real entries | PASS | 10 questions; first: Which word means: “To ship car… |
| PASS | Synonym quiz builds questions from real entries | PASS | 10 questions; first: Choose a synonym of “blue gree… |
| PASS | Antonym quiz builds questions from real entries | PASS | 2 questions; first: Choose an antonym (opposite) o… |
| PASS | FillInBlank quiz builds questions from real entries | PASS | 8 questions; first: Fill in the blank: The most fr… |
| PASS | Listening quiz builds questions from real entries | PASS | 10 questions; first: Listen and choose the word you… |
| PASS | Spelling quiz builds questions from real entries | PASS | 10 questions; first: Listen and type the word. Hint… |
| PASS | Spaced repetition schedules the next review | PASS |  |

## About

| Online | Check | Offline | Detail |
|---|---|---|---|
| PASS | About shows name, creator, copyright and version | PASS |  |

## Lookup

| Online | Check | Offline | Detail |
|---|---|---|---|
| PASS | Global shortcut registered (Ctrl+Alt+D) | PASS |  |
| PASS | Shortcut lookup of selected text in Notepad | PASS | popup word: serendipity; method: UI Automation |
| PASS | Quick definition preview window | PASS |  |
| PASS | Shortcut lookup of selected text in Microsoft Edge | PASS | popup word: ubiquitous; method: UI Automation |
| PASS | Shortcut lookup of selected text in Google Chrome | PASS | popup word: ubiquitous; method: UI Automation |
| PASS | Shortcut lookup of selected text in Firefox | PASS | popup word: ubiquitous; method: Copy (Ctrl+C) |
| NOT TESTED | Lookup in Microsoft Word | NOT TESTED | Not installed on the CI machine; uses the same UI Automation / Ctrl+C method as the tested programs |
| NOT TESTED | Lookup in PDF readers | NOT TESTED | Not installed on the CI machine; uses the same UI Automation / Ctrl+C method as the tested programs |
| NOT TESTED | Hover and double-click lookup in other programs | NOT TESTED | Optional features; require a real mouse |

## Updates

| Online | Check | Offline | Detail |
|---|---|---|---|
| PASS | Update window shows current versions | PASS |  |
| PASS | Update check finishes with a clear message (online or offline) | PASS |  \| Updates are optional. Unra… |

## Performance

| Online | Check | Offline | Detail |
|---|---|---|---|
| PASS | Typing suggestions under 50 ms on average | PASS | 1.06 ms |
| PASS | Long entries ('set', 'go') display in under 1 second | PASS | set 427 ms, go 389 ms |
| PASS | Startup to ready under 5 seconds | PASS | 2060 ms |
| PASS | Fuzzy correction under 400 ms | PASS | 99 ms |
| PASS | Low idle CPU while an entry is open (10 s, after 6 s settling) | PASS | 0.00% of all 4 CPUs |

## Stability

| Online | Check | Offline | Detail |
|---|---|---|---|
| PASS | No unhandled exceptions during the test | PASS |  |

