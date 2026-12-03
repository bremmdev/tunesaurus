# ADR 0001: Mobile app as a Blazor WebAssembly PWA

- **Status:** Accepted
- **Date:** 2026-12-03

## Context

Tunesaurus is a Windows app (WinUI 3 via Microsoft.UI.Reactor). We want it on phones too, with one hard requirement: **updates should not wait for App Store / Google Play review**.

The repo is already split well for this. `Tunesaurus.Core` is plain .NET with no UI and no audio: tunings, YIN pitch detection, the tuner engine (string picking, smoothing, hold, done ticks) and the Karplus-Strong synth, all covered by xUnit tests. The UI (Reactor/WinUI) and audio (NAudio/WASAPI) are Windows-only and can't be converted to another platform by any tool, so a phone version needs its own UI and audio layer in any case. The real question is whether the tuner logic is **shared or copied**.

## Options considered

### How to reach phones

| Option | Verdict |
|---|---|
| **.NET MAUI** | Rejected. Reuses Core directly, but every update goes through store review. |
| **Store app with over-the-air updates** (Capacitor + Capgo, Expo + EAS Update) | Rejected for now. Avoids review for web/JS changes, but still needs store accounts and fees, an initial review, and review for any native change. More moving parts than we need. |
| **PWA** (installable web app) | **Chosen.** No stores, no review, no fees; updates go live on deploy. Mic and Web Audio work in mobile Safari and Chrome. |

### Which PWA stack

| | **Blazor WebAssembly** (chosen) | **TypeScript** |
|---|---|---|
| Tuner logic | `Tunesaurus.Core` runs unchanged | Port of ~370 lines of Core to TS |
| Source of truth | One. A fix in Core lands in both apps | Two copies that will drift apart |
| Tests | Existing xUnit tests cover both apps | New TS tests needed; xUnit only covers Windows |
| First download | A few MB (.NET runtime + AOT-compiled app), then cached | A few hundred KB |
| Cold start | Slower (runtime boot) | Near-instant |
| Browser APIs | Through JS interop; still needs ~50 lines of JS for mic and playback | Direct |
| DSP speed | Needs AOT compilation; the interpreter is likely too slow for YIN on phones | Fast enough with plain JS |
| Build | `wasm-tools` workload, slower AOT publish | Standard Vite/npm |
| Skills | Stays in C#/.NET, same as the Windows app | TS is also familiar |

## Decision

Build `Tunesaurus.Web`, a **Blazor WebAssembly PWA** in the same repo and solution, referencing `Tunesaurus.Core`. It is a second front end on the shared engine, not a conversion of the Windows app. GitHub Actions tests, publishes and deploys it to Azure Static Web Apps (Free plan) on every push to `main`.

**The Windows app stays** as the desktop app, because we want the native Fluent UI there. The PWA is **phones only**: the web manifest is added only on mobile devices, so desktop browsers never offer to install it.

The deciding factor over TypeScript is a **single source of truth for the tuning logic**. Because we keep the Windows app, the tuner behavior (thresholds, smoothing, hold, done ticks, celebration trigger) has to stay identical across them, and duplicating it would mean every tweak is made, tested and verified twice. TypeScript would win if the PWA were to *replace* the Windows app; since it doesn't, sharing Core is worth Blazor's costs.

## Consequences

**Good**

- One implementation of the tuner logic, tested once, used by both apps.
- Phone updates ship on `git push`; no store accounts, review or fees.
- Works offline after the first visit (service worker cache).
- Logic that currently lives in the Windows app's `MicInput` (sliding window, ~20 readings/s, pause while a reference note plays) moves into Core, which makes it testable and shared.

**Costs we accept**

- Bigger first download and slower cold start than a TypeScript app. Acceptable for a tool people install once and reopen.
- A JS layer is still needed for mic capture (AudioWorklet) and playback, plus the interop between JS and .NET.
- AOT publishing is required and makes CI builds slower.
- Not in the stores, so people need the link, and iPhone users have to use Share → Add to Home Screen themselves.
- Web-platform limits: iOS installed web apps can re-ask mic permission and have had intermittent mic bugs; Screen Wake Lock support varies; no haptics on iOS.

**Risks and how we check them**

| Risk | Mitigation |
|---|---|
| YIN too slow on older phones, even with AOT | Spike first: Core + AOT + mic on an older phone, measure time per reading, before building the UI. Fallbacks: a smaller window or a lower reading rate on slow devices. |
| JS → .NET interop overhead per audio block | Send one block per reading (~20/s), not per audio callback; measure in the spike. |
| Browser audio processing hurting detection | `echoCancellation`, `noiseSuppression`, `autoGainControl` all off. |
| iOS re-asking for the mic | Single-screen app, no route changes; "Tap to start" sets up audio once. |

## Revisit if

- The AOT spike shows Blazor can't keep up on reasonable phones → port Core to TypeScript instead.
- We want the app to be findable in the stores → wrap the same PWA (e.g. Capacitor, or PWABuilder for Google Play).
- The Windows app is ever retired in favor of the web app → a lean TypeScript PWA becomes the simpler option.
