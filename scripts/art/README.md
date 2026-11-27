# Board and rider art

## Board deck art

`build_board_textures.py` draws the five board deck atlases and is the regeneration path for the committed
PNGs. It is procedural (Pillow polygons, gradients and the Snowbound Display font), so it stays inside
DECISIONS D7.1: no third-party or imported art.

```bash
python3 -m pip install pillow
python3 scripts/art/build_board_textures.py
```

Writes `Assets/Resources/Textures/Boards/<id>_atlas.png` plus its `.meta`, and a contact sheet at
`Builds/Preview/Boards/sheet.png` (git-ignored).

## Atlas layout

One 1024×1024 texture per board. `Assets/Scripts/Rider/BoardArt.cs` uses the same UVs:

| U range | Region | Used by |
| --- | --- | --- |
| 0.00–0.20 | deck top, 205×1024 (the 0.34×1.7 m aspect) | top face |
| 0.20–0.40 | deck base, 205×1024 | bottom face (U mirrored so the name reads from below) |
| 0.40–0.46 | rail gradient, 61×1024 | chamfers, side faces, tip caps |

The rest of the atlas is padding. Board names use `Assets/Resources/Fonts/SnowboundDisplay.ttf`; the name at
each end is turned to read from that end. Add a board by adding a palette + motif to the script and a `BoardDef`
with the same id, then rerun the script.

## Changing the art

- Palettes and names live in `PALETTES`; motifs in `motif_*`.
- Keep the top strip's aspect in mind: it is 1:5, so shapes read as long and narrow on the board.
- The script keeps existing GUIDs: `.meta` files are rewritten from a deterministic UUID, so material and
  `Resources.Load` paths stay valid.

## Rider outfit textures

`build_rider_textures.py` generates the six 512² neutral, tileable textures used by the outfit schemes:

| Texture | Used by |
| --- | --- |
| `jacket_puffer` | Team jacket (quilted channels) |
| `jacket_shell` | Neon jacket (smooth diagonal panels) |
| `jacket_metal` | Gold jacket (brushed metal seams) |
| `pants_weave` | all schemes' trousers |
| `helmet_brushed` | all schemes' helmet |
| `scarf_knit` | the scarf accessory |

The per-part `_BaseColor` tints them, so one set serves every rider and scheme. Run:

```bash
python3 scripts/art/build_rider_textures.py
```

Writes `Assets/Resources/Textures/Riders/<name>.png` + `.meta` (repeat wrap) and a contact sheet at
`Builds/Preview/Riders/sheet.png` (git-ignored).

The schemes themselves are `OutfitDef` assets in `Assets/Resources/Outfits` (Team free, Neon at tier 1 Gold,
Gold at tier 2 Gold); their texture strings point at these names.
