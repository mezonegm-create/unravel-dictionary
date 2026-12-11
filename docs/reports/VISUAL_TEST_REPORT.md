# Visual test report

Application 1.0.0 · tested 2026-12-11 10:21:55Z · Microsoft Windows NT 10.0.26100.0 · 4 CPUs (GitHub-hosted Windows runner)

Source run: https://github.com/mezonegm-create/unravel-dictionary/actions/runs/48761965970

Screen 1920x1032 work area, display scale 1, default window 1000x900.

Layout checks walk every visible text element and button and fail when one is clipped by its container, overlaps a sibling or falls outside the window.

| Result | Check | Detail |
|---|---|---|
| PASS | Default size follows 1000x900 target within the work area | window 1000x900, work area 1920x1032 |
| PASS | Window fits inside the work area |  |
| PASS | Layout of 'love' (no overflow, overlap or clipping) | 33 controls checked |
| PASS | Layout of 'set' (no overflow, overlap or clipping) | 33 controls checked |
| PASS | Layout of 'break' (no overflow, overlap or clipping) | 32 controls checked |
| PASS | Layout of 'serendipity' (no overflow, overlap or clipping) | 28 controls checked |
| PASS | Layout of 'antidisestablishmentarianism' (no overflow, overlap or clipping) | 27 controls checked |
| PASS | Theme Classic: layout | 32 controls checked |
| PASS | Theme DarkReading: layout | 32 controls checked |
| PASS | Theme Warm: layout | 32 controls checked |
| PASS | Theme HighContrast: layout | 32 controls checked |
| PASS | Reading text size 14px: layout | 32 controls checked |
| PASS | Reading text size 23px: layout | 32 controls checked |
| PASS | Reading text size 32px: layout | 32 controls checked |
| PASS | Reading text size 40px: layout | 32 controls checked |
| PASS | Interface zoom 75%: layout | 32 controls checked |
| PASS | Interface zoom 125%: layout | 32 controls checked |
| PASS | Interface zoom 150%: layout | 32 controls checked |
| PASS | Interface zoom 200%: layout | 23 controls checked |
| PASS | Window 1000x690 (1366x768): layout | 32 controls checked |
| PASS | Window 600x560 (small-600x560): layout | 23 controls checked |
| PASS | Window 1000x900 (1920x1080): layout | 32 controls checked |
| PASS | Maximize | 1920x1032 |
| PASS | Restore |  |
| PASS | Full-screen reading mode |  |
| PASS | Compact mode layout | 28 controls checked |
| PASS | Always on top |  |
| PASS | Long entry scrolls | offset 3146 of 6292 |
| NOT TESTED | Windows display scaling 125/150/200% (system DPI) | System DPI cannot be changed inside a CI session; interface zoom 75–200% was tested instead and the app declares Per-Monitor-V2 DPI awareness |
| NOT TESTED | Real 2560x1440 and 3840x2160 monitors | Not available on the CI machine |

## Screenshots

Taken by the self-test from the running application (window captures with `RenderTargetBitmap`; desktop captures for the floating lookup). Included in `test-evidence.zip`; a selection is in `docs/screenshots`.

- `01-startup-word-of-the-day.png`
- `10-entry-antidisestablishmentarianism.png`
- `10-entry-break.png`
- `10-entry-love.png`
- `10-entry-serendipity.png`
- `10-entry-set.png`
- `11-inflection-went-to-go.png`
- `12-misspelling-suggestions.png`
- `13-no-result.png`
- `14-phrasal-verb-give-up.png`
- `15-after-clicking-a-word.png`
- `16-recently-viewed.png`
- `17-favorite-and-note.png`
- `18-favorites-page.png`
- `20-flashcards.png`
- `21-quiz-fillinblank.png`
- `21-quiz-meaning.png`
- `22-vocabulary-lists.png`
- `23-progress.png`
- `30-theme-classic.png`
- `30-theme-darkreading.png`
- `30-theme-highcontrast.png`
- `30-theme-warm.png`
- `31-font-14.png`
- `31-font-23.png`
- `31-font-32.png`
- `31-font-40.png`
- `32-zoom-125.png`
- `32-zoom-150.png`
- `32-zoom-200.png`
- `32-zoom-75.png`
- `33-window-1366x768.png`
- `33-window-1920x1080.png`
- `33-window-small-600x560.png`
- `34-maximized-long-entry-set.png`
- `35-fullscreen.png`
- `36-compact-mode.png`
- `37-default-love.png`
- `40-about.png`
- `41-settings-reading.png`
- `42-settings-lookup.png`
- `43-note-editor.png`
- `44-help.png`
- `50-floating-lookup-over-notepad.png`
- `51-quick-preview.png`
- `52-floating-lookup-firefox.png`
- `52-floating-lookup-google-chrome.png`
- `52-floating-lookup-microsoft-edge.png`
- `60-check-for-updates.png`
