# Tunesaurus — Spec

A small Windows desktop guitar tuner. Pick a tuning, pluck a string, see how far to tune up or down.
Guiding principle: **simple UI, simple logic** — add complexity only when the functionality needs it.

## Platform & stack

- C# / **.NET 11**, UI built with **Microsoft.UI.Reactor** (experimental, C#-only declarative layer over WinUI 3).
- **Unpackaged** WinUI 3 app (plain exe, no MSIX / Store).
- Microphone capture: **NAudio** `WasapiCapture` (shared mode).
- Pitch detection: hand-written **YIN**.
- Reference tone: hand-written **Karplus-Strong** plucked-string synthesis, played with NAudio `WasapiOut`.

### Projects

| Project | Contents |
|---|---|
| `Tunesaurus.Core` | Plain .NET 11. Tunings, notes, YIN pitch detector, note/cents/closest-string math, reading smoothing. No UI, no audio. |
| `Tunesaurus` | Reactor app, NAudio capture, settings persistence. |
| `Tunesaurus.Tests` | xUnit tests against Core (synthesized tones, note/cents math). No UI tests. |

## Instruments & tunings

- 6-string guitar now. 7-string and bass may come later: a **tuning is just a name + list of notes**; string count is never hardcoded, and the UI lays out however many string buttons the tuning has.
- Notes are displayed in the tuning's own spelling (Eb Standard shows `Ab`, Drop C# shows `G#`).
- Fixed, hardcoded list (no editor), in this order:

| Standard | Notes (low → high) | Drop | Notes (low → high) |
|---|---|---|---|
| E Standard | E A D G B E | Drop D | D A D G B E |
| Eb Standard | Eb Ab Db Gb Bb Eb | Drop C# | C# G# C# F# A# D# |
| D Standard | D G C F A D | Drop C | C G C F A D |
| C# Standard | C# F# B E G# C# | Drop B | B F# B E G# C# |
| C Standard | C F Bb Eb G C | Drop A | A E A D F# B |
| B Standard | B E A D F# B | | |

- Reference pitch fixed at **A4 = 440 Hz**.

## Detection

- Frequency range **45–1000 Hz** (covers Drop A's A1 ≈ 55 Hz).
- Analysis window **4096 samples** (~85 ms at 48 kHz), new reading roughly every **50 ms**.
- Sensitivity is automatic (no slider): very low level gate + YIN confidence threshold. A small input level bar shows the mic is hearing the user.
- **String selection:** auto-detect the closest string in the selected tuning. Clicking a string **locks** it (readings are measured against that string); clicking again unlocks. Changing tuning clears the lock.
- **Reference tone:** every click on a string also plays that string's target note as a synthesized pluck (~2 s, exact pitch, default output device). Clicking another string cuts it off. Detection pauses while it plays (+200 ms) so the tuner never hears — or ticks — its own reference note.
- **Smoothing:** needle shows the median of the last 5 readings.
- **Hold:** when the signal stops, the last reading is held for 1.5 s, then the view returns to idle.
- **In tune:** within **±5 cents**.
- **Done ticks:** a string gets a ✓ after staying in tune for ~0.5 s. Ticks persist until the tuning is changed.
- **All strings in tune:** when the last string gets its ✓, the app strums all open strings of the tuning (low → high, 40 ms apart) and the Tunesaurus rex (the app icon's character) stomps up into the center with a teal "RAWR! All strings in tune" speech bubble (~3 s animation). Detection pauses during the strum. The dino stays until the next pluck; it can trigger again after a tuning change. Chosen from four prototyped variants (branch `prototype/all-tuned-effects`).
- Beyond ±50¢ the needle pins to the edge; the text shows the real cents value (e.g. `D  −230¢  Tune up ↑`).

## UI

- Fixed **720 × 405** (16:9) window, not resizable, no maximize. Slate background extends into the title bar. Rounded elements (~8 px radius).
- **Branding:** the title bar shows the rex next to a bold Rubik "Tunesaurus" wordmark (custom, since the built-in title text can't be restyled; the window title stays "Tunesaurus" for the taskbar), and a large rex at 5% opacity sits on the left of the window as a backdrop (behind all content, not clickable, hidden from screen readers).
- **Typography:** Rubik (bundled in `Assets/Fonts`, SIL OFL 1.1) everywhere except icons: extra-bold for the big note and "RAWR!", bold for hints and string names, semibold for labels. Chosen from five prototyped fonts (branch `prototype/fonts`).

```
┌──────────────────────────────────────────────────────────┐
│ Tunesaurus                 [ E Standard  ▾]   ▮▮▯   ⚙    │  title row
│                                                          │
│                          A                               │  big target note
│                        −12¢                              │
│        |‒‒‒‒‒‒‒‒‒‒‒‒‒‒‒‒‒‒▼‒‒‒‒‒‒‒‒‒‒‒‒‒‒‒‒‒‒‒|           │  cents meter −50 … +50
│                     Tune up ↑                            │
│                                                          │
│     [ E✓ ]  [ A ]  [ D ]  [ G ]  [ B ]  [ E ]            │  string buttons
└──────────────────────────────────────────────────────────┘
```

- **⚙ flyout:** Microphone dropdown (defaults to the Windows default input device) and Theme: **System** (default) / Light / Dark.
- **String thickness cue:** strings run thickest (left) to thinnest (right); each button shows a short line under the note drawn at the string's relative thickness (4 px → 1 px). Screen readers get the guitar numbering: the thickest string is "String 6", the thinnest "String 1".
- **String button states:**

| State | Look |
|---|---|
| Normal | slate surface, slate text |
| Auto-detected (active) | teal outline |
| Locked | filled teal, contrasting text, lock marker |
| Done | small green ✓ (combines with the above) |

- **Idle:** big note shows `–`, needle centered in muted slate, hint "Pluck a string".
- **No mic / access denied:** meter area shows a plain message, e.g. "Microphone unavailable — check Settings › Privacy › Microphone". App keeps running; another device can be picked.

### Colors (Tailwind palette)

| Role | Light | Dark |
|---|---|---|
| Background | slate-50 `#f8fafc` | slate-900 `#0f172a` |
| Surface | slate-200 `#e2e8f0` | slate-800 `#1e293b` |
| Text | slate-900 `#0f172a` | slate-100 `#f1f5f9` |
| Muted text | slate-500 `#64748b` | slate-400 `#94a3b8` |
| Theme / chrome (teal) | teal-700 `#0f766e` | teal-300 `#5eead4` |
| In tune | green-600 `#16a34a` | green-400 `#4ade80` |
| Needs tuning | amber-700 `#b45309` | amber-300 `#fcd34d` |

- **Teal** is chrome only: title, active/locked strings, level bar, focus.
- Needle + hint: **amber** when out of tune, **green** when in tune. No other colors.

## Persistence

`%LocalAppData%\Tunesaurus\settings.json` — last tuning, microphone, theme.

## Out of scope (for now)

- Custom tunings / tuning editor, open tunings, DADGAD.
- 7-string and bass (model supports it; detection range would need extending for bass).
- Adjustable reference pitch.
- Keyboard shortcuts beyond standard tab/focus navigation.

## Later

- ~~**App icon**~~: done. "Peg-back rex", an original T-rex whose back spikes are tuning keys, in teal-300 on a slate-900 tile. The same rex replaces the 🦖 emoji in the celebration. Master artwork: `Tunesaurus/Assets/tunesaurus.svg`; rebuild the `.ico` with `python docs/design/build-icon.py`. The rejected concepts are kept in `docs/design/icon-concepts/`.
