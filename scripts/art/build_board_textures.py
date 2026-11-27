#!/usr/bin/env python3
"""Build the board deck atlases.

Each board gets one 1024x1024 atlas with three regions, matching the UVs in
`Assets/Scripts/Rider/BoardArt.cs`:

    u 0.00 .. 0.20   deck top    (205 x 1024 px, the board's 0.34 x 1.7 m aspect)
    u 0.20 .. 0.40   deck base   (mirrored art, seen in grabs)
    u 0.40 .. 0.46   rail edge   (metallic gradient for the side faces)

The art is drawn procedurally (Pillow, 4x supersampled) so it follows D7.1: no
third-party textures, and the script is the regeneration path for the committed
PNGs. Board names use Snowbound Display.

Run from the repo root (needs Pillow):

    python3 -m pip install pillow
    python3 scripts/art/build_board_textures.py

Writes Assets/Resources/Textures/Boards/<id>_atlas.png (+ .meta) and a preview
sheet under Builds/Preview/Boards/.
"""
from __future__ import annotations

import math
import os
import random
import uuid

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
FONT_PATH = os.path.join(ROOT, "Assets/Resources/Fonts/SnowboundDisplay.ttf")
OUT_DIR = os.path.join(ROOT, "Assets/Resources/Textures/Boards")
PREVIEW_DIR = os.path.join(ROOT, "Builds/Preview/Boards")

ATLAS = 1024
TOP_W = 205          # 0.20 * 1024, the top strip
BASE_W = 205         # 0.20 * 1024, the base strip
EDGE_X = TOP_W + BASE_W
EDGE_W = 61          # 0.06 * 1024, the rail strip
SS = 4               # supersampling for the vertical strips
ATLAS_PAD = (7, 8, 11)


def rgb(value: str | tuple[int, int, int]) -> tuple[int, int, int]:
    if isinstance(value, tuple):
        return value
    value = value.lstrip("#")
    return tuple(int(value[i:i + 2], 16) for i in (0, 2, 4))


def mix(a, b, t: float):
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(3))


def lighten(c, t: float):
    return mix(c, (255, 255, 255), t)


def darken(c, t: float):
    return mix(c, (0, 0, 0), t)


# --------------------------------------------------------------------------- helpers
def vgrad(w: int, h: int, top, bottom) -> Image.Image:
    img = Image.new("RGB", (1, h))
    img.putdata([mix(top, bottom, y / max(1, h - 1)) for y in range(h)])
    return img.resize((w, h), Image.BILINEAR)


