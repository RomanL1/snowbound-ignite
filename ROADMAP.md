# SNOWBOUND: IGNITE — Roadmap

Source of truth for design: `game_design_document_snowbound_ignite.md`. Source of truth for code: `ARCHITECTURE.md`.
Where the two disagree, the roadmap lists a decision (see **Open Decisions**) rather than picking a side silently.

Status legend: ✅ done in greybox · 🟡 partial · ⬜ not started

---

## Current state (greybox vertical slice, commits `25d802c`, `0d3bf1b`)

Working: BoardController (grounded/air/grind/wipeout states, sticky gravity, carving, tuck/brake, ollie charge, auto-level landings, rails), BoostManager (meter, uber state, IGNITE lock), TrickSystem (spins/flips, grabs, combo banking, freshness decay, 6-letter I-G-N-I-T-E, uber tricks), RivalSystem + GrudgeBook (shove, AI steering), GameModeManager (Race / Showoff / Freeride / World Circuit ordering), HUD, ArcadeCamera, IgniteFX, AutoTestHarness, greybox builder.

Baseline committed in `bc65593`. Speeds and freshness now follow the GDD via `RiderTuning` (Open Decisions 1–2 resolved). Tuning changes are uncommitted until reviewed.

---

## Phase 0 — Stabilize (1 week)

Goal: one clean baseline and one place for numbers.

- ✅ Commit or branch the uncommitted greybox changes; keep `game_design_document_snowbound_ignite.md` tracked.
- ✅ Create a single tuning config (ScriptableObject `RiderTuning` / `GameTuning`) holding every number in the GDD: speeds, drag, boost rates, trick points, freshness tiers, grudge thresholds. No magic numbers in systems. *(`RiderTuning` holds speeds, drag derivation, freshness, boost rates, combo, trick points, shove and grudge numbers. Values unchanged from code; GDD values land in Phase 2–3. BoardController physics constants stay as serialized prefab fields.)*
- ✅ Resolve the doc/code drift listed in **Open Decisions** (speed values, freshness table). *(GDD adopted; see Open Decisions 1–2.)*
- ✅ Extend `AutoTestHarness` so every later phase has a headless check (run a lap, land a trick, bank a combo, trigger IGNITE, exit cleanly). *(`-checks all -loopcourse` prints CHECK/RESULT lines and exits 0/1; passes 4/4 in ~100 s. Command in `AGENTS.md`.)*

**Exit criteria:** tuning values live in one asset; harness passes on a clean checkout. ✅ *Phase 0 complete.*

---

## Phase 1 — Core feel (movement & surfaces) (3–4 weeks)

Goal: the board feels right before anything else is built on top of it.

- ⬜ **Surface material system.** Packed Snow (1.0×), Deep Powder (1.35× friction, 82% max speed, 115% turn grip, particle plume), Blue Ice (0.45× friction, 112% max speed, 55% grip, spark SFX), Rail (0.15×, spline-locked). Surfaces tagged per collider; BoardController reads a `SurfaceProfile`.
- 🟡 **Speed model.** Verify cruise / tuck / boost / IGNITE tops against the tuning config; apply tuck drag −35% and turn responsiveness −40%; boost impulse +18 m/s². *(Tops now set from GDD via `RiderTuning`. Harness: ground speed peaked ~151 km/h in IGNITE, under 155. Air speed is uncapped and reached 165 km/h on a kicker. Conflict: 105 vs 75 km/h tops imply ~−49% tuck drag, not −35%. Pick one in playtest.)*
- 🟡 **Sticky gravity.** Grounded 35 m/s² vs airborne 24 m/s² normal-force scaling with slope.
- 🟡 **Ollie charge.** 0.45 s charge scaling launch 8 → 14.5 m/s (verify current curve).
- ⬜ **Air rotation.** Spin base 540°/s and flip base 480°/s, scaled by the *Trick* stat (depends on Phase 5 roster data; stub with a constant first).
- 🟡 **Landing & wipeout.** Enforce ±35° pitch/roll and ±40° yaw tolerance within 2.5 m of ground; wipeout = 1.6 s ragdoll/tumble recovery, forfeit unbanked combo, drain 30% boost.
- ⬜ **Camera.** FOV 65° → 88° tied to IGNITE; verify landing shake and speed scaling.

**Exit criteria:** a player can carve, charge, jump, and land across all four surfaces with consistent feel; wipeout triggers at the stated tolerance.

---

## Phase 2 — Boost, tricks & I-G-N-I-T-E economy (3–4 weeks)

Goal: scoring and boost loop matches the GDD exactly, so later content can be tuned against it.

