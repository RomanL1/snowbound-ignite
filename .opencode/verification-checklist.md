# Phase 9 verification checklist

All items are verified headless on Linux with `Builds/Linux/SnowboundIgnite.x86_64` (`build_p9n`).

## Build and test gates

- [x] Compile check shows no `error CS`.
- [x] Player build ends with `Build Finished, Result: Success.`
- [x] `scripts/run.sh --checks all` (240 s budget) prints `RESULT PASS (31/31)`.
- [x] `scripts/run.sh --checks "course,routes" -track <id>` passes for all 12 tracks (`t*-3` with `-mode Showoff`).
- [x] `scripts/run.sh --modes` passes: Race 31/31, Showoff 2/2, Freeride 2/2.
- [x] `scripts/run.sh --lan` passes on both copies (`RESULT PASS (1/1)`).
- [x] `scripts/soak.sh 60` prints `SOAK PASS`; perf probe 60 fps, heap growth 20–916 KB.
- [x] `RiderPreview` renders 71 PNGs including every rider uber/IGNITE pose row.
- [x] `TrackPreview` renders 60 PNGs including every track sheet and set piece.

## TODO items

- [x] Phase 9: gap analysis. `ROADMAP.md` Phase 9 section added.
- [x] Phase 9: air fantasy. `airtime` PASS (L kicker 4.08–4.14 s observed).
- [x] Phase 9: perfect landing. `perfectland` PASS (+15 boost observed).
- [x] Phase 9: speed feel. `speedfx` PASS (observed lines + pull-back; reduced-motion toggles).
- [x] Phase 9: tweak boost. `tweak` PASS (observed live feed + freshness rule).
- [x] Phase 9: ground tricks. `groundchain` PASS (air → rail → manual → air).
- [x] Phase 9: uber sets. `uberset` PASS (3–4 unique board-off poses per rider; preview rows).
- [x] Phase 9: IGNITE super state. `superstate` PASS (8 s unlimited boost + HUD treatment).
- [x] Phase 9: course routes. `routes` PASS on all 12 tracks (tunnel/fence/rail-chain).
- [x] Phase 9: set pieces. `course` PASS on all tracks; TrackPreview shows chasm/collapse/ring.
- [x] Phase 9: rival personality. `rivalry` PASS (barks, rubber band, rival tricks, carried grudge).
- [x] Phase 9: announcer. `announcer` PASS (all categories, original lines, sting).
- [x] Phase 9: reactive music. `musicstate` PASS (MusicLead bus, clips, layer/duck/surge rules; listening in HUMAN_TODO).
- [x] Phase 9: HUD punch. Extended `presentation` PASS (punch/letter scales, colourblind palettes).
- [x] Phase 9: best-trick replay. `replay` PASS (clip + ghost + playback progress).
- [x] Phase 9: career pass. Extended `progress`/`migration` PASS (v3 save, points, outfits, v1/v2 migration).
- [x] Phase 9: regression. `checks all`, per-track, modes, LAN and soak all PASS.
- [x] Phase 9: docs. `DECISIONS.md` D9.1–D9.16, `ROADMAP.md` status, `PLAYTEST.md`, `HUMAN_TODO.md`, `features.md`, `docs/phase9/VERIFICATION.md`.

## Human-only (not part of this headless checklist)

Windowed feel/audio/visual pass per `PLAYTEST.md`; listening and target-hardware checks per `HUMAN_TODO.md`.
These remain unverified by design and are tracked outside this checklist.
