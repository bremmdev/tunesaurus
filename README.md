# Tunesaurus

<img src="Tunesaurus/Assets/tunesaurus-256.png" alt="Tunesaurus icon: a teal T-rex with tuning keys as back spikes" width="96">

A small Windows guitar tuner. Pick a tuning, pluck a string, and see how far to tune up or down. It uses your laptop's built-in mic or any USB/standalone microphone, and it's sensitive enough for an unplugged electric guitar.

Built with C# / .NET 11 and [Microsoft.UI.Reactor](https://microsoft.github.io/microsoft-ui-reactor/latest/) (experimental, C#-only UI on top of WinUI 3).

![Tunesaurus in dark mode, set to C Standard and waiting for a string to be plucked. The six string buttons run from the thickest string on the left to the thinnest on the right.](docs/screenshot-idle.png)

<p>
  <img src="docs/screenshot-reading.png" width="49%" alt="Light mode, E Standard: the A string reads 12 cents flat, so the needle sits left of center in amber with the hint Tune up. The low E already has a check mark.">
  <img src="docs/screenshot-rawr.png" width="49%" alt="Light mode: every string has a check mark and the Tunesaurus rex says RAWR! All strings in tune.">
</p>

## Features

- **11 rock/metal tunings**: E, Eb, D, C#, C and B Standard; Drop D, C#, C, B and A.
- **Auto string detection**: the closest string in the chosen tuning is picked for you.
- **Lock a string**: click a string to measure only against it, which helps when a string is way out. Click again to unlock.
- **Reference note**: clicking a string also plays its target note as a plucked-string sound.
- **Cents meter** with a "Tune up ↑" / "Tune down ↓" hint. It turns green within ±5 cents, and a string gets a ✓ once it stays in tune.
- **All tuned? RAWR!** When every string is ticked, the app strums the open strings and the Tunesaurus rex stomps in to celebrate.
- **Light / dark theme**: follows Windows, or can be overridden in ⚙ settings.
- Remembers your tuning, microphone and theme.

## Requirements

- Windows 10 (1809+) or Windows 11
- [.NET 11 SDK](https://dotnet.microsoft.com/download)
- A microphone, with access allowed for desktop apps under **Settings › Privacy & security › Microphone**

## Run

```sh
dotnet run --project Tunesaurus
```

Run the tests:

```sh
dotnet test
```

The app is unpackaged (a plain exe, no MSIX). It depends on the Windows App SDK runtime. If the exe won't start on another PC, install the [Windows App Runtime](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads) there, or publish self-contained:

```sh
dotnet publish Tunesaurus -c Release -r win-x64 --self-contained -p:WindowsAppSDKSelfContained=true
```

## Project layout

| Project | What's in it |
|---|---|
| `Tunesaurus.Core` | Plain .NET, no UI or audio. Tunings (`Tunings.cs`), YIN pitch detection (`YinPitchDetector.cs`), tuner logic: string picking, smoothing, hold, done ticks (`TunerEngine.cs`), and the plucked reference tone (`PluckSynth.cs`). |
| `Tunesaurus` | The Reactor UI (`TunerApp.cs`), microphone capture with NAudio/WASAPI (`MicInput.cs`), reference tone playback (`ReferenceTone.cs`), colors (`Palette.cs`) and settings (`AppSettings.cs`). |
| `Tunesaurus.Tests` | xUnit tests for Core, using generated test tones. |

## How it works

1. `MicInput` captures the mic in shared mode and keeps a sliding window of the last 4096 samples (~85 ms). About 20 times a second it passes that window to `TunerEngine`.
2. `TunerEngine` ignores anything below −60 dBFS (room hum, silence). It then runs YIN pitch detection over 45–1000 Hz, which covers Drop A's low A at 55 Hz.
3. The last 5 detected pitches are median-smoothed so the needle doesn't jitter, then compared with the closest string, or the locked one, in cents. Pitches nowhere near any string (stray overtones, noise) are ignored. When you stop playing, the reading holds for 1.5 s and then the view returns to idle.
4. The UI re-renders from the resulting immutable `TunerState`.

The celebration lives in `DinoCelebration.cs`. The strum is `PluckSynth.RenderStrum`, and the trigger is `TunerState.AllDone`.

`PluckSynth` uses Karplus-Strong synthesis, with an all-pass filter so the pitch is exact. Detection pauses while a reference note plays, so the tuner never tunes its own sound.

## Settings

Settings are stored in `%LocalAppData%\Tunesaurus\settings.json`. Delete the file to reset them.

## Credits

- [Rubik](https://github.com/googlefonts/rubik) font by The Rubik Project Authors, licensed under the SIL Open Font License 1.1 (`Tunesaurus/Assets/Fonts/Rubik-OFL.txt`).

## Docs

The full design decisions are in [SPEC.md](SPEC.md). Architecture decisions are recorded in [docs/decisions](docs/decisions/), starting with [why the mobile app is a Blazor WebAssembly PWA](docs/decisions/0001-mobile-app-blazor-wasm-pwa.md). The icon concepts we explored, and why we chose the Peg-back rex, are in [docs/design/icon-concepts](docs/design/icon-concepts/README.md).

To rebuild the icon after editing `Tunesaurus/Assets/tunesaurus.svg`, run `python docs/design/build-icon.py` (needs Edge and Pillow).
