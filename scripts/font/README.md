# Snowbound Display

The game's custom display typeface. `build_display_font.py` generates
`Assets/Resources/Fonts/SnowboundDisplay.ttf` from the glyph skeleton in the script; the `.ttf` is committed because
Unity imports it as the runtime font asset.

- All-caps, 5×7 grid, 105-unit strokes, bevelled acute joins, ~4.5° italic shear.
- Lowercase codepoints map to the same capitals.
- Covers ASCII plus `°`, `×`, curly quotes and dashes.
- The script also writes a preview sheet to `Builds/Preview/Font/sheet.png` (ignored by git).

```bash
pip install fonttools skia-pathops pillow
python3 scripts/font/build_display_font.py
```

Then open the project in Unity (or run the normal headless compile check) so the font is imported.
