"""
Rebuild the app icon from Tunesaurus/Assets/tunesaurus.svg.

Renders the SVG at every Windows icon size with headless Microsoft Edge (crisp vector rendering
per size instead of downscaling one bitmap), then packs them into tunesaurus.ico with Pillow.

    python docs/design/build-icon.py

Needs: Windows with Microsoft Edge, Python 3 with Pillow.
"""
import pathlib
import subprocess
import tempfile

from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parents[2]
ASSETS = ROOT / "Tunesaurus" / "Assets"
SOURCE = ASSETS / "tunesaurus.svg"
SIZES = [16, 20, 24, 32, 40, 48, 64, 256]
EDGE_PATHS = [
    pathlib.Path(r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"),
    pathlib.Path(r"C:\Program Files\Microsoft\Edge\Application\msedge.exe"),
]


def render_sheet(work: pathlib.Path) -> Image.Image:
    """Lay out every size side by side on a transparent page and screenshot it once."""
    x, cells = 0, []
    for size in SIZES:
        cells.append(f'<img src="{SOURCE.as_uri()}" width="{size}" height="{size}" '
                     f'style="position:absolute;left:{x}px;top:0">')
        x += size + 8
    page = work / "sheet.html"
    page.write_text(f'<!doctype html><html><body style="margin:0;background:transparent">{"".join(cells)}</body></html>',
                    encoding="utf-8")

    edge = next(p for p in EDGE_PATHS if p.exists())
    shot = work / "sheet.png"
    subprocess.run([str(edge), "--headless", "--disable-gpu", "--hide-scrollbars",
                    "--force-device-scale-factor=1", "--default-background-color=00000000",
                    f"--window-size={x},{max(SIZES)}", f"--screenshot={shot}", page.as_uri()],
                   check=True, capture_output=True, timeout=60)
    return Image.open(shot).convert("RGBA")


def main() -> None:
    with tempfile.TemporaryDirectory() as tmp:
        sheet = render_sheet(pathlib.Path(tmp))

    images, x = [], 0
    for size in SIZES:
        images.append(sheet.crop((x, 0, x + size, size)))
        x += size + 8

    largest = images[-1]
    largest.save(ASSETS / "tunesaurus-256.png")
    largest.save(ASSETS / "tunesaurus.ico", format="ICO",
                 sizes=[(s, s) for s in SIZES], append_images=images[:-1])
    print(f"Wrote tunesaurus.ico ({', '.join(map(str, SIZES))} px) and tunesaurus-256.png")


if __name__ == "__main__":
    main()
