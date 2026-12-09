"""Stream Deck key icons for Soma (144x144). Run: python assets/make_icons.py"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

SIZE = 576  # draw at 4x, downsample for smooth edges
OUT = 144
BG = (17, 20, 24)
FG = (236, 238, 240)
ACCENT = (217, 12, 28)
DEV = (245, 166, 35)
FONT = "C:/Windows/Fonts/bahnschrift.ttf"


def wave(draw: ImageDraw.ImageDraw, color: tuple[int, int, int]) -> None:
    """Radio-style sound bars above the wordmark."""
    heights = (60, 120, 190, 250, 190, 120, 60)
    bar_w, gap = 34, 22
    total = len(heights) * bar_w + (len(heights) - 1) * gap
    x = (SIZE - total) // 2
    mid = 205
    for i, h in enumerate(heights):
        c = color if i == 3 else FG
        draw.rounded_rectangle((x, mid - h // 2, x + bar_w, mid + h // 2), radius=bar_w // 2, fill=c)
        x += bar_w + gap


def icon(path: Path, tag: str | None, out: int = OUT) -> None:
    img = Image.new("RGB", (SIZE, SIZE), BG)
    d = ImageDraw.Draw(img)
    accent = DEV if tag else ACCENT
    d.rectangle((0, SIZE - 22, SIZE, SIZE), fill=accent)
    wave(d, accent)
    font = ImageFont.truetype(FONT, 150)
    font.set_variation_by_name("Bold Condensed")
    text = "SOMA"
    w = d.textlength(text, font=font)
    d.text(((SIZE - w) / 2, 330), text, font=font, fill=FG)
    if tag:
        small = ImageFont.truetype(FONT, 70)
        small.set_variation_by_name("Bold")
        tw = d.textlength(tag, font=small)
        pad = 18
        box = (SIZE - tw - 2 * pad - 24, 24, SIZE - 24, 24 + 92)
        d.rounded_rectangle(box, radius=16, fill=DEV)
        d.text((box[0] + pad, 30), tag, font=small, fill=BG)
    img.resize((out, out), Image.LANCZOS).save(path)


if __name__ == "__main__":
    here = Path(__file__).parent
    icon(here / "soma-key.png", None)
    icon(here / "soma-dev-key.png", "DEV")
    # The settings app (installed from Edge) and the exe use the same mark for now.
    ui = here.parent / "src" / "Soma.App" / "ui"
    full = here / "soma-512.png"
    icon(full, None, 512)
    icon(ui / "icon-512.png", None, 512)
    icon(ui / "icon-192.png", None, 192)
    Image.open(full).save(here / "soma.ico", sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
    full.unlink()
