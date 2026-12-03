# Icon concepts

Reference archive of the four dinosaur concepts explored for the Tunesaurus icon. We kept them so the alternatives aren't lost.

**Decision (2026-12-03): B · Peg-back rex.** It's a friendly T-rex whose back spikes are tuning keys. It's an original character (the Windows 🦖 emoji isn't ours to use as a logo), it reads as a dinosaur down to 16 px, and the same character appears in the app's "RAWR! All strings in tune" celebration.

| Concept | Idea | Why not chosen |
|---|---|---|
| A · Headstock-saurus | Sauropod whose head is a guitar headstock with six pegs | Thin neck and pegs turn to noise at 24 px and below |
| **B · Peg-back rex** | T-rex with tuning keys as back spikes | **Chosen** |
| C · Plectrum rex | T-rex head cut out of a guitar pick | Crisp at 16 px, but the head reads like a letter "P"; more logo than character |
| D · Meter-saurus | Stegosaurus whose plates form a tuner gauge (green plate = in tune) | Best story, but busiest at small sizes and least character-like |

## Files

- `icon-concepts.html`: the comparison page. Open it in a browser to see every concept at real Windows sizes, on light and dark taskbars, and in the celebration. Switch with ◀ ▶, the ←/→ keys, or `?variant=A|B|C|D`.
- `*-dark.svg` / `*-light.svg`: each concept on the dark (app) tile and on a light-theme tile.

## The final icon

The production files live in `Tunesaurus/Assets/`:

- `tunesaurus.svg`: master artwork (concept B on the slate-900 tile)
- `tunesaurus.ico` / `tunesaurus-256.png`: generated from the master with `python docs/design/build-icon.py`
- `rex-dark.svg` / `rex-light.svg`: the rex without a tile, used in the celebration
