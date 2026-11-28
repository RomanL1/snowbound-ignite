# Agent guide

Instructions for coding agents working in this repo. Architecture lives in `ARCHITECTURE.md`, design in
`game_design_document_snowbound_ignite.md`, plans in `ROADMAP.md`.

**`DECISIONS.md` overrides the GDD and the roadmap.** Read it before implementing anything the GDD specifies. When you
settle a GDD/code conflict with the user, record the decision there (and any interpretation you had to make).

**Always keep `features.md` up to date.** It is the complete feature and systems reference extracted from the code.
Whenever you change gameplay, content, tracks, controls, tuning, UI, audio, settings, progression, networking, build
tooling, or data assets, update the relevant section in `features.md` in the same change. If code and documentation
disagree, the code wins and `features.md` must describe what the code actually does.

## Commits

Use [Conventional Commits](https://www.conventionalcommits.org/):

```
<type>(<optional scope>): <imperative summary, ≤ 72 chars>

<optional body: why, not what>
```

Types: `feat`, `fix`, `refactor`, `perf`, `test`, `docs`, `build`, `chore`. Scopes follow script folders where
useful: `input`, `rider`, `tricks`, `hud`, `camera`, `fx`, `systems`, `editor`.

## Testing: headless only

Agents run Unity **headless only**: always `-batchmode -nographics`. Never open the Unity Editor GUI or launch the
player with a window to test. Leave interactive playtesting to the user.

The project builds on macOS and Linux. `scripts/platform.sh` picks the editor, build method and player for the host
OS and the editor version in `ProjectSettings/ProjectVersion.txt`; `source` it to get `$UNITY`, `$BUILD_METHOD` and
`$PLAYER` (or set them by hand):

| Host  | `$UNITY` | `$BUILD_METHOD` | `$PLAYER` |
|-------|----------|-----------------|-----------|
| macOS | `/Applications/Unity/Hub/Editor/<version>/Unity.app/Contents/MacOS/Unity` | `BuildScript.BuildMac` | `Builds/macOS/SnowboundIgnite.app/Contents/MacOS/SNOWBOUND IGNITE` |
| Linux | `~/Unity/Hub/Editor/<version>/Editor/Unity` | `BuildScript.BuildLinux` | `Builds/Linux/SnowboundIgnite.x86_64` |

```bash
source scripts/platform.sh

# Compile check (look for "error CS" in the log)
$UNITY -batchmode -nographics -quit -projectPath . -logFile build.log

# Build the player for this OS (log ends with "Build Finished, Result: Success."), or scripts/build.sh
$UNITY -batchmode -nographics -quit -projectPath . -executeMethod "$BUILD_METHOD" -logFile build.log

# Smoke test the built player with the bot, no window (prints an [AUTOTEST] summary)
"$PLAYER" -batchmode -nographics -autopilot -autoquit 60 -logFile "$PWD/autotest.log"

# Phase checks: lap, trick, combo, ignite, surfaces, landing, points, press, letters, rivalry, gates, chain, stats, progress, presentation, course, settings, remap, migration, perf (or "all"). Prints CHECK/RESULT lines; exit code 0 = pass, 1 = fail
"$PLAYER" -batchmode -nographics -autopilot -cheatboost -loopcourse -checks all -autoquit 240 -logFile "$PWD/autotest.log"

# Per-track content check (race and showoff parks; the showoff parks need their own mode)
"$PLAYER" -batchmode -nographics -autopilot -cheatboost -loopcourse -track t3-1 -checks all -autoquit 220 -logFile "$PWD/autotest_t31.log"
"$PLAYER" -batchmode -nographics -autopilot -cheatboost -mode Showoff -track t3-3 -checks showoff,course,lap -autoquit 200 -logFile "$PWD/autotest_t33.log"

# Long crash/performance soak across all 12 tracks and the modes (exceptions or failing perf = exit 1)
./scripts/soak.sh 60

# Mode checks need their own run (or use scripts/run.sh --modes for Race + Showoff + Freeride)
"$PLAYER" -batchmode -nographics -autopilot -cheatboost -mode Showoff -checks showoff,lap -autoquit 150 -logFile "$PWD/autotest_showoff.log"
"$PLAYER" -batchmode -nographics -autopilot -mode Freeride -checks freeride,lap -autoquit 150 -logFile "$PWD/autotest_freeride.log"
```

LAN mode (`-mode Lan`) has its own check, not part of `all`: `scripts/run.sh --lan` starts two headless copies that
pair over loopback, race and trade one network shove; both must print `RESULT PASS`.

`soak` is the long-run gate used by `scripts/soak.sh`: it passes once the player has survived 55 s; the script also
runs the `perf` probe (fps + managed heap growth) on every track and mode. Run only one player at a time for `perf`;
three concurrent players can starve the frame loop.

Any harness flag skips the front end and loads Tier 1's first track. `-track t1-2` (Ridge Run) or `-track t1-3` (Big Air
Park) picks another; `-rider <Id>` / `-board <id>` pick the loadout (default: first starter on the Standard board).

