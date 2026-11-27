#!/usr/bin/env python3
"""Build the Snowbound Display typeface from its glyph skeleton.

The face is a chiselled, all-caps display font: thick single-line strokes on a 5x7 grid, cut
with flat/bevelled joins, and lightly italicised. Lowercase codepoints map to the same caps.

Requires Python 3.10+ and:
    pip install fonttools skia-pathops pillow

Run from the repo root:
    python3 scripts/font/build_display_font.py

Writes Assets/Resources/Fonts/SnowboundDisplay.ttf and a preview sheet under Builds/Preview/Font/.
"""
from __future__ import annotations

import math
import os
import sys

import pathops
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

CAP = 700.0
STROKE = 105.0
SHEAR = 55.0
GAP = 100.0
SPACE = 340.0
MITER_LIMIT = 1.5  # square joins stay sharp; acute apexes bevel instead of overshooting the cap.

# Coordinates on a 0..5 x 0..7 grid (baseline at 0, cap at 7). Each glyph is a list of polylines;
# a polyline is closed when its first and last point match.
G = {
    "A": [[(0, 0), (2.5, 7), (5, 0)], [(1.0, 2.2), (4.0, 2.2)]],
    "B": [[(0, 0), (0, 7), (3.2, 7), (4.4, 6.2), (4.4, 4.3), (3.2, 3.5), (0, 3.5)],
          [(0, 3.5), (3.4, 3.5), (4.7, 2.6), (4.7, 0.9), (3.4, 0), (0, 0)]],
    "C": [[(4.7, 6.2), (3.5, 7), (1.2, 7), (0, 5.8), (0, 1.2), (1.2, 0), (3.5, 0), (4.7, 0.8)]],
    "D": [[(0, 0), (0, 7), (3.0, 7), (4.5, 5.8), (5, 4.0), (5, 3.0), (4.5, 1.2), (3.0, 0), (0, 0)]],
    "E": [[(0, 0), (0, 7), (5, 7)], [(0, 3.5), (4.2, 3.5)], [(0, 0), (5, 0)]],
    "F": [[(0, 0), (0, 7), (5, 7)], [(0, 3.5), (4.2, 3.5)]],
    "G": [[(4.7, 6.2), (3.5, 7), (1.2, 7), (0, 5.8), (0, 1.2), (1.2, 0), (3.5, 0), (4.7, 0.8),
           (4.7, 3.5), (2.7, 3.5)]],
    "H": [[(0, 0), (0, 7)], [(5, 0), (5, 7)], [(0, 3.5), (5, 3.5)]],
    "I": [[(1, 7), (4, 7)], [(1, 0), (4, 0)], [(2.5, 0), (2.5, 7)]],
    "J": [[(2, 7), (5, 7)], [(4, 7), (4, 1.5), (3, 0), (1.5, 0), (0.5, 1.2)]],
    "K": [[(0, 0), (0, 7)], [(5, 7), (0, 3.0)], [(1.5, 4.2), (5, 0)]],
    "L": [[(0, 7), (0, 0), (5, 0)]],
    "M": [[(0, 0), (0, 7), (2.5, 3.2), (5, 7), (5, 0)]],
    "N": [[(0, 0), (0, 7), (5, 0), (5, 7)]],
    "O": [[(1.2, 7), (3.8, 7), (5, 5.8), (5, 1.2), (3.8, 0), (1.2, 0), (0, 1.2), (0, 5.8), (1.2, 7)]],
    "P": [[(0, 0), (0, 7), (3.4, 7), (4.7, 6.2), (4.7, 4.0), (3.4, 3.3), (0, 3.3)]],
    "Q": [[(1.2, 7), (3.8, 7), (5, 5.8), (5, 1.2), (3.8, 0), (1.2, 0), (0, 1.2), (0, 5.8), (1.2, 7)],
          [(3.2, 1.6), (5.1, -0.4)]],
    "R": [[(0, 0), (0, 7), (3.4, 7), (4.7, 6.2), (4.7, 4.0), (3.4, 3.3), (0, 3.3)],
          [(2.6, 3.3), (5, 0)]],
    "S": [[(4.7, 6.2), (3.5, 7), (1.2, 7), (0, 5.8), (0, 4.5), (1.2, 3.7), (3.8, 3.3), (5, 2.5),
           (5, 1.2), (3.8, 0), (1.2, 0), (0, 0.8)]],
    "T": [[(0, 7), (5, 7)], [(2.5, 7), (2.5, 0)]],
    "U": [[(0, 7), (0, 1.2), (1.2, 0), (3.8, 0), (5, 1.2), (5, 7)]],
    "V": [[(0, 7), (2.5, 0), (5, 7)]],
    "W": [[(0, 7), (1.2, 0), (2.5, 3.5), (3.8, 0), (5, 7)]],
    "X": [[(0, 0), (5, 7)], [(5, 0), (0, 7)]],
    "Y": [[(0, 7), (2.5, 3.8), (5, 7)], [(2.5, 3.8), (2.5, 0)]],
    "Z": [[(0, 7), (5, 7), (0, 0), (5, 0)]],
    "0": [[(1.2, 7), (3.8, 7), (5, 5.8), (5, 1.2), (3.8, 0), (1.2, 0), (0, 1.2), (0, 5.8), (1.2, 7)]],
    "1": [[(1.5, 6), (2.5, 7), (2.5, 0)], [(1.2, 0), (4, 0)]],
    "2": [[(0.5, 6), (1.5, 7), (3.5, 7), (4.7, 5.8), (4.7, 4.5), (3.5, 3.6), (0.5, 0), (5, 0)]],
    "3": [[(0.7, 6.2), (1.7, 7), (3.5, 7), (4.7, 5.8), (4.7, 4.6), (3.7, 3.7), (2.5, 3.7)],
          [(3.7, 3.3), (4.7, 2.4), (4.7, 1.1), (3.5, 0), (1.7, 0), (0.7, 0.8)]],
    "4": [[(3.8, 0), (3.8, 7), (0.5, 2.5), (5, 2.5)]],
    "5": [[(4.8, 7), (1, 7), (0.8, 3.8), (2.8, 4.2), (4.7, 3.2), (4.7, 1.2), (3.5, 0), (1.7, 0),
           (0.7, 0.8)]],
    "6": [[(4.5, 6.2), (3.4, 7), (1.7, 7), (0.5, 5.8), (0.5, 1.2), (1.7, 0), (3.4, 0), (4.7, 1.2),
           (4.7, 2.7), (3.4, 3.7), (1.7, 3.7), (0.5, 2.7)]],
    "7": [[(0, 7), (5, 7), (2, 0)]],
    "8": [[(1.5, 7), (3.5, 7), (4.5, 6.2), (4.5, 4.5), (3.5, 3.7), (1.5, 3.7), (0.5, 4.5), (0.5, 6.2),
           (1.5, 7)],
          [(1.1, 3.7), (3.9, 3.7), (4.9, 2.7), (4.9, 1.0), (3.8, 0), (1.2, 0), (0.1, 1.0), (0.1, 2.7),
           (1.1, 3.7)]],
    "9": [[(0.5, 0.8), (1.6, 0), (3.3, 0), (4.5, 1.2), (4.5, 5.8), (3.3, 7), (1.6, 7), (0.3, 5.8),
           (0.3, 4.3), (1.6, 3.3), (3.3, 3.3), (4.5, 4.3)]],
    " ": [],
    ".": [[(2.5, 0.1), (2.5, 0.9)]],
    ",": [[(2.5, 0.8), (2.5, 0.0), (1.8, -0.6)]],
    ":": [[(2.5, 0.6), (2.5, 1.4)], [(2.5, 3.6), (2.5, 4.4)]],
    ";": [[(2.5, 3.6), (2.5, 4.4)], [(2.5, 0.8), (2.5, 0.0), (1.8, -0.6)]],
    "!": [[(2.5, 7), (2.5, 2.2)], [(2.5, 0.1), (2.5, 0.9)]],
    "?": [[(0.8, 6), (1.8, 7), (3.5, 7), (4.5, 6), (4.5, 4.8), (2.5, 3.5), (2.5, 2.3)],
          [(2.5, 0.1), (2.5, 0.9)]],
    "'": [[(2.5, 7), (2.5, 5.8)]],
    '"': [[(2.0, 7), (2.0, 5.8)], [(3.5, 7), (3.5, 5.8)]],
    "-": [[(0.8, 3.5), (4.2, 3.5)]],
    "+": [[(2.5, 1.2), (2.5, 5.8)], [(0.4, 3.5), (4.6, 3.5)]],
    "/": [[(0, 0), (5, 7)]],
    "\\": [[(0, 7), (5, 0)]],
    "=": [[(0.5, 2.5), (4.5, 2.5)], [(0.5, 4.5), (4.5, 4.5)]],
    "(": [[(4, 7), (2, 6), (1, 4), (1, 3), (2, 1), (4, 0)]],
    ")": [[(1, 7), (3, 6), (4, 4), (4, 3), (3, 1), (1, 0)]],
    "[": [[(4, 7), (2, 7), (2, 0), (4, 0)]],
    "]": [[(1, 7), (3, 7), (3, 0), (1, 0)]],
    "{": [[(4, 7), (3, 7), (2, 6), (2, 4), (1, 3.5), (2, 3), (2, 1), (3, 0), (4, 0)]],
    "}": [[(1, 7), (2, 7), (3, 6), (3, 4), (4, 3.5), (3, 3), (3, 1), (2, 0), (1, 0)]],
    "<": [[(4, 6.5), (1, 3.5), (4, 0.5)]],
    ">": [[(1, 6.5), (4, 3.5), (1, 0.5)]],
    "_": [[(0, 0), (5, 0)]],
    "*": [[(0.5, 1.2), (4.5, 5.8)], [(0.5, 5.8), (4.5, 1.2)], [(2.5, 0.5), (2.5, 6.5)]],
    "%": [[(0.5, 0), (4.5, 7)], [(0.8, 5.0), (0.8, 6.0)], [(2.0, 5.0), (2.0, 6.0)],
          [(0.8, 6.0), (2.0, 6.0)], [(0.8, 5.0), (2.0, 5.0)], [(3.0, 1.0), (3.0, 2.0)],
          [(4.2, 1.0), (4.2, 2.0)], [(3.0, 2.0), (4.2, 2.0)], [(3.0, 1.0), (4.2, 1.0)]],
    "#": [[(1.2, 0), (1.2, 7)], [(3.8, 0), (3.8, 7)], [(0.3, 2.5), (4.7, 2.5)], [(0.3, 4.5), (4.7, 4.5)]],
    "&": [[(4.8, 0), (1.5, 4.0), (1.5, 5.5), (2.5, 7), (3.5, 7), (4.5, 5.8), (4.5, 4.5), (3.5, 3.5),
           (1.5, 2.0), (0.5, 1.0), (0.5, 0), (4.5, 0)]],
    "@": [[(4.7, 1.0), (3.5, 0), (1.2, 0), (0, 1.2), (0, 5.8), (1.2, 7), (3.5, 7), (4.7, 5.8),
           (4.7, 2.2), (3.0, 2.2), (3.0, 4.8), (1.5, 4.8), (1.5, 2.2), (3.0, 2.2)]],
    "^": [[(0.5, 5.5), (2.5, 7), (4.5, 5.5)]],
    "|": [[(2.5, 0), (2.5, 7)]],
    "~": [[(0.3, 3.2), (1.3, 4.2), (2.3, 3.2), (3.3, 4.2), (4.3, 3.2)]],
    "$": [[(4.5, 6), (3.2, 7), (1.8, 7), (0.5, 6), (0.5, 4.5), (1.8, 3.7), (3.2, 3.3), (4.5, 2.5),
           (4.5, 1), (3.2, 0), (1.8, 0), (0.5, 1)], [(2.5, -0.3), (2.5, 7.3)]],
    "`": [[(2.0, 7), (2.5, 6.0)]],
    "°": [[(1.5, 7), (3.5, 7), (4.2, 6.3), (3.5, 5.5), (1.5, 5.5), (0.8, 6.3), (1.5, 7)]],
    "×": [[(0, 0.7), (5, 6.3)], [(0, 6.3), (5, 0.7)]],
}

