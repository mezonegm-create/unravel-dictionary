# Unravel user manual

Unravel — Advanced English Dictionary · *Every Word Made Clear.* · Version 1.0.0

## 1. The window

![Main window](screenshots/entry-love.png)

From top to bottom:

1. **Toolbar** (glossy blue): Back, Forward, Previous word, Next word, Favourite, Note, Add to list, smaller and larger text, Always on top, Full-screen reading, and the window buttons (minimise, maximise, close).
2. **Search box.** Type a word or phrase; suggestions appear as you type.
3. **Entry header** (pale yellow band): the word and part of speech, the **UK** and **US** speaker buttons and the repeat button. "Synthesized voices · offline" reminds you that the voices are computer-generated.
4. **Reading area** (white): the entry. Every word is clickable.
5. **Bottom bar**: status text, the yellow **menu** button, and the floating-lookup shortcut.

Drag the window by its blue frame. Resize it from any edge. Double-click the frame to maximise. Unravel remembers the size and position; if a monitor is disconnected, the window comes back onto a visible screen.

## 2. Looking up words

- Type and press **Enter**, or press **↓** and choose a suggestion.
- **Inflected forms** open their base word: *went* → *go*, *children* → *child*, *mice* → *mouse*. When a form is also a word of its own (*running*, *saw*), Unravel shows that entry with a link such as "Also: present participle of run".
- **British and American spellings** both work: *colour* opens *color*.
- **Phrases, idioms and phrasal verbs**: type them in full (*give up*, *fall in love*). An entry lists its idioms and phrasal verbs.
- **Misspellings**: if nothing matches, Unravel lists the closest words ("Did you mean…").
- **Search in definitions**: when a word is not a headword, Unravel also searches the text of definitions and examples.
- **Browse A–Z** (menu) lists headwords alphabetically. **Ctrl+↑ / Ctrl+↓** move to the previous and next headword.

### Reading an entry

- Senses are numbered; sub-senses are lettered. Labels such as *informal*, *British*, *[C]* (countable), *[U]* (uncountable), *[T]* (transitive), *[I]* (intransitive) come before the definition.
- Long entries show the first 12 meanings of each part of speech; click **Show more meanings** for the rest.
- Section headers (Synonyms, Idioms, Etymology...) can be clicked to fold and unfold them. Sections with no data are not shown.
- Click any word to look it up. Rest the mouse on a word for a short definition.
- Click the small speaker next to an example to hear it.

## 3. Pronunciation

- **UK** and **US** buttons (or **Ctrl+1**, **Ctrl+2**) speak the headword; **Ctrl+R** repeats the last one.
- *Settings → Pronunciation*: speed (slow to fast), which accent reads examples, automatic pronunciation when a word opens, test buttons, and clearing the audio cache.
- The British voice (Cori) and the American voice (LJ Speech) are neural text-to-speech voices that run on your computer. They are not recordings of people. IPA is shown for each accent where the dictionary source has it.

## 4. Floating lookup

1. Select a word in any program (a browser, Word, Notepad, a PDF reader...).
2. Press **Ctrl+Alt+D**.
3. A small window shows the definition next to the mouse. Click **Open full entry** for the whole entry, or **Close**.

*Settings → Floating lookup* lets you change the shortcut, choose popup or full window, and switch on the optional methods: clipboard lookup, Ctrl+hover and double-click. Keep Unravel in the notification area (tray) so the shortcut works when the window is closed. See the README for which programs were tested.

## 5. Learning

- **Favourites** (**Ctrl+D**) and **notes** (**Ctrl+N**). A note appears at the end of the entry.
- **Vocabulary lists**: the "+" button adds the current word to a list or a new list. *Menu → Vocabulary lists and learning* manages them; export or import a list as CSV (columns: word, note).
- **Flashcards** use spaced repetition (SM-2): rate each card Again, Hard, Good or Easy; cards come back when they are due.
- **Quizzes**: meaning, synonym, antonym, fill in the blank, listening and spelling. Practice uses your favourites and lists, plus common words when you have fewer than eight.
- **Progress** shows words studied, due cards and quiz scores.
- **Word of the Day** and **Random word** are in the menu.

## 6. Appearance

*Settings → Reading*: theme (Classic, Dark reading, Warm, High contrast), reading text size 14–40, line spacing, reading width, interface zoom 75–200 %, compact window, always on top. **Ctrl++ / Ctrl+− / Ctrl+0** change the text size quickly. **F11** is full-screen reading.

## 7. Your data

Everything is stored in `%LOCALAPPDATA%\Unravel` (portable version: the `UserData` folder beside `Unravel.exe`):

| File | Contents |
|---|---|
| `userdata.db` | favourites, notes, lists, history, flashcard and quiz progress |
| `settings.json` | settings and window position |
| `audio-cache\` | generated pronunciation audio (safe to delete) |
| `dictionary\` | dictionary updates you installed |

*Settings → My data*: back up and restore (`.unravel-backup`), export favourites and lists to CSV. A restore keeps a safety copy of your current data first. *Settings → Privacy & updates*: turn search history off, clear history.

## 8. Updates

*Menu → Check for updates…* See [UPDATES.md](UPDATES.md).

## 9. Keyboard shortcuts

| Keys | Action |
|---|---|
| Ctrl+F or F3 | Go to the search box |
| Enter | Look up |
| ↓ / ↑ | Move through suggestions |
| Alt+← / Alt+→ | Back / Forward |
| Ctrl+↑ / Ctrl+↓ | Previous / next headword |
| Ctrl+1 / Ctrl+2 | Speak UK / US |
| Ctrl+R | Repeat pronunciation |
| Ctrl+D | Add or remove favourite |
| Ctrl+N | Note |
| Ctrl++ / Ctrl+− / Ctrl+0 | Larger / smaller / default text |
| F11, Esc | Full-screen reading on / off |
| F10 | Menu |
| F1 | Help |
| Ctrl+Alt+D (any program) | Look up selected text |

## 10. Troubleshooting

- **"Windows protected your PC"**: the app is not code-signed. Click *More info → Run anyway* (check the SHA-256 first if you like).
- **No sound**: check the Windows volume and output device; try *Settings → Pronunciation → Test*. If the voice engine is blocked by security software, Unravel uses a Windows voice of the same accent if one is installed; otherwise it shows a message.
- **The shortcut does nothing**: another program may already use Ctrl+Alt+D; choose another in *Settings → Floating lookup*. Programs running as administrator cannot be read by a normal program.
- **Window off screen**: start Unravel again; it moves the window back onto a visible monitor. Deleting `settings.json` resets everything to defaults.
- **Log file**: `%LOCALAPPDATA%\Unravel\unravel.log`. Attach it to a bug report if you like (it records errors and timings, not your searches).