The player resolves a relative `-logFile` against its build folder (`Builds/macOS/`, `Builds/Linux/`), so pass an
absolute path (or use `scripts/run.sh --checks`, which does). Otherwise you read a stale log in the project root.

The audio mixer (`Assets/Resources/GameMixer.mixer`) is generated. After changing `MixerBuilder`, rebuild it with
`$UNITY -batchmode -nographics -quit -projectPath . -executeMethod Snowbound.EditorTools.MixerBuilder.Build` (log
prints `[MIXER] built`) and commit the asset.

The display font (`Assets/Resources/Fonts/SnowboundDisplay.ttf`) is generated from its glyph skeleton. After changing
`scripts/font/build_display_font.py`, rebuild it with `python3 scripts/font/build_display_font.py` (needs `fonttools`,
`skia-pathops` and `Pillow`; see `scripts/font/README.md`) and commit the TTF.

The board deck atlases (`Assets/Resources/Textures/Boards/<id>_atlas.png`) are generated. After changing
`scripts/art/build_board_textures.py`, rebuild them with `python3 scripts/art/build_board_textures.py` (needs `Pillow`;
see `scripts/art/README.md`) and commit the PNGs and `.meta` files.

The rider outfit textures (`Assets/Resources/Textures/Riders/*.png`) are generated. After changing
`scripts/art/build_rider_textures.py`, rebuild them with `python3 scripts/art/build_rider_textures.py` (needs `Pillow`)
and commit the PNGs and `.meta` files.

The headless run can't take screenshots (`-shot`), because it renders nothing. It is also silent: in batchmode
`GameAudio` spawns no audio and mutes the listener, so sound can only be checked by the user in a windowed run.

### Pose preview (the one exception to `-nographics`)

To check rider poses and animation visually, render them headless and read the PNGs. This run needs the GPU, so it
drops `-nographics` but still uses `-batchmode`: no window opens.

```bash
# Every RiderVisual pose from four angles (downhill, broadside, back 3/4, high 3/4) -> Builds/Preview/<Pose>.png + sheet.png
$UNITY -batchmode -quit -projectPath . -executeMethod Snowbound.EditorTools.RiderPreview.Render -logFile "$PWD/preview.log"

# Only some poses (substring match), custom tile size
$UNITY -batchmode -quit -projectPath . -executeMethod Snowbound.EditorTools.RiderPreview.Render -poses "Heelgrab,Method" -size 512 -logFile "$PWD/preview.log"

# Outfit art: -rider picks the identity colour, -outfit picks team / neon / gold
$UNITY -batchmode -quit -projectPath . -executeMethod Snowbound.EditorTools.RiderPreview.Render -rider Mira -outfit neon -poses "Idle,Brake" -logFile "$PWD/preview.log"
```

Poses are built in `RiderPreview.Poses()` and applied through `RiderVisual.SnapPose`. When you add a pose state to
`RiderVisual.PoseInput`, add a preview row for it.

### Track preview (same exception)

To check track art (Phase 7), render each track scene from four fixed views (start, beside a kicker, aerial, back
from the finish). Scenery is generated on load, so the preview builds it in edit mode first.

```bash
# Every track scene in the build -> Builds/Preview/Tracks/<Scene>_<view>.png + <Scene>_sheet.png
$UNITY -batchmode -quit -projectPath . -executeMethod Snowbound.EditorTools.TrackPreview.Render -logFile "$PWD/preview.log"

# Only some scenes
$UNITY -batchmode -quit -projectPath . -executeMethod Snowbound.EditorTools.TrackPreview.Render -scenes "Greybox_Ridge" -logFile "$PWD/preview.log"
```

`MountainScenery` skips itself without a GPU, so `-nographics` checks never exercise it; use the track preview for that.

Unity refuses to open the project while the Editor already has it open. If that happens, ask the user to close the
Editor rather than working around it.

## Tuning values

Gameplay numbers (speeds, freshness, boost, combo, trick points, shove, grudge) live in `RiderTuning`
(`Assets/Settings/RiderTuning.asset`). Don't add literals to systems; add a field there. Values serialized in the asset
and in `Assets/Prefabs/Rider.prefab` override the C# defaults, so update them too when changing a default.
