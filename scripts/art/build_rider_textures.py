#!/usr/bin/env python3
"""Build the rider outfit textures.

Six 512x512 neutral, tileable textures under Assets/Resources/Textures/Riders. The materials tint them with the
outfit's per-part _BaseColor, so one texture set serves every rider and scheme:

    jacket_puffer   quilted puffer jacket (Team)
    jacket_shell    smooth shell with diagonal panels (Neon)
    jacket_metal    brushed metal with seams (Gold)
    pants_weave     ripstop/twill trousers
    helmet_brushed  brushed helmet with seams and vents
    scarf_knit      ribbed knit for the scarf accessory

Runs procedurally with Pillow (D7.1); the script is the regeneration path for the committed PNGs.

    python3 -m pip install pillow
    python3 scripts/art/build_rider_textures.py

Writes a contact sheet to Builds/Preview/Riders/sheet.png (git-ignored).
"""
from __future__ import annotations

import math
import os
import random
import uuid

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
FONT_PATH = os.path.join(ROOT, "Assets/Resources/Fonts/SnowboundDisplay.ttf")
OUT_DIR = os.path.join(ROOT, "Assets/Resources/Textures/Riders")
PREVIEW_DIR = os.path.join(ROOT, "Builds/Preview/Riders")
SIZE = 512
ATLAS_PAD = (7, 8, 11)


def base(color) -> Image.Image:
    return Image.new("RGB", (SIZE, SIZE), color)


