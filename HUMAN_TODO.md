# HUMAN TODO — SNOWBOUND: IGNITE

Things that cannot be finished or verified headless on this Linux machine. Agents must not mark these as blockers;
they live here for the owner's windowed/Mac/hardware pass.

## Playtests (windowed, ears/eyes)
The detailed, current checklist lives in [`PLAYTEST.md`](PLAYTEST.md). Run it in a windowed build; record numbers
(scores, times, speeds) and settle anything that becomes a design call in `DECISIONS.md`.
- [ ] Run the Phase 7–8 sections: all four mountains and 12 tracks, shortcuts, rider poses/ubers/outfits, settings,
      accessibility, remapping, the HUD at 1080p and on a 14" MacBook Pro, and the six-rider IGNITE frame pacing.
- [ ] Ducking by ear (music low-pass and wind lift), surface loops, slush wet layer, boost turbine and dry click.
- [ ] Phase 9 feel script (`PLAYTEST.md`, Arcade feel): air length and spin ramp, perfect-landing window, speed lines
      and boost shake, tweak feed, wall rides, super state, both routes on every track, each mountain's set piece,
      per-rider barks, announcer text and reactive music layers.
- [ ] Listen to the D9.13 reactive music: layer entry/exit, air duck/filter, landing surge and the super-state lift.
      Confirm no clicks or level jumps; note whether the layers are audible under wind/foley.
- [ ] Look at the D9.15 best-trick replay at the results screen: ghost readability, slow-motion speed and camera
      framing. The headless check only proves it records and plays.
- [ ] Look at the D9.10 set pieces and D9.14 HUD punch in a windowed run; check the collapse wall never reads as a
      solid obstacle, and that the replay/results text does not overlap.

## Hardware / platform
- [ ] Real DualSense and Xbox controller pass (generic gamepad layout is all the harness can exercise).
- [ ] Metal System Trace on an M-series Mac; confirm the headless perf probe's 60 fps and flat heap on target hardware.
- [ ] Universal macOS build (arm64 + x64), code signing and notarization (Apple credentials needed).
- [ ] 60 fps in all four mountains on the target Mac; frame pacing with neon lights, lava embers and steam.

## Final QA
- [ ] Full World Circuit run on a fresh save, all 12 tracks, all medals and unlocks.
- [ ] Final QA sign-off (course, audio, UI, accessibility, crash soak on macOS).