- 🟡 **Boost gain.** Clean landing +10; banked combo +(score × 0.004), capped at +45 per landing; shove steal +25 (light +10). Consumption −16/s while held.
- ⬜ **Trick values.** Spins 180°→900°+ (500 / 1200 / 2200 / 3500 / 5000 pts); off-axis/rodeo/misty +50%; grabs 800 pts/s (tweaked 1400 pts/s); rail grinds 1000 pts/s + 1× multiplier per transition.
- ⬜ **Flatland manual/press.** Nose/tail buttering keeps the combo alive up to 3.0 s on flat snow. Needs Right Stick / `I` / `M` input.
- 🟡 **Freshness decay.** GDD tiers (100 / 60 / 30 / 10%) in `RiderTuning.FreshnessTiers`. Still missing: "3 distinct tricks refreshes older tier by +1".
- 🟡 **Combo banking.** Banked = (Σ base × freshness) × chain multiplier; combo banks after 1.2 s grounded window; lost on bail.
- 🟡 **I-G-N-I-T-E letters.** Letters 1–5: +2% permanent top speed each, +35 boost refill on landing. Letter 6 → IGNITE mode. *(Speed bonus and refill not yet confirmed in code.)*
- ⬜ **Tier-2 Ignite Uber.** Signature move per character, 25,000 base pts, IGNITE only. Needs a placeholder animation for greybox.
- 🟡 **IGNITE mode.** Infinite boost (meter locked at 100%), plasma trail, Ignite Uber access, aggressive aura (touch-to-knock while boosting).

**Exit criteria:** a scripted run hits every point value above in the harness; I-G-N-I-T-E completes once per run and grants IGNITE.

---

## Phase 3 — Rivalry & combat (2–3 weeks)

Goal: shove and grudge create the race's personality.

- ⬜ **Shove split.** Light shove (tap): 3.5 m lateral push, carve disruption, +10 boost. Heavy knockdown (hold 0.3 s, or shove while boosting): forced wipeout, +25 boost, grudge increment. Shove range 2.2 m lateral / 1.8 m longitudinal. *(Current code: single shove, 3 m range, 35% speed loss.)*
- ⬜ **Grudge meter 0–100.** Replace `GrudgeBook` (PlayerPrefs, victim→attacker counts) with a 0–100 float per AI, persisted to a save file.
- ⬜ **Grudge tiers.** 0–29 Neutral (standard lines, defensive shove). 30–69 Annoyed (steer to contest rails/ramps, trash talk). 70–100 Nemesis (red skull icon, +5% rubber-band speed when behind, heavy-knockdown attempts within 3 m).
- ⬜ **Nemesis reward.** Knockdown = +50 boost steal and +15,000 bonus points.
- ⬜ **AI behavior.** Tiered behavior above; keep AI on the same `RiderInputSource` interface as the player.

**Exit criteria:** a 6-rider race produces at least one visible Nemesis rivalry over three runs in the harness.

---

## Phase 4 — Game modes (3 weeks)

- 🟡 **Race.** Sequential wide checkpoint gates; a missed gate triggers a 2.0 s fade-reset to that gate; placement at finish decides result. *(Current: finish-only, no checkpoints.)*
- 🟡 **Showoff.** Floating multiplier rings (2×, 3×, 5×) on kickers and high rails; golden snowflakes (+5,000 pts); bronze/silver/gold thresholds checked live; after timer expiry, −1,000 pts/s decay. Score HUD bar vs Gold target.
- 🟡 **Freeride.** Session markers: `Set Marker` / `Warp to Marker` (keyboard `R`, gamepad D-pad Up). Zero timer, zero rivals.
- ⬜ **Course content hooks.** Ring and snowflake spawners driven by course data, not hand-placed.

**Exit criteria:** each mode completes end-to-end (start → finish → result screen) without debug commands.

---

## Phase 5 — Progression & roster (3–4 weeks)

- ⬜ **Save system.** JSON save file (replaces PlayerPrefs for grudge and progress). Versioned schema.
- ⬜ **World Circuit.** 4 tiers (Summit Peaks, Glacier Cavern, Neon Timberline, Meltdown Caldera) × 3 tracks each (2 Race + 1 Showoff). Medal logic per GDD §5.1. Bronze unlocks next track; Gold across a tier unlocks boards, outfits, rivals.
- ⬜ **Roster data.** Riders as ScriptableObjects: Speed, Edging, Trick, Toughness (1–10), signature Ignite Uber, board reference.
- ⬜ **Boards.** Board modifiers applied on top of rider stats (stat math in one place).
- ⬜ **Stat wiring.** Speed → top speed and boost accel; Edging → carve radius, ice grip, ollie stability; Trick → spin/flip rate and uber animation speed; Toughness → shove knockback resistance and wipeout recovery.
- ⬜ **Unlock flow.** Track select, tier map, unlock notifications.