def grain(img: Image.Image, rng: random.Random, amount: float = 0.025) -> Image.Image:
    w, h = img.size
    nw, nh = max(1, w // 6), max(1, h // 6)
    n = Image.new("L", (nw, nh))
    n.putdata([max(0, min(255, int(128 + rng.gauss(0, 16)))) for _ in range(nw * nh)])
    n = n.resize((w, h), Image.NEAREST).convert("RGB")
    return Image.blend(img, n, amount)


def jacket_puffer() -> Image.Image:
    img = base((234, 234, 238))
    d = ImageDraw.Draw(img)
    for y in range(0, SIZE, 64):
        d.rectangle([0, y, SIZE, y + 3], fill=(168, 168, 176))
        d.rectangle([0, y + 3, SIZE, y + 7], fill=(250, 250, 255))
    for x in range(0, SIZE, 128):
        d.line([(x, 0), (x, SIZE)], fill=(192, 192, 200), width=2)
    for y in range(32, SIZE, 64):
        for x in range(16, SIZE, 32):
            d.line([(x, y), (x + 14, y)], fill=(208, 208, 216), width=1)
    return grain(img, random.Random("jacket_puffer"), 0.030)


def jacket_shell() -> Image.Image:
    img = base((216, 220, 228))
    d = ImageDraw.Draw(img)
    for k in range(-SIZE, SIZE * 2, 64):
        d.line([(k, 0), (k + SIZE, SIZE)], fill=(242, 244, 250), width=18)
        d.line([(k + 26, 0), (k + SIZE + 26, SIZE)], fill=(190, 196, 208), width=6)
    d.rectangle([0, SIZE // 2, SIZE, SIZE // 2 + 4], fill=(178, 184, 196))
    d.rectangle([0, 0, 10, SIZE], fill=(198, 204, 216))
    d.rectangle([SIZE - 10, 0, SIZE, SIZE], fill=(198, 204, 216))
    return grain(img, random.Random("jacket_shell"), 0.025)


def jacket_metal() -> Image.Image:
    rng = random.Random("jacket_metal")
    img = base((204, 206, 212))
    d = ImageDraw.Draw(img)
    for y in range(SIZE):
        v = 202 + int(8 * math.sin(y * 0.28)) + rng.randint(-5, 5)
        d.line([(0, y), (SIZE, y)], fill=(v, v, min(255, v + 5)))
    for _ in range(50):
        y = rng.randrange(SIZE)
        x0 = rng.randrange(SIZE)
        d.line([(x0, y), (x0 + rng.randrange(40, 180), y)], fill=(238, 240, 246), width=1)
    for x in (0, SIZE // 2):
        d.rectangle([x, 0, x + 3, SIZE], fill=(166, 168, 176))
    d.rectangle([0, SIZE // 3, SIZE, SIZE // 3 + 2], fill=(166, 168, 176))
    return grain(img, rng, 0.020)


def pants_weave() -> Image.Image:
    img = base((206, 210, 218))
    d = ImageDraw.Draw(img)
    for x in range(0, SIZE, 16):
        d.line([(x, 0), (x, SIZE)], fill=(176, 180, 190), width=1)
    for y in range(0, SIZE, 16):
        d.line([(0, y), (SIZE, y)], fill=(176, 180, 190), width=1)
    for k in range(-SIZE, SIZE * 2, 16):
        d.line([(k, 0), (k + SIZE, SIZE)], fill=(190, 194, 202), width=1)
    return grain(img, random.Random("pants_weave"), 0.025)


def helmet_brushed() -> Image.Image:
    rng = random.Random("helmet_brushed")
    img = base((212, 214, 220))
    d = ImageDraw.Draw(img)
    for y in range(SIZE):
        v = 210 + rng.randint(-7, 7)
        d.line([(0, y), (SIZE, y)], fill=(v, v, min(255, v + 4)))
    for x in (0, SIZE // 2):
        d.rectangle([x, 0, x + 2, SIZE], fill=(170, 172, 180))
    d.rectangle([0, SIZE // 2, SIZE, SIZE // 2 + 2], fill=(170, 172, 180))
    for x in (64, 192, 320, 448):
        d.rounded_rectangle([x - 18, SIZE // 4 - 8, x + 18, SIZE // 4 + 8], radius=6, fill=(150, 152, 160))
    return grain(img, rng, 0.020)


def scarf_knit() -> Image.Image:
    img = base((226, 228, 234))
    d = ImageDraw.Draw(img)
    for x in range(0, SIZE, 16):
        d.rectangle([x, 0, x + 8, SIZE], fill=(244, 246, 250))
        d.rectangle([x + 8, 0, x + 16, SIZE], fill=(190, 193, 202))
    for y in range(0, SIZE, 32):
        d.line([(0, y), (SIZE, y)], fill=(172, 175, 184), width=2)
    for y in range(16, SIZE, 32):
        for x in range(0, SIZE, 16):
            d.line([(x + 2, y), (x + 6, y + 4)], fill=(160, 163, 172), width=1)
    return grain(img, random.Random("scarf_knit"), 0.025)


TEXTURES = {
    "jacket_puffer": jacket_puffer,
    "jacket_shell": jacket_shell,
    "jacket_metal": jacket_metal,
    "pants_weave": pants_weave,
    "helmet_brushed": helmet_brushed,
    "scarf_knit": scarf_knit,
}


def meta_text(name: str) -> str:
    guid = uuid.uuid5(uuid.NAMESPACE_URL, f"snowbound/rider-texture/{name}").hex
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
  maxTextureSize: 512
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 4
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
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
    maxTextureSize: 512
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
    maxTextureSize: 512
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
    maxTextureSize: 512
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
    for rel in ("Assets/Resources/Textures", "Assets/Resources/Textures/Riders"):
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

    tiles = []
    for name, build in TEXTURES.items():
        img = build()
        out = os.path.join(OUT_DIR, f"{name}.png")
        img.save(out, optimize=True)
        with open(out + ".meta", "w", encoding="utf-8") as f:
            f.write(meta_text(name))
        tiles.append((name, img))
        print(f"[RIDERS] {name}: {out}")

    gap = 8
    label_h = 44
    cols, rows = 3, 2
    sheet = Image.new("RGB", (cols * SIZE + (cols - 1) * gap, rows * (SIZE + label_h) + gap), ATLAS_PAD)
    font = ImageFont.truetype(FONT_PATH, 24)
    d = ImageDraw.Draw(sheet)
    for i, (name, img) in enumerate(tiles):
        x = (i % cols) * (SIZE + gap)
        y = (i // cols) * (SIZE + label_h + gap)
        sheet.paste(img, (x, y))
        d.text((x + 4, y + SIZE + 8), name.upper(), font=font, fill=(220, 230, 245))
    sheet.save(os.path.join(PREVIEW_DIR, "sheet.png"))
    print(f"[RIDERS] preview: {os.path.join(PREVIEW_DIR, 'sheet.png')}")


if __name__ == "__main__":
    main()
