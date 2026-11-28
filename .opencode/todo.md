# Mission TODO

- [x] Phase 9: gap analysis. Add a "Phase 9: arcade feel" section to ROADMAP.md that lists what already delivers the feel and what's missing, mapped to the items below
- [x] Phase 9: air fantasy. Lower air gravity, stronger charged pop, and big kickers giving 3–6 s air; spin/flip rate ramps the longer it's held. New `airtime` CHECK: an L kicker launch reaches ≥3 s of hang time
- [x] Phase 9: perfect landing. A tight landing window pays out bonus boost and a callout. New `perfectland` CHECK
- [x] Phase 9: speed feel. FOV kick and shake on boost, speed lines, and the camera pulling back in big air. All of it respects reduced motion and the camera settings. New `speedfx` CHECK (state toggles, reduced motion turns it off)
- [x] Phase 9: tweak boost. A held grab keeps feeding boost and points, with diminishing returns through freshness. New `tweak` CHECK
- [x] Phase 9: ground tricks. Manuals/butters and wall-rides keep the combo alive between airs and rails. New `groundchain` CHECK: air → rail → manual → air stays one combo
- [x] Phase 9: uber sets. Each rider gets 3–4 original board-off/impossible uber tricks with RiderVisual poses and RiderPreview rows; check the pose sheet renders
- [x] Phase 9: IGNITE super state. Landing a rider's full uber set triggers a timed unlimited-boost state with a music-intensity hook and a screen treatment. New `superstate` CHECK
- [x] Phase 9: course routes. Every track has ≥2 alternate routes (a breakable-fence shortcut, a high line, a long rail chain) and the autopilot can take each one. New `routes` CHECK, run per track
- [x] Phase 9: set pieces. One scripted set piece per mountain (a chasm jump, a chasing collapse, or a ring jump) with its own camera; check the TrackPreview renders
- [x] Phase 9: rival personality. Rubber-banding, rivals tricking off shared kickers, grudge-driven targeting carried across career events, and text barks per rider. Extend the `rivalry` CHECK
- [x] Phase 9: announcer. Event-driven, original callout text (plus audio hooks) for big air, combos, bails, ubers, position changes and photo finishes, shown through the callout subtitles. New `announcer` CHECK
- [x] Phase 9: reactive music. Layered track music that ducks and filters in big air and surges on landing, wired through MixerBuilder (rebuild the mixer asset). New `musicstate` CHECK; listening is left to a human (HUMAN_TODO.md)
- [x] Phase 9: HUD punch. Trick-name ticker, combo multiplier, boost meter and letter pop-ins, staying colorblind-safe. Extend the `presentation` CHECK
- [x] Phase 9: best-trick replay. Slow-motion replay of the run's best trick at the results screen. New `replay` CHECK (recorded, played back, no exceptions)
- [x] Phase 9: career pass. Medals, unlocks (riders/outfits/boards) and attribute points per event, with a save version bump and migration fixture. Extend the `progress` and `migration` CHECKs
- [x] Phase 9: regression. `./scripts/soak.sh 60` passes on all 12 tracks and modes, `scripts/run.sh --lan` passes, and the perf probe shows no regression against the pre-Phase-9 numbers
- [x] Phase 9: docs. Update DECISIONS.md (D9.x), ROADMAP.md status, PLAYTEST.md (feel-test script for air, boost, ubers and routes) and HUMAN_TODO.md