def grain(img: Image.Image, rng: random.Random, amount: float = 0.05) -> Image.Image:
    """Low-frequency screen-print grain, deterministic for a given rng."""
    w, h = img.size
    nw, nh = max(1, w // 6), max(1, h // 6)
    n = Image.new("L", (nw, nh))
    n.putdata([max(0, min(255, int(128 + rng.gauss(0, 20)))) for _ in range(nw * nh)])
    n = n.resize((w, h), Image.NEAREST).convert("RGB")
    return Image.blend(img, n, amount)


def text_layer(text: str, font: ImageFont.FreeTypeFont, fill, tracking: float) -> Image.Image:
    widths = [font.getlength(ch) for ch in text]
    total = sum(widths) + tracking * max(0, len(text) - 1)
    asc, desc = font.getmetrics()
    pad = 12
    img = Image.new("RGBA", (int(math.ceil(total)) + 2 * pad, asc + desc + 2 * pad), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    x = float(pad)
    for ch, w in zip(text, widths):
        d.text((x, pad), ch, font=font, fill=fill + (255,), anchor="la")
        x += w + tracking
    return img


def paste_text(base: Image.Image, text: str, font: ImageFont.FreeTypeFont, fill,
               cx: float, cy: float, tracking: float = 0.0, rotate: int = 0) -> float:
    layer = text_layer(text, font, fill, tracking)
    if rotate:
        layer = layer.rotate(rotate, expand=True, resample=Image.BICUBIC)
    base.paste(layer, (int(cx - layer.width / 2), int(cy - layer.height / 2)), layer)
    return layer.width


def poly(d: ImageDraw.ImageDraw, w: int, h: int, pts, fill):
    d.polygon([(x * w, y * h) for x, y in pts], fill=fill)


def line(d: ImageDraw.ImageDraw, w: int, h: int, pts, fill, width: float):
    d.line([(x * w, y * h) for x, y in pts], fill=fill, width=max(1, int(width)), joint="curve")


def circle(d: ImageDraw.ImageDraw, w: int, h: int, x: float, y: float, r: float, fill, outline=None, width: int = 0):
    box = [(x - r) * w, (y - r * w / h) * h, (x + r) * w, (y + r * w / h) * h]
    d.ellipse(box, fill=fill, outline=outline, width=width)


# --------------------------------------------------------------------------- palettes
PALETTES = {
    "standard": dict(
        name="STANDARD",
        bg=rgb("#0A1D33"), deep=rgb("#050D18"),
        primary=rgb("#1AD9F2"), secondary=rgb("#7FF3FF"),
        accent=rgb("#0E7A99"), ink=rgb("#EAFBFF"),
    ),
    "iceblade": dict(
        name="ICEBLADE",
        bg=rgb("#071A2E"), deep=rgb("#030B14"),
        primary=rgb("#B3E6FF"), secondary=rgb("#4FA8E0"),
        accent=rgb("#2D6E9E"), ink=rgb("#F2FBFF"),
    ),
    "rocket": dict(
        name="ROCKET",
        bg=rgb("#2A0A07"), deep=rgb("#120302"),
        primary=rgb("#FF3B2A"), secondary=rgb("#FF9500"),
        accent=rgb("#FFC44D"), ink=rgb("#FFF4E8"),
    ),
    "spindeck": dict(
        name="SPIN DECK",
        bg=rgb("#1B0730"), deep=rgb("#0B0214"),
        primary=rgb("#A35CFF"), secondary=rgb("#FF4DC4"),
        accent=rgb("#6E2BC4"), ink=rgb("#F5EBFF"),
    ),
    "tank": dict(
        name="TANK",
        bg=rgb("#202713"), deep=rgb("#0D1108"),
        primary=rgb("#8A9A5B"), secondary=rgb("#C8D46A"),
        accent=rgb("#4E5A2E"), ink=rgb("#F1F4DC"),
    ),
}


def name_font(width: int) -> ImageFont.FreeTypeFont:
    """Board name font at ~28 px final (the strip is 205 px wide)."""
    return ImageFont.truetype(FONT_PATH, max(12, int(0.135 * width)))


def small_font(width: int) -> ImageFont.FreeTypeFont:
    return ImageFont.truetype(FONT_PATH, max(8, int(0.075 * width)))


# --------------------------------------------------------------------------- motifs
def motif_standard(d, w, h, p, rng):
    cx = 0.5
    # Sun disc behind the peaks.
    r = 0.20
    circle(d, w, h, cx, 0.47, r, mix(p["primary"], p["bg"], 0.55))
    circle(d, w, h, cx, 0.47, r * 0.82, mix(p["primary"], p["bg"], 0.35))
    # Framing ridges.
    poly(d, w, h, [(0.00, 0.63), (0.18, 0.40), (0.36, 0.63)], mix(p["accent"], p["bg"], 0.55))
    poly(d, w, h, [(0.64, 0.63), (0.82, 0.38), (1.00, 0.63)], mix(p["accent"], p["bg"], 0.45))
    # Foreground peaks.
    poly(d, w, h, [(0.06, 0.66), (0.31, 0.34), (0.56, 0.66)], p["primary"])
    poly(d, w, h, [(0.44, 0.66), (0.69, 0.29), (0.94, 0.66)], p["secondary"])
    poly(d, w, h, [(0.28, 0.66), (0.50, 0.44), (0.72, 0.66)], mix(p["primary"], p["ink"], 0.30))
    # Snow caps.
    poly(d, w, h, [(0.31, 0.34), (0.24, 0.44), (0.31, 0.42), (0.38, 0.44)], p["ink"])
    poly(d, w, h, [(0.69, 0.29), (0.61, 0.41), (0.69, 0.38), (0.77, 0.41)], p["ink"])
    # Carve line.
    line(d, w, h, [(0.02, 0.64), (0.22, 0.58), (0.44, 0.62), (0.66, 0.56), (0.98, 0.60)],
         p["ink"], 0.018 * w)
    # Snow.
    for _ in range(16):
        x, y = rng.uniform(0.06, 0.94), rng.uniform(0.28, 0.62)
        circle(d, w, h, x, y, rng.uniform(0.006, 0.014), p["ink"])
    # Speed chevrons at the tips.
    for y0 in (0.22, 0.78):
        for k in range(3):
            line(d, w, h, [(0.08 + k * 0.10, y0 + 0.03), (0.18 + k * 0.10, y0 - 0.01)],
                 p["secondary"], 0.014 * w)


def motif_iceblade(d, w, h, p, rng):
    # Big faceted crystal.
    body = [(0.50, 0.29), (0.68, 0.45), (0.62, 0.67), (0.38, 0.70), (0.32, 0.45)]
    poly(d, w, h, body, mix(p["primary"], p["bg"], 0.30))
    poly(d, w, h, [(0.50, 0.29), (0.68, 0.45), (0.50, 0.48), (0.32, 0.45)], p["primary"])
    poly(d, w, h, [(0.32, 0.45), (0.50, 0.48), (0.38, 0.70)], p["secondary"])
    poly(d, w, h, [(0.68, 0.45), (0.50, 0.48), (0.62, 0.67)], mix(p["secondary"], p["ink"], 0.35))
    poly(d, w, h, [(0.50, 0.48), (0.62, 0.67), (0.38, 0.70)], mix(p["primary"], p["ink"], 0.55))
    # Edge highlights.
    line(d, w, h, body + [body[0]], p["ink"], 0.012 * w)
    # Satellite shards.
    for cx, cy, s in ((0.22, 0.38, 0.05), (0.78, 0.58, 0.055), (0.24, 0.58, 0.04), (0.72, 0.34, 0.035)):
        poly(d, w, h, [(cx, cy - s), (cx + s * 0.55, cy), (cx, cy + s), (cx - s * 0.55, cy)],
             mix(p["primary"], p["bg"], 0.15))
        line(d, w, h, [(cx, cy - s), (cx, cy + s)], p["ink"], 0.006 * w)
    # Cold streaks.
    for y0 in (0.24, 0.74):
        for k in range(4):
            line(d, w, h, [(0.05 + k * 0.27, y0 + 0.04), (0.2 + k * 0.27, y0 - 0.02)],
                 mix(p["secondary"], p["ink"], 0.35), 0.007 * w)
    for _ in range(14):
        circle(d, w, h, rng.uniform(0.08, 0.92), rng.uniform(0.28, 0.72),
               rng.uniform(0.004, 0.010), p["ink"])


def motif_rocket(d, w, h, p, rng):
    # Target ring.
    circle(d, w, h, 0.5, 0.48, 0.30, None, outline=mix(p["primary"], p["bg"], 0.55), width=max(2, int(0.02 * w)))
    circle(d, w, h, 0.5, 0.48, 0.24, None, outline=mix(p["secondary"], p["bg"], 0.55), width=max(2, int(0.012 * w)))
    # Flame.
    poly(d, w, h, [(0.42, 0.62), (0.58, 0.62), (0.50, 0.78)], p["primary"])
    poly(d, w, h, [(0.45, 0.62), (0.55, 0.62), (0.50, 0.73)], p["secondary"])
    poly(d, w, h, [(0.47, 0.62), (0.53, 0.62), (0.50, 0.69)], p["ink"])
    # Fins.
    poly(d, w, h, [(0.42, 0.50), (0.30, 0.64), (0.42, 0.61)], p["secondary"])
    poly(d, w, h, [(0.58, 0.50), (0.70, 0.64), (0.58, 0.61)], p["secondary"])
    # Body and nose.
    poly(d, w, h, [(0.42, 0.60), (0.42, 0.43), (0.50, 0.28), (0.58, 0.43), (0.58, 0.60)], p["ink"])
    poly(d, w, h, [(0.42, 0.43), (0.50, 0.28), (0.58, 0.43)], p["primary"])
    circle(d, w, h, 0.50, 0.45, 0.045, p["accent"])
    circle(d, w, h, 0.50, 0.45, 0.032, mix(p["primary"], p["bg"], 0.35))
    # Speed lines.
    for y0 in (0.22, 0.74):
        for k in range(4):
            line(d, w, h, [(0.06 + k * 0.28, y0 + 0.05), (0.20 + k * 0.28, y0 - 0.01)],
                 p["secondary"], 0.013 * w)
    for _ in range(10):
        circle(d, w, h, rng.uniform(0.08, 0.92), rng.uniform(0.28, 0.68),
               rng.uniform(0.004, 0.010), p["accent"])


def motif_spindeck(d, w, h, p, rng):
    # Concentric vortex arcs.
    for i, (rx, ry, col, start) in enumerate((
        (0.34, 0.20, mix(p["primary"], p["bg"], 0.55), 200),
        (0.27, 0.155, p["primary"], 20),
        (0.20, 0.115, p["secondary"], 160),
        (0.13, 0.075, p["ink"], 300),
    )):
        box = [(0.5 - rx) * w, (0.5 - ry) * h, (0.5 + rx) * w, (0.5 + ry) * h]
        d.arc(box, start=start, end=start + 260, fill=col, width=max(2, int(0.018 * w)))
    # Spiral.
    pts = []
    for k in range(90):
        t = k / 89 * 4.6 * math.pi
        r = 0.010 + 0.0105 * t / math.pi
        pts.append((0.5 + r * math.cos(t), 0.5 + r * 0.58 * math.sin(t)))
    line(d, w, h, pts, p["ink"], 0.010 * w)
    # Stars.
    for _ in range(9):
        x, y = rng.uniform(0.08, 0.92), rng.uniform(0.26, 0.74)
        s = rng.uniform(0.010, 0.022)
        line(d, w, h, [(x - s, y), (x + s, y)], p["ink"], 0.006 * w)
        line(d, w, h, [(x, y - s), (x, y + s)], p["ink"], 0.006 * w)
    # Swirl bands at the tips.
    for y0 in (0.22, 0.78):
        pts = [(0.02 + k * 0.08, y0 + 0.035 * math.sin(k * 1.7)) for k in range(13)]
        line(d, w, h, pts, p["secondary"], 0.011 * w)


def motif_tank(d, w, h, p, rng):
    # Shield.
    shield = [(0.30, 0.36), (0.70, 0.36), (0.77, 0.47), (0.70, 0.62), (0.50, 0.71), (0.30, 0.62), (0.23, 0.47)]
    poly(d, w, h, shield, mix(p["primary"], p["bg"], 0.25))
    line(d, w, h, shield + [shield[0]], p["ink"], 0.012 * w)
    inner = [(0.34, 0.40), (0.66, 0.40), (0.72, 0.48), (0.66, 0.59), (0.50, 0.66), (0.34, 0.59), (0.28, 0.48)]
    line(d, w, h, inner + [inner[0]], p["secondary"], 0.007 * w)
    # Rivets.
    for x, y in ((0.31, 0.38), (0.69, 0.38), (0.31, 0.60), (0.69, 0.60), (0.50, 0.68)):
        circle(d, w, h, x, y, 0.018, p["secondary"])
        circle(d, w, h, x, y, 0.008, p["deep"])
    # Centre chevron.
    poly(d, w, h, [(0.38, 0.46), (0.50, 0.38), (0.62, 0.46), (0.56, 0.46), (0.50, 0.42), (0.44, 0.46)], p["ink"])
    poly(d, w, h, [(0.38, 0.55), (0.50, 0.47), (0.62, 0.55), (0.56, 0.55), (0.50, 0.51), (0.44, 0.55)], p["secondary"])
    # Hazard bands.
    for y0 in (0.205, 0.765):
        d.rectangle([0, (y0 - 0.020) * h, w, (y0 + 0.020) * h], fill=p["accent"])
        step = 0.10
        x = -0.2
        while x < 1.2:
            line(d, w, h, [(x, y0 + 0.020), (x + step, y0 - 0.020)], p["deep"], 0.012 * w)
            x += step * 1.6
    # Plate seams.
    for x in (0.20, 0.80):
        line(d, w, h, [(x, 0.30), (x, 0.70)], mix(p["primary"], p["deep"], 0.45), 0.006 * w)


MOTIFS = {
    "standard": motif_standard,
    "iceblade": motif_iceblade,
    "rocket": motif_rocket,
    "spindeck": motif_spindeck,
    "tank": motif_tank,
}


# --------------------------------------------------------------------------- strips
def draw_top(board_id: str, p) -> Image.Image:
    w, h = TOP_W * SS, ATLAS * SS
    rng = random.Random(f"top-{board_id}")
    img = vgrad(w, h, darken(p["bg"], 0.25), p["bg"])

    # Broad diagonal bands, like a printed base layer.
    band = mix(p["bg"], p["primary"], 0.07)
    for k in range(-2, 6):
        x0 = (k * 0.22) * w
        poly(d=ImageDraw.Draw(img), w=w, h=h,
             pts=[(x0 / w, 0.0), ((x0 + 0.10 * w) / w, 0.0),
                  ((x0 + 0.10 * w - 0.24 * w) / w, 1.0), ((x0 - 0.24 * w) / w, 1.0)],
             fill=band)

    # Side pinstripes; they become the deck's rail accent.
    d = ImageDraw.Draw(img)
    for x in (0.030, 0.970):
        d.rectangle([x * w - 0.006 * w, 0.0, x * w + 0.006 * w, h], fill=p["primary"])
    for x in (0.055, 0.945):
        d.rectangle([x * w - 0.002 * w, 0.0, x * w + 0.002 * w, h], fill=mix(p["primary"], p["ink"], 0.45))

    # Hero motif in the middle of the deck.
    motif = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    md = ImageDraw.Draw(motif)
    MOTIFS[board_id](md, w, h, p, rng)
    img.paste(motif, (0, 0), motif)

    # Board name at the tail (reads from the tail) and the nose (turned to read from the front).
    font = name_font(w)
    tracking = 0.008 * w
    paste_text(img, p["name"], font, p["ink"], w / 2, 0.075 * h, tracking, rotate=180)
    paste_text(img, p["name"], font, p["ink"], w / 2, 0.925 * h, tracking)

    # A fine centre seam.
    d.rectangle([0.497 * w, 0.0, 0.503 * w, h], fill=mix(p["bg"], p["primary"], 0.18))
    return grain(img, rng, 0.045).resize((TOP_W, ATLAS), Image.LANCZOS)


def draw_base(board_id: str, p) -> Image.Image:
    w, h = BASE_W * SS, ATLAS * SS
    rng = random.Random(f"base-{board_id}")
    img = vgrad(w, h, p["deep"], darken(p["bg"], 0.45))

    # Diagonal ribbing.
    d = ImageDraw.Draw(img)
    rib = mix(p["bg"], p["primary"], 0.10)
    for k in range(-3, 7):
        x0 = k * 0.17 * w
        d.polygon([(x0, h), (x0 + 0.05 * w, h), (x0 + 0.20 * w, 0), (x0 + 0.15 * w, 0)], fill=rib)

    # Big centre name.
    font = name_font(w)
    paste_text(img, p["name"], font, mix(p["primary"], p["ink"], 0.45), w / 2, 0.50 * h, 0.010 * w)

    # Ring behind the name.
    box = [0.08 * w, 0.40 * h, 0.92 * w, 0.60 * h]
    d.arc(box, start=200, end=340, fill=mix(p["primary"], p["deep"], 0.35), width=max(2, int(0.02 * w)))
    d.arc(box, start=20, end=160, fill=mix(p["primary"], p["deep"], 0.35), width=max(2, int(0.02 * w)))

    small = small_font(w)
    paste_text(img, "SNOWBOUND", small, mix(p["primary"], p["ink"], 0.30), w / 2, 0.085 * h, 0.006 * w, rotate=180)
    paste_text(img, "SNOWBOUND", small, mix(p["primary"], p["ink"], 0.30), w / 2, 0.915 * h, 0.006 * w)

    for x in (0.035, 0.965):
        d.rectangle([x * w - 0.004 * w, 0.0, x * w + 0.004 * w, h], fill=p["accent"])
    return grain(img, rng, 0.035).resize((BASE_W, ATLAS), Image.LANCZOS)


def draw_edge(p) -> Image.Image:
    w, h = EDGE_W * SS, ATLAS * SS
    img = Image.new("RGB", (w, h))
    px = img.load()
    stops = [
        (0.00, darken(p["primary"], 0.78)),
        (0.28, darken(p["primary"], 0.30)),
        (0.50, lighten(p["primary"], 0.55)),
        (0.62, p["primary"]),
        (0.82, darken(p["primary"], 0.45)),
        (1.00, darken(p["primary"], 0.80)),
    ]
    for x in range(w):
        t = x / max(1, w - 1)
        for k in range(len(stops) - 1):
            if stops[k][0] <= t <= stops[k + 1][0]:
                u = (t - stops[k][0]) / max(1e-6, stops[k + 1][0] - stops[k][0])
                c = mix(stops[k][1], stops[k + 1][1], u)
                break
        else:
            c = stops[-1][1]
        for y in range(h):
            px[x, y] = c
    d = ImageDraw.Draw(img)
    # Rail ticks every 64 px (final) along the length.
    for y in range(0, h, 64 * SS):
        d.rectangle([0, y, w, y + SS], fill=darken(p["primary"], 0.65))
    # Fine highlight down the crown.
    d.rectangle([int(0.50 * w), 0, int(0.50 * w) + SS, h], fill=lighten(p["primary"], 0.75))
    return img.resize((EDGE_W, ATLAS), Image.LANCZOS)


# --------------------------------------------------------------------------- atlas
def build(board_id: str, p) -> Image.Image:
    atlas = Image.new("RGB", (ATLAS, ATLAS), ATLAS_PAD)
    atlas.paste(draw_top(board_id, p), (0, 0))
    atlas.paste(draw_base(board_id, p), (TOP_W, 0))
    atlas.paste(draw_edge(p), (EDGE_X, 0))
    return atlas


def meta_text(board_id: str) -> str:
    guid = uuid.uuid5(uuid.NAMESPACE_URL, f"snowbound/board/{board_id}").hex
    return f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 12
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 1024
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 4
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 0
  spriteTessellationDetail: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 3
    buildTarget: Standalone
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 3
    buildTarget: Server
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def folder_meta(guid_text: str) -> str:
    return f"""fileFormatVersion: 2
guid: {guid_text}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def write_folder_metas():
    for rel in ("Assets/Resources/Textures", "Assets/Resources/Textures/Boards"):
        path = os.path.join(ROOT, rel + ".meta")
        if os.path.exists(path):
            continue
        guid = uuid.uuid5(uuid.NAMESPACE_URL, f"snowbound/{rel}").hex
        with open(path, "w", encoding="utf-8") as f:
            f.write(folder_meta(guid))


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    write_folder_metas()
    tops = []
    for board_id, p in PALETTES.items():
        atlas = build(board_id, p)
        out = os.path.join(OUT_DIR, f"{board_id}_atlas.png")
        atlas.save(out, optimize=True)
        with open(out + ".meta", "w", encoding="utf-8") as f:
            f.write(meta_text(board_id))
        tops.append(draw_top(board_id, p))
        print(f"[BOARDS] {board_id}: {out}")
    # Contact sheet of the deck tops (ignored by git, like the font preview).
    gap = 8
    sheet = Image.new("RGB", (TOP_W * len(tops) + gap * (len(tops) - 1), ATLAS), ATLAS_PAD)
    for i, top in enumerate(tops):
        sheet.paste(top, (i * (TOP_W + gap), 0))
    sheet.save(os.path.join(PREVIEW_DIR, "sheet.png"))
    print(f"[BOARDS] preview: {os.path.join(PREVIEW_DIR, 'sheet.png')}")


if __name__ == "__main__":
    main()
