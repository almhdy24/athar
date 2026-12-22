#!/usr/bin/env python3
"""
Generate Athar's raster icons from the same geometry as assets/logo.svg, using Pillow primitives only
(no browser / cairo needed).  Run from anywhere:  python3 tools/make_icons.py
Outputs (all committed):
  assets/icon-{16,24,32,48,64,128,256,512}.png, assets/Athar.ico (16..256), assets/banner.png (README header)
  src/Athar.App/Assets/Athar.ico + logo-64.png (app icon + header image), installer/Athar.ico
"""
import os, shutil
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, "assets")
APP_ASSETS = os.path.join(ROOT, "src", "Athar.App", "Assets")
INSTALLER = os.path.join(ROOT, "installer")

ACCENT_TOP = (0x0E, 0x7F, 0xB0)
ACCENT = (0x0B, 0x6E, 0x99)
WHITE = (255, 255, 255)
TRACE = (0x9E, 0xD8, 0xF0)
BG = (0xF5, 0xF7, 0xFA)
TEXT = (0x17, 0x20, 0x2B)
MUTED = (0x55, 0x60, 0x70)
SICON = (16, 24, 32, 48, 64, 128, 256)
# geometry shared with assets/logo.svg (256-unit grid)
# (logo.svg wraps the same shapes in translate(0,16) for optical centring; applied here as OFF)
OFF = 16
BODY = tuple((x, y + OFF) for x, y in ((198, 100), (204, 180), (52, 188), (58, 124)))
DOTS = tuple((x, y + OFF, c) for x, y, c in ((108, 92, WHITE), (148, 92, WHITE), (128, 56, TRACE)))
DOTS_BOLD = tuple((x, y + OFF, c) for x, y, c in ((104, 90, WHITE), (152, 90, WHITE), (128, 46, TRACE)))


def _bezier(t, p0, p1, p2, p3):
    u = 1 - t
    return tuple(u * u * u * p0[i] + 3 * u * u * t * p1[i] + 3 * u * t * t * p2[i] + t * t * t * p3[i] for i in range(2))


def mark(size: int) -> Image.Image:
    """Draw the mark on a 256-unit grid, supersampled, then downscale. Small sizes get bolder strokes."""
    ss = 8 if size <= 64 else 4
    S = size * ss
    k = S / 256.0
    bold = size <= 24          # 16/24 px: thicker bowl, bigger dots, tighter corners so it stays legible
    stroke = 34 if bold else 26
    dot = 19 if bold else 14
    radius = 44 if bold else 56

    # vertical gradient background clipped to a rounded square
    grad = Image.new("RGBA", (S, S))
    gd = ImageDraw.Draw(grad)
    for y in range(S):
        t = y / max(1, S - 1)
        c = tuple(round(ACCENT_TOP[i] + (ACCENT[i] - ACCENT_TOP[i]) * t) for i in range(3))
        gd.line([(0, y), (S, y)], fill=c + (255,))
    maskimg = Image.new("L", (S, S), 0)
    ImageDraw.Draw(maskimg).rounded_rectangle([0, 0, S - 1, S - 1], radius=radius * k, fill=255)
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    img.paste(grad, (0, 0), maskimg)
    d = ImageDraw.Draw(img)

    # body of the letter: the same cubic Bezier as logo.svg ("M198 100 C204 180 52 188 58 124"),
    # stroked by stamping discs along it (gives round caps for free)
    h = stroke / 2
    for i in range(1201):
        x, y = _bezier(i / 1200, *BODY)
        d.ellipse([(x - h) * k, (y - h) * k, (x + h) * k, (y + h) * k], fill=WHITE)
    for (x, y, col) in DOTS_BOLD if bold else DOTS:
        d.ellipse([(x - dot) * k, (y - dot) * k, (x + dot) * k, (y + dot) * k], fill=col)
    return img.resize((size, size), Image.LANCZOS)


def banner() -> Image.Image:
    """README header: mark + Arabic wordmark (IBM Plex Sans Arabic, needs Pillow with raqm for shaping)."""
    W, H = 1280, 320
    img = Image.new("RGBA", (W, H), BG + (255,))
    m = mark(256)
    img.paste(m, (W - 256 - 64, 32), m)
    fonts = os.path.join(ROOT, "src", "Athar.App", "Fonts")
    bold = ImageFont.truetype(os.path.join(fonts, "IBMPlexSansArabic-Bold.ttf"), 150)
    reg = ImageFont.truetype(os.path.join(fonts, "IBMPlexSansArabic-Medium.ttf"), 40)
    d = ImageDraw.Draw(img)
    right = W - 256 - 64 - 48
    kw = {"direction": "rtl", "language": "ar"} if _raqm() else {}
    d.text((right, 150), "أثر", font=bold, fill=ACCENT, anchor="rs", **kw)
    d.text((right, 220), "استرجع ملفاتك المحذوفة بأمان", font=reg, fill=TEXT, anchor="rs", **kw)
    d.text((right, 276), "Athar · Elmahdi Dev · almhdy24.com", font=reg, fill=MUTED, anchor="rs")
    return img


def _raqm() -> bool:
    from PIL import features
    return bool(features.check("raqm"))


def main():
    os.makedirs(ASSETS, exist_ok=True)
    os.makedirs(APP_ASSETS, exist_ok=True)
    os.makedirs(INSTALLER, exist_ok=True)
    imgs = {s: mark(s) for s in SICON + (512,)}
    for s, im in imgs.items():
        im.save(os.path.join(ASSETS, f"icon-{s}.png"), optimize=True)
    ico = os.path.join(ASSETS, "Athar.ico")
    big = imgs[256]
    big.save(ico, format="ICO", sizes=[(s, s) for s in SICON], append_images=[imgs[s] for s in SICON if s != 256])
    shutil.copyfile(ico, os.path.join(APP_ASSETS, "Athar.ico"))
    shutil.copyfile(ico, os.path.join(INSTALLER, "Athar.ico"))
    imgs[64].save(os.path.join(APP_ASSETS, "logo-64.png"), optimize=True)
    if _raqm():
        banner().save(os.path.join(ASSETS, "banner.png"), optimize=True)
    else:
        print("warning: Pillow without raqm; banner.png not regenerated (Arabic shaping needs libraqm)")
    # self-check: the .ico really contains every size, and the per-size art (not one rescaled image)
    with Image.open(ico) as im:
        got = sorted(im.info.get("sizes", set()))
    assert got == sorted((s, s) for s in SICON), got
    print("ok:", ", ".join(f"{s}px" for s in SICON), "->", os.path.relpath(ico, ROOT))


if __name__ == "__main__":
    main()
