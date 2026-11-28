# Phase 9 verification log

Headless evidence for each `.opencode/todo.md` item. Full run: `scripts/run.sh --checks all -autoquit 240` on
`build_p9n` → `RESULT PASS (31/31)`; all 12 tracks pass `course,routes`; `--modes` and `--lan` pass; see
`/tmp/opencode/checks_p9i.out` and the track/mode/LAN logs.

- D9.1 Gap analysis: `ROADMAP.md` Phase 9 maps the delivered feel and the missing items to the work list.
- D9.2 Air fantasy: air gravity 14 m/s², ×4.4 Perfect Pop, L-kicker floor + 3–6 s air, spin/flip rate ramp; `airtime` PASS.
- D9.3 Perfect landing: 15°/15°/0.4 s window pays +15 boost and a callout; `perfectland` PASS.
- D9.4 Speed feel: boost FOV kick, shake, edge speed lines, big-air pull-back; reduced motion and camera settings respected; `speedfx` PASS.
- D9.5 Tweak feed: held tweaked grab feeds points/boost scaled by freshness; `tweak` PASS.
- D9.6 Ground tricks: wall-ride combo link + manuals keep the chain; `groundchain` PASS.
- D9.7 Uber sets: every rider has 3–4 unique board-off ubers with poses; `uberset` PASS.
- D9.8 Super state: full uber set starts 8 s unlimited boost with HUD treatment; `superstate` PASS.
- D9.9 Course routes: every track carries ≥2 of tunnel/fence/rail-chain routes with breakable fences; `routes` PASS on all 12 tracks.
- D9.10 Set pieces: per-mountain chasm/collapse/ring pieces with their own camera and props; `course` PASS + TrackPreview.
- D9.11 Rival personality: per-rider barks, all-rival rubber band, AI tricks and carried grudges; `rivalry` PASS.
- D9.12 Announcer: original event-driven lines for air/combos/bails/ubers/position/photo finish + sting; `announcer` PASS.
- D9.13 Reactive music: procedural lead/pulse layers, air duck and landing surge on a MusicLead bus; `musicstate` PASS.
- D9.14 HUD punch: ticker/boost/letter pop scales; colourblind palettes retained; extended `presentation` PASS.
- D9.15 Replay: best trick recorded in a fixed ring and replayed at 0.35× with a ghost; `replay` PASS.
- D9.16 Career: save v3 attribute points, per-event outfit unlocks, v1/v2 migration; `progress` + `migration` PASS.
- D9.17 Regression: `checks all` 31/31, all 12 tracks `course,routes`, modes, LAN and `soak.sh 60` PASS; perf 60 fps / 20–916 KB heap.
- D9.18 Docs: DECISIONS D9.1–D9.16, ROADMAP status, PLAYTEST feel script, HUMAN_TODO listening/visual items and features.md are updated; RiderPreview + TrackPreview rendered.