**Exit criteria:** a new save can progress through Tier 1 to a Gold unlock; stats visibly change handling.

---

## Phase 6 — Presentation & audio (3–4 weeks)

- 🟡 **Audio foundation.** Mixer with music, SFX, wind, and foley buses. *(Placeholder procedural SFX in `Scripts/Audio`: wind/carve/grind/boost loops, jump/land/bail/shove, trick/combo/IGNITE cues, countdown; master volume in the Esc menu. No mixer, music or real clips yet.)*
- ⬜ **Dynamic ducking.** Launching >6 m above terrain applies low-pass to the breakbeat track; restores to 100% on landing.
- ⬜ **Surface SFX/VFX.** Powder plume, ice scrape/sparks, rail clatter and grind sparks, per surface.
- 🟡 **HUD.** Top-left position/score, top-right speed + vertical elevation radar with rival icons (red pulse on Nemesis), boost arc with cyan → gold → plasma-white color states, trick ticker with FRESH!/STALE badges and live multiplier. *(Radar and color states still to confirm.)*
- ⬜ **Ignite visuals.** Fiery trail VFX on IGNITE/boost; I-G-N-I-T-E letter flame shaders; flames bridging all six letters at completion.

**Exit criteria:** HUD matches GDD §7 at 1080p and on a 14" MacBook Pro; audio ducking audible in playtest.

---

## Phase 7 — Content & art (open-ended, 6–10 weeks)

- ⬜ **Mountain 1 — Summit Peaks** (2 races + 1 showoff, final greybox → art pass).
- ⬜ **Mountains 2–4** (Glacier Cavern, Neon Timberline, Meltdown Caldera). Each with its own surface mix, lighting, and ambient palette.
- ⬜ **Rider art and animation.** Board pose states, tuck, carve lean, grab poses, uber animations (3–4 Tier-1 per rider).
- ⬜ **Roster.** Target count TBD (see Open Decisions).

Greybox geometry stays the default until a track passes playtest; the builder remains the regeneration path.

---

## Phase 8 — Polish, performance & release (3–4 weeks)

- ⬜ **Performance targets.** Stable frame pacing on M1 base model (fixed cap from `FramePacing`, verify on M-series Pro/Max). Profile with Metal System Trace.
- ⬜ **Input.** Full keyboard and gamepad test pass (DualSense, Xbox controller). Remap menu.
- ⬜ **Settings.** Display (windowed/fullscreen, Retina), audio levels, camera (FOV, shake), accessibility (reduced motion, colorblind-safe boost and freshness colors, subtitles for callouts).
- ⬜ **Universal binary build** signed and notarized for macOS.
- ⬜ **QA.** Full World Circuit run, crash soak, save migration test.

**Exit criteria:** Universal build passes QA; notarized; 60 fps on target hardware in all four mountains.

---

## Open Decisions

These conflict between the GDD and current code. Pick one before Phase 1 ends.

1. ✅ **Base cruise / tuck speeds.** **Resolved: GDD values** (75 / 105 / 135 / 155 km/h) in `RiderTuning`; `ARCHITECTURE.md` updated.
2. ✅ **Freshness decay.** **Resolved: GDD tiers** (100 / 60 / 30 / 10%, 4th+ floor) in `RiderTuning.FreshnessTiers`.
3. **Boost scale.** GDD uses 0–100; code uses 0..1. *Recommend keeping 0..1 internally, display 0–100.*
4. **Roster size for v1.** Not in GDD. Drives Phase 5/7 scope. *Recommend 6 riders for v1.*
5. **Audio middleware.** GDD mentions FMOD *or* AudioMixer. *Recommend Unity AudioMixer until ducking needs more than snapshots.*
6. **Race size.** GDD: 6 riders total. Code assumes 6 implicitly. *Confirm.*

---

## Milestone Summary

| Phase | Focus | Depends on |
|---|---|---|
| 0 | Stabilize + tuning config | — |
| 1 | Movement & surfaces | 0 |
| 2 | Boost, tricks, I-G-N-I-T-E | 0, 1 |
| 3 | Rivalry & grudge | 2 |
| 4 | Game modes | 1, 2 |
| 5 | Progression & roster | 2, 3, 4 |
| 6 | Presentation & audio | 2 |
| 7 | Content & art | 1–5 |
| 8 | Polish & release | all |

Phases 3, 4, and 6 can run in parallel once Phase 2 exit criteria pass.