NAMES = {c: c for c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ"}
NAMES.update({
    "0": "zero", "1": "one", "2": "two", "3": "three", "4": "four", "5": "five", "6": "six",
    "7": "seven", "8": "eight", "9": "nine", " ": "space", ".": "period", ",": "comma",
    ":": "colon", ";": "semicolon", "!": "exclam", "?": "question", "'": "quotesingle",
    '"': "quotedbl", "-": "hyphen", "+": "plus", "/": "slash", "\\": "backslash", "=": "equal",
    "(": "parenleft", ")": "parenright", "[": "bracketleft", "]": "bracketright", "{": "braceleft",
    "}": "braceright", "<": "less", ">": "greater", "_": "underscore", "*": "asterisk",
    "%": "percent", "#": "numbersign", "&": "ampersand", "@": "at", "^": "asciicircum", "|": "bar",
    "~": "asciitilde", "$": "dollar", "`": "grave", "°": "degree", "×": "multiply",
})


def _draw_polyline(path: pathops.Path, pts, closed: bool) -> None:
    path.moveTo(pts[0][0] * 100, pts[0][1] * 100)
    for x, y in pts[1:]:
        path.lineTo(x * 100, y * 100)
    if closed:
        path.close()


def _extract_loops(ch: str):
    strokes = []
    for poly in G[ch]:
        path = pathops.Path()
        _draw_polyline(path, poly, closed=len(poly) > 2 and poly[0] == poly[-1])
        strokes.append(path)
    if not strokes:
        return []

    stroked = []
    for path in strokes:
        out = pathops.Path()
        path.draw(out.getPen())
        out.stroke(STROKE, pathops.LineCap.BUTT_CAP, pathops.LineJoin.MITER_JOIN, MITER_LIMIT)
        stroked.append(out)
    union = pathops.Path()
    pathops.union(stroked, union.getPen())
    union.simplify()

    loops = []
    for contour in list(union.contours):
        pts = []
        for verb, args in contour.segments:
            if verb == "moveTo":
                pts = [args[0]]
            elif verb == "lineTo":
                pts.append(args[0])
            elif verb != "closePath":
                raise ValueError((verb, args))
        cleaned = []
        for point in pts:
            if not cleaned or abs(point[0] - cleaned[-1][0]) > 1e-4 or abs(point[1] - cleaned[-1][1]) > 1e-4:
                cleaned.append(point)
        if len(cleaned) > 1 and abs(cleaned[0][0] - cleaned[-1][0]) < 1e-4 and abs(cleaned[0][1] - cleaned[-1][1]) < 1e-4:
            cleaned.pop()
        if len(cleaned) >= 3:
            loops.append(cleaned)
    return loops


def _shear(loops):
    return [[(x + y / CAP * SHEAR, y) for x, y in loop] for loop in loops]


def _outline(ch: str):
    loops = _shear(_extract_loops(ch))
    if not loops:
        return None, SPACE if ch == " " else 300.0
    xs = [x for loop in loops for x, _ in loop]
    min_x, max_x = min(xs), max(xs)
    shifted = [[(round(x - min_x), round(y)) for x, y in loop] for loop in loops]
    return shifted, max_x - min_x + GAP


def _build_ttf(path: str) -> None:
    order = [".notdef"] + [NAMES[ch] for ch in G]
    fb = FontBuilder(1000, isTTF=True)
    fb.setupGlyphOrder(order)
    cmap = {ord(ch): NAMES[ch] for ch in G}
    for c in "abcdefghijklmnopqrstuvwxyz":
        cmap[ord(c)] = NAMES[c.upper()]
    cmap.update({
        0x00A0: "space", 0x2018: "quotesingle", 0x2019: "quotesingle",
        0x201C: "quotedbl", 0x201D: "quotedbl", 0x2013: "hyphen", 0x2014: "hyphen",
        0x00D7: "multiply",
    })
    fb.setupCharacterMap(cmap)

    glyphs, metrics = {}, {}
    pen = TTGlyphPen(None)
    pen.moveTo((40, 0)); pen.lineTo((40, 700)); pen.lineTo((460, 700)); pen.lineTo((460, 0)); pen.closePath()
    pen.moveTo((90, 50)); pen.lineTo((410, 50)); pen.lineTo((410, 650)); pen.lineTo((90, 650)); pen.closePath()
    glyphs[".notdef"] = pen.glyph()
    metrics[".notdef"] = (500, 40)

    for ch in G:
        loops, advance = _outline(ch)
        pen = TTGlyphPen(None)
        for loop in loops or ():
            pen.moveTo(loop[0])
            for point in loop[1:]:
                pen.lineTo(point)
            pen.closePath()
        glyphs[NAMES[ch]] = pen.glyph()
        metrics[NAMES[ch]] = (advance, 0)

    fb.setupGlyf(glyphs)
    fb.setupHorizontalMetrics(metrics)
    fb.setupHorizontalHeader(ascent=900, descent=-300)
    fb.setupNameTable({
        "familyName": "Snowbound Display",
        "styleName": "Bold",
        "uniqueFontIdentifier": "Snowbound Display Bold; 1.000",
        "fullName": "Snowbound Display Bold",
        "psName": "SnowboundDisplay-Bold",
        "version": "Version 1.000",
    })
    fb.setupOS2(sTypoAscender=800, sTypoDescender=-200, sTypoLineGap=0, usWinAscent=900,
                usWinDescent=300, usWeightClass=700, usWidthClass=5, fsSelection=0x20,
                achVendID="SNWB")
    fb.setupPost(keepGlyphNames=True)
    fb.setupMaxp()
    fb.font["head"].macStyle = 1
    os.makedirs(os.path.dirname(path), exist_ok=True)
    fb.save(path)


def _preview(path: str, preview_path: str) -> None:
    from PIL import Image, ImageDraw, ImageFont

    big = ImageFont.truetype(path, 64)
    small = ImageFont.truetype(path, 28)
    width, height = 1400, 1200
    image = Image.new("RGB", (width, height), (10, 14, 26))
    draw = ImageDraw.Draw(image)
    draw.text((40, 30), "SNOWBOUND DISPLAY", font=big, fill=(255, 140, 40))
    draw.text((40, 115), "ABCDEFGHIJKLMNOPQRSTUVWXYZ 0123456789 .,:;!?'\"-+/=()[]{}<>_*%#&@^|~$`°×",
              font=small, fill=(220, 235, 255))
    x, y = 40, 190
    for ch in G:
        draw.text((x, y), ch, font=big, fill=(255, 255, 255))
        x += 90
        if x > width - 100:
            x, y = 40, y + 78
    y = 650
    for size in (16, 22, 30, 54, 96):
        font = ImageFont.truetype(path, size)
        draw.text((40, y), f"{size}px  TRICK: METHOD +12,000  x2.5  IGNITE", font=font, fill=(255, 255, 255))
        y += max(40, size + 20)
    draw.text((40, 1010), "KAITO  MIRA  JAX  SORA  ROOK  NOVA  |  1ST / 6  +1.4 / -0.8  KM/H",
              font=small, fill=(120, 220, 255))
    os.makedirs(os.path.dirname(preview_path), exist_ok=True)
    image.save(preview_path)


def main() -> None:
    root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    ttf = os.path.join(root, "Assets", "Resources", "Fonts", "SnowboundDisplay.ttf")
    preview = os.path.join(root, "Builds", "Preview", "Font", "sheet.png")
    _build_ttf(ttf)
    _preview(ttf, preview)
    print(f"wrote {ttf}")
    print(f"wrote {preview}")


if __name__ == "__main__":
    main()
