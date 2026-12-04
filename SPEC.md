# Tunesaurus — Spec

A small guitar tuner. Pick a tuning, pluck a string, see how far to tune up or down.
Two apps share one engine: a **Windows desktop app** (WinUI 3, Fluent look) and a **mobile web app** (PWA for iPhone and Android phones).
Guiding principle: **simple UI, simple logic** — add complexity only when the functionality needs it.

## Platform & stack

Shared by both apps:

- C# / **.NET 11**.
- Pitch detection: hand-written **YIN**.
- Reference tone: hand-written **Karplus-Strong** plucked-string synthesis.

Windows app (`Tunesaurus`):

- UI built with **Microsoft.UI.Reactor** (experimental, C#-only declarative layer over WinUI 3).
- **Unpackaged** WinUI 3 app (plain exe, no MSIX / Store).
- Microphone capture: **NAudio** `WasapiCapture` (shared mode). Reference tone played with NAudio `WasapiOut`.

Mobile app (`Tunesaurus.Web`): **Blazor WebAssembly** PWA. See [Mobile app](#mobile-app-tunesaurusweb) below, and [ADR 0001](docs/decisions/0001-mobile-app-blazor-wasm-pwa.md) for why.

### Projects

| Project | Contents |
|---|---|
| `Tunesaurus.Core` | Plain .NET 11. Tunings, notes, YIN pitch detector, note/cents/closest-string math, reading smoothing. No UI, no audio. The single source of tuner logic for both apps. |
| `Tunesaurus` | Windows app: Reactor UI, NAudio capture, settings persistence. |
| `Tunesaurus.Web` | Mobile app: Blazor WebAssembly PWA. Razor UI, a small JS audio layer (mic capture, playback), settings in `localStorage`. References `Tunesaurus.Core`. |
| `Tunesaurus.Tests` | xUnit tests against Core (synthesized tones, note/cents math). No UI tests. Because both apps run the same Core, these tests cover the tuning logic of both. |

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

Identical in both apps, since both run `Tunesaurus.Core`.

- Frequency range **45–1000 Hz** (covers Drop A's A1 ≈ 55 Hz).
- Analysis window **4096 samples** (~85 ms at 48 kHz), new reading roughly every **50 ms**.
- Sensitivity is automatic (no slider): very low level gate + YIN confidence threshold. A small input level bar shows the mic is hearing the user.
- **String selection:** auto-detect the closest string in the selected tuning. Clicking a string **locks** it (readings are measured against that string); clicking again unlocks. Changing tuning clears the lock.
- **Reference tone:** every click on a string also plays that string's target note as a synthesized pluck (~2 s, exact pitch, default output device). Clicking another string cuts it off. Detection pauses while it plays (+200 ms) so the tuner never hears — or ticks — its own reference note.
- **Smoothing:** the median of the last 5 detected frequencies picks the string and drives the needle, so one stray detection (e.g. an octave error) can't switch strings. Detections more than 600¢ from the nearest string (1100¢ from a locked one, enough to tune E down to Drop A) are ignored like silence.
- **Hold:** when the signal stops, the last reading is held for 1.5 s, then the view returns to idle.
- **In tune:** within **±5 cents**.
- **Done ticks:** a string gets a ✓ after staying in tune for ~0.5 s. Brief wobbles out of tune (≤ 0.3 s, e.g. a string sitting a few cents off that jitters across the ±5¢ edge) don't restart that timer. The timer keeps running while a held "In tune" reading is still shown after the note fades, as long as it rests on at least 3 detections. Ticks persist until the tuning is changed.
- **All strings in tune:** when the last string gets its ✓, the app strums all open strings of the tuning (low → high, 40 ms apart) and the Tunesaurus rex (the app icon's character) stomps up into the center with a teal "RAWR! All strings in tune" speech bubble (~3 s animation). Detection pauses during the strum. The dino stays until the next pluck; it can trigger again after a tuning change. Chosen from four prototyped variants (branch `prototype/all-tuned-effects`).
- Beyond ±50¢ the needle pins to the edge; the text shows the real cents value (e.g. `D  −230¢  Tune up ↑`).

## UI (Windows app)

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
- The mobile app uses the same palette.

## Mobile app (`Tunesaurus.Web`)

A **Blazor WebAssembly PWA** for **phones only** (iPhone and Android). Same features and behavior as the Windows app, laid out for a portrait touch screen. Users open a URL and add it to their home screen; no App Store or Google Play, and updates go live on deploy. Decision and trade-offs: [ADR 0001](docs/decisions/0001-mobile-app-blazor-wasm-pwa.md).

### How it works

- **Core runs unchanged** in the browser. `TunerEngine`, `YinPitchDetector`, `Tunings` and `PluckSynth` are the same code the Windows app uses.
- **Mic capture (JS):** `getUserMedia` with `echoCancellation`, `noiseSuppression` and `autoGainControl` all **off** (the browser defaults would hurt detection, especially for an unplugged electric guitar). An **AudioWorklet** downmixes to mono and posts sample blocks to the main thread, which hands them to .NET through JS interop.
- **Sample rate:** whatever the phone's `AudioContext` runs at (usually 44.1 or 48 kHz). `TunerEngine` already scales its window to the sample rate.
- **Sliding window, ~20 readings/s and the pause while a reference note plays** currently live in the Windows app's `MicInput`. Move that logic into Core (e.g. a `SampleWindow` class with tests) before building the web app, so both apps share it.
- **Reference tone and strum:** `PluckSynth.Render` / `RenderStrum` output is copied into a Web Audio `AudioBuffer` and played. Detection pauses exactly as on Windows.
- **AOT required:** YIN over a 4096-sample window is ~3M multiply-adds per reading, 20 times a second. The default Blazor interpreter is likely too slow for that on a phone, so publish with `RunAOTCompilation` (needs the `wasm-tools` workload). Check on an older phone early, before building the UI.
- **Offline:** the service worker caches the whole app, so it works without signal after the first visit.

### Mobile UI

- **Portrait, single screen** (no routes; iOS can re-ask mic permission on navigation in installed web apps). Same elements as the Windows app, stacked:

```
┌───────────────────────────┐
│ rex Tunesaurus         ⚙  │  title row
│ [ E Standard          ▾]  │  tuning picker
│                    ▮▮▯    │  input level
│                           │
│            A              │  big target note
│           −12¢            │
│ |‒‒‒‒‒‒‒‒‒▼‒‒‒‒‒‒‒‒‒‒‒‒|  │  cents meter
│         Tune up ↑         │
│                           │
│ [E✓][A][D][G][B][E]       │  string buttons
└───────────────────────────┘
```

- **Tap to start:** phones only allow audio after a user gesture, so the first screen is a single "Tap to start tuning" button that creates the `AudioContext` and asks for the mic.
- **String buttons:** same states, thickness cue and screen-reader numbering as Windows. At least **48 × 48 px** touch targets; 6 strings fit across a 360 px wide screen.
- **⚙ sheet:** Theme (System / Light / Dark). The microphone picker only appears when the phone reports more than one input (e.g. a USB or headset mic).
- **Screen stays on** while tuning (Screen Wake Lock API, where supported).
- **No mic / access denied:** plain message, e.g. "Microphone blocked — allow it for this site in your browser settings".
- Rubik font, rex artwork and palette are shared with the Windows app.

### Phones only, not desktop

- On Windows, the native app is the desktop app (Fluent UI). The PWA is **not offered on desktop**.
- The `<link rel="manifest">` is added only on mobile devices (detected in JS), so desktop browsers never show "Install app".
- In a desktop browser the page still works (handy for development) and shows a small note pointing to the Windows app.

### Hosting & deployment

- Static files only, hosted on **Azure Static Web Apps (Free plan)** with a custom domain and its free, auto-renewing HTTPS certificate (HTTPS is required for mic access).
- A **GitHub Actions** workflow on push to `main`: install the .NET SDK and `wasm-tools` workload, `dotnet test`, publish `Tunesaurus.Web` (Release, AOT, trimmed), then deploy the publish output with `Azure/static-web-apps-deploy` and `skip_app_build: true`. We build ourselves rather than letting Static Web Apps' built-in build do it, so the .NET version and AOT toolchain are ours to choose.
- Phones pick up the new version on their next launch; a small "New version — reload" banner appears if the app is open during an update.

## Persistence

- Windows: `%LocalAppData%\Tunesaurus\settings.json` — last tuning, microphone, theme.
- Mobile: `localStorage` — last tuning, microphone (if picked), theme.

## Out of scope (for now)

- Custom tunings / tuning editor, open tunings, DADGAD.
- 7-string and bass (model supports it; detection range would need extending for bass).
- Adjustable reference pitch.
- Keyboard shortcuts beyond standard tab/focus navigation.
- The PWA on desktop (see above), and App Store / Google Play releases of the mobile app.
- Haptics, background listening.

## Later

- ~~**App icon**~~: done. "Peg-back rex", an original T-rex whose back spikes are tuning keys, in teal-300 on a slate-900 tile. The same rex replaces the 🦖 emoji in the celebration. Master artwork: `Tunesaurus/Assets/tunesaurus.svg`; rebuild the `.ico` with `python docs/design/build-icon.py`. The rejected concepts are kept in `docs/design/icon-concepts/`.
