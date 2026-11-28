# SNOWBOUND: IGNITE — Roadmap

Source of truth for design: `game_design_document_snowbound_ignite.md`, **overridden by `DECISIONS.md`**. Source of truth for code: `ARCHITECTURE.md`.
Where the two disagree, the roadmap lists a decision (see **Open Decisions**) rather than picking a side silently.

Status legend: ✅ done in greybox · 🟡 partial · ⬜ not started

---

## Current state (greybox vertical slice, through `33acb9d`)

Working: BoardController (grounded/air/grind/wipeout states, sticky gravity, carving, tuck/brake, ollie charge, auto-level landings, rails), BoostManager (meter, uber state, IGNITE lock), TrickSystem (spins/flips, grabs, combo banking, freshness decay, 6-letter I-G-N-I-T-E, uber tricks), RivalSystem + GrudgeBook (shove, AI steering), GameModeManager (Race / Showoff / Freeride / World Circuit ordering), HUD, ArcadeCamera, IgniteFX, AutoTestHarness, greybox builder.

Baseline committed in `bc65593`. Speeds and freshness follow the GDD via `RiderTuning` (Open Decisions 1–2 resolved). Since Phase 0: timed jump charge (`17757b6`), Esc settings menu (`cdbf798`), procedural placeholder SFX (`7d42c54`), latched Uber State + HUD meter column (`33acb9d`).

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

- ✅ **Surface material system.** `Surface` tag per collider (default packed snow); BoardController blends to the `SurfaceProfile` in `RiderTuning`: Packed 1.0×, Powder 1.35× drag / 82% top / 115% grip, Ice 0.45× / 112% / 55%, Rail 0.15× drag / 105% top. Greybox: powder band 450–600 m, ice strip 690–768 m before `Kicker_L`. Placeholder `SurfaceFX` particles (spray, powder plume, ice and rail sparks); surface audio stays in Phase 6.
- ✅ **Speed model.** GDD tops via `RiderTuning`; tuck drag derived from the 75 → 105 km/h targets (~−49%, GDD text updated); tuck turn −40%; boost accel 18 m/s². *(Harness: ground ≤ ~151 km/h on ice while boosting. Air speed is uncapped, ~168 km/h off `Kicker_L` from the ice.)*
- ✅ **Sticky gravity.** `StickAccel` 35 m/s² into the slope while grounded, air gravity 24 m/s²; slope gravity stays 22 so speed-target drag is unchanged.
- ✅ **Ollie charge.** Timed sweet-spot curve kept: ×1.5 held, ×3.3 Perfect Pop at 0.66 s → 8 / ~9.8 / 14.5 m/s pop. GDD updated to describe it.
- ✅ **Air rotation.** Spin 540°/s, flip 480°/s base, × √charge multiplier (~×1.8 on a Perfect Pop). *Trick* stat scaling waits for Phase 5.
- ✅ **Landing & wipeout.** `EvaluateLanding`: ±35° tilt to ground normal, ±40° yaw to travel (fakie OK), on the rider's own orientation. Landing assist levels to the slope below 2.5 m when inside tolerance. Wipeout 1.6 s, combo lost, −30% of current boost (`RiderTuning.WipeoutDuration`, `BailBoostDrain`). Also fixed: CCD could pin a rider after a bail onto a kicker face (`BoardController.Unpin`).
- ✅ **Camera.** FOV 65° base, + speed and boost (max ~80°), 88° in IGNITE. Landing shake unchanged.

Harness: `-checks all` now also runs `surfaces` (packed, powder, ice and rail all ridden) and `landing` (tolerance edges ±1° accept/reject); 6/6 pass in ~120 s.

**Exit criteria:** a player can carve, charge, jump, and land across all four surfaces with consistent feel; wipeout triggers at the stated tolerance. 🟡 *Headless checks pass; "consistent feel" needs a windowed playtest (ice approach into `Kicker_L` is now a real bail risk at speed).*

---

## Phase 2 — Boost, tricks & I-G-N-I-T-E economy (3–4 weeks)

Goal: scoring and boost loop matches the GDD exactly, so later content can be tuned against it.

Decisions: `DECISIONS.md` D2.1–D2.7 plus the Phase 2 interpretations.

- ✅ **Boost gain.** No boost for a plain landing (D2.8); per landed trick +12 × freshness + points × 0.004, capped +45; drain −16/s; HUD shows 0–100. Shove values stay for Phase 3. Boost now only accelerates up to the top speed (it used to overshoot the soft cap by ~40 km/h).
- ✅ **Trick values.** Rotation table 500 / 1,200 / 2,200 / 3,500 / 5,000 by the larger of spin/flip, off-axis +50%; grabs 800 pts/s, tweaked 1,400 (new Tweak input `K` / `LT`); grinds 1,000 pts/s, +1× multiplier per grind link.
- ✅ **Flatland manual/press.** `I` / `M` / right stick: Nose/Tail Manual on the ground (500 pts/s, pauses the combo clock up to 3 s); Nosepress/Tailpress on rails.
- ✅ **Freshness decay.** GDD tiers, plus the 3-distinct-tricks refresh (once per combo).
- ✅ **Combo banking.** (Σ base × freshness) × chain multiplier; banks after 20 s without a trick (D2.1); lost on bail or shove.
- ✅ **I-G-N-I-T-E letters.** Letters 1–5: +2% top speed each (`TopSpeedBonus`), +35 boost. Letter 6 → IGNITE.
- ✅ **Tier-2 Ignite Uber.** Placeholder "Ignite Overdrive" for all riders, 25,000 pts, IGNITE only (D2.6). Reuses the uber spin animation.
- ✅ **Uber State.** Full meter latches; ends only on bail, shove or 15 s without an uber landing (D2.2). No uber landing cost (D2.3). Tier-1 uber 10,000 pts.
- ✅ **IGNITE mode.** Infinite boost, trail, Ignite Uber, aura (boosting within 1.5 m knocks a rival aside). *Aura is not exercised by the harness yet (rivals are rarely near the bot once IGNITE starts); verify in playtest.*

Harness: `-checks all` adds `points` (GDD table and boost amounts through `TrickSystem.TrickPoints`), `press` (manual and tweaked grab landed) and `letters` (+2% per letter 1–5); 9/9 pass in ~65–90 s.

**Exit criteria:** a scripted run hits every point value above in the harness; I-G-N-I-T-E completes once per run and grants IGNITE. ✅ *Headless. Open for playtest: score inflation (one 20 s combo at ×5 banked ~235k; Showoff target is 25k, which is Phase 4), and post-landing speed spikes up to ~195 km/h that decay within ~1 s.*

---

## Phase 3 — Rivalry & combat (2–3 weeks)

Goal: shove and grudge create the race's personality.

Decisions: `DECISIONS.md` D3.1–D3.12 plus the Phase 3 interpretations.

- ✅ **Shove split.** `Q` / `E` shove left / right; gamepad `B` + stick side (Uber moved to `U`). Tap = light, hold
  0.3 s or shove while boosting = heavy. Shove box 2.2 m lateral / 1.8 m longitudinal; both types take 35% speed. Bail
  roll: light 20%, heavy 75%. Real boost steal +10 / +25 / +50 (Nemesis).
- ✅ **Grudge meter 0–100.** `GrudgeStore` replaces `GrudgeBook`: float per (holder, target), heavy +15, light +5,
  revenge −10, saved to `persistentDataPath/save.json` (v1). Pause menu "Reset rivalries".
- ✅ **Grudge tiers.** Neutral (defensive shoves only), Annoyed (contests the target's line on straights, light shoves,
  text trash talk), Nemesis (hunts everywhere, heavy knockdowns within 3 m, +5% top speed when behind the player, red
  NEMESIS tag). AI hold grudges against each other too.
- ✅ **Nemesis reward.** Knockdown = +50 boost steal and +15,000 straight to banked score.
- ✅ **AI behavior.** Same `RiderInputSource` path as the player (ShovePressed / ShoveHeld / ShoveDir). Hits go
  through `ShoveHit` → `ShoveResult` (attacker detects, victim applies), ready for a network layer later.

Harness: `-checks all` adds `rivalry` (grudge rule table, then staged player shoves turn one AI Nemesis and a Nemesis
knockdown pays +15,000); 10/10 pass in ~105 s.

**Exit criteria:** a 6-rider race produces at least one visible Nemesis rivalry over three runs in the harness.
🟡 *Nemesis rivalry is produced in one harness run. The greybox race now has 6 riders (player + Kaito, Mira, Jax,
Sora, Rook; D3.14), but the encounters are still staged. Playtest (2026-11-19): the Nemesis tag and hunting work; AI
was too aggressive, heavy shoves felt certain and the aura was invisible, which led to D3.15–D3.17 (Neutral AI only
retaliates, heavy bail 50%, 4 m aura with callout and flash). The aura still needs a windowed check, because the
harness bot rarely reaches a rival during IGNITE.*

---

## Phase 4 — Game modes (3 weeks)

Decisions: `DECISIONS.md` D4.1–D4.6 plus the Phase 4 interpretations.

- ✅ **Race.** 8 wide (40 m) checkpoint gates between the kickers; a missed gate fades out, resets the rider 4 m
  before it and fades in over 2.0 s (AI too, without the fade). Placement decides the medal (1st Gold, 2nd Silver,
  3rd Bronze). HUD shows GATE n/8.
- ✅ **Showoff.** 2× / 3× / 5× rings off the M/L kickers and rails multiply the next trick from that jump; 8 golden
  snowflakes (+5,000). Bronze 100k / Silver 200k / Gold 400k, judged live; past the 75 s target the score loses
  1,000 pts/s. HUD: live medal, next target, time left / OVERTIME, and a score bar toward Gold with Bronze/Silver ticks.
- ✅ **Freeride.** Tap `R` / Triangle = warp to the marker (with its speed), hold = set it. No timer, no rivals.
- ✅ **Course content hooks.** `CourseLayout` asset (gates, rings, snowflakes, Showoff numbers) spawned per mode by
  `CourseContent`; nothing hand-placed in the scene.
- ✅ **Chained ubers (D4.7).** More than one uber per jump, each after the previous finishes; one letter per uber.
- ✅ **Gamepad layout (D4.6).** Shoulder grabs, D-pad air rotation, Square boost/tweak, Circle shove, Triangle
  restart, Select/Start pause menu (now with Restart and Next Mode).

Harness: `-checks all` adds `gates` (all passed + a staged miss resets to the gate) and `chain` (a clean multi-uber landing), 12/12. Separate runs:
`-mode Showoff -checks showoff,lap` (medal/overtime table, staged snowflake +5,000, ring-multiplied trick) and
`-mode Freeride -checks freeride,lap` (no rivals, warp restores position and speed). `scripts/run.sh --modes` runs all
three.

**Exit criteria:** each mode completes end-to-end (start → finish → result screen) without debug commands. ✅
*Headless. Open for playtest: ring heights and placement, gate offsets vs. the racing line, medal thresholds, and the
new gamepad layout (a grab + Square in Uber State always tries the uber once 2 m up).*

---

## Phase 5 — Progression & roster (3–4 weeks)

Decisions: `DECISIONS.md` D5.1–D5.11 plus the Phase 5 interpretations.

- ✅ **Save system.** `SaveGame`: versioned JSON (v2) with grudges, per-track best medal / score / time, beaten
  challengers and the selected rider and board. v1 files are discarded (D5.11). Harness runs stay in memory.
- 🟡 **World Circuit.** 4 tiers × 3 tracks (2 Race + 1 Showoff) in `Resources/GameData.asset`. Tier 1 has three greybox
  tracks: Summit Run (the original course), Ridge Run and Big Air Park. Tiers 2-4 are placeholders that reuse those
  scenes (D5.1). Bronze opens the next track, Bronze on all three opens the next tier, Gold on all three pays board +
  rival (D5.7). *Real mountains come in Phase 7.*
- ✅ **Roster data.** `RiderDef` assets (`Assets/Settings/Roster`): 6 starters + 4 rival challengers, stats 1-10, 3-4
  Tier-1 uber names and a signature Ignite Uber each (D5.2, D5.6). AI skill/aggression live there too.
- ✅ **Boards.** `BoardDef` assets add stat points, clamped to 1-10 (D5.5); a starter board + one per tier Gold.
- ✅ **Stat wiring.** `RiderStats` is the one stat → multiplier mapping (1 + (stat − 5) × 0.02). Speed: top speeds and
  boost accel. Edging: turn rate, edge grip, Perfect Pop window. Trick: spin/flip rate, uber duration. Toughness: push
  taken, shove bail chance, wipeout time.
- ✅ **Unlock flow.** `FrontEnd` scene (IMGUI greybox): main menu, tier map with medals and rewards, rider + board
  select with stat bars, unlock notices. Results list new unlocks; Enter returns to the tier map.

Harness: `-checks all` adds `stats` (stat curve, clamping, the cast player's top speed and uber time, 5 distinct roster
opponents, uber names from the rider) and `progress` (Tier 1 → Gold → board + challenger → beat them → playable, save
round-trip, v1 dropped, on a throwaway save). `-track t1-2` / `-track t1-3` run the new tracks.

**Exit criteria:** a new save can progress through Tier 1 to a Gold unlock; stats visibly change handling. 🟡 *Headless:
the `progress` check walks a new save to the Tier 1 Gold unlock. Open for playtest: whether ±10% stats feel different,
the new tracks' gates and rings, Showoff medal thresholds on Big Air Park, and the front end with a gamepad.*

---

## Phase 6 — Presentation & audio (3–4 weeks)

Decisions: `DECISIONS.md` D6.1–D6.9 plus the Phase 6 interpretations.

- ✅ **Audio foundation.** `Resources/GameMixer.mixer` (built by `EditorTools.MixerBuilder`): Master → Music, SFX, Wind,
  Foley. Master and music volume are exposed mixer parameters; rider/opponent levels stay per source (D6.2).
- 🟡 **Dynamic ducking.** Airborne more than 6 m above terrain blends to the Air snapshot (650 Hz low-pass on Music,
  Wind +3 dB); landing snaps back in 0.12 s (D6.3). *Rule checked headless; needs an ear in playtest.*
- 🟡 **Surface SFX/VFX.** `SfxSynth` powder hush and ice scrape loops crossfade with the packed carve; powder/ice landing
  layers, rail clatter in the grind loop, grab rustle. Landing bursts per surface and a grind spark burst (D6.1).
- 🟡 **HUD.** Bottom-centre boost arc (cyan → gold SUPERCHARGED with flame border → plasma white-blue IGNITE), trick
  ticker above it with FRESH!/STALE badges, combo score and live multiplier; race panel `1ST / 6` with ahead/behind
  time gaps; right-edge course radar with rival dots and a pulsing Nemesis skull; skull over Nemesis riders
  (D6.5–D6.8). *Needs a look at 1080p and on a 14" MacBook Pro.*
- 🟡 **Ignite visuals.** Greybox (D6.9): persistent fire trail plus rising embers in IGNITE, flickering flame behind
  each lit letter, flame bridge over the word in IGNITE. Real fire shaders wait for Phase 7.

Harness: `-checks all` adds `presentation` (mixer groups/snapshots/exposed volumes, ducking rule, freshness badges,
boost colours, split gaps, radar order, sprites, surface sounds and the D7.13 fire materials).

**Exit criteria:** HUD matches GDD §7 at 1080p and on a 14" MacBook Pro; audio ducking audible in playtest.

---

## Phase 7 — Content & art (open-ended, 6–10 weeks)

- 🟡 **Curved courses** (D7.9–D7.12). *Steps 1–7 in place: `CourseShape`, spline `CourseInfo`, `CourseGround`, curved scenery, three curved Summit tracks, `course` check (16/16 on t1-1, t1-2, t1-3). End-of-run gap fixed (box walls overlap the slab end; checked by `course`). Showoff and Freeride pass on curves. LAN re-run on the curved tracks passes (2026-11-27); open: course-feel playtest.* Order matters: each step keeps every headless check green.
  1. **Course shape data.** A `CourseShape` asset: control points along the run (distance, bend, pitch, bank, width),
     sampled into frames every 2 m (position, downhill, across, up, half-width). Shapes are generated from a seed plus
     hand-placed berms and feature zones.
  2. **Spline `CourseInfo`.** `ToLocal`/`ToWorld` along the centreline, `FrameAt(z)`, `HalfWidthAt(z)`,
     `DirectionToLocal(dir, at)`; `Downhill` becomes `DownhillAt(z)`. A straight shape must reproduce today's numbers
     (regression run before anything bends).
  3. **Callers.** Gate resets and respawn (frame at the spot), out-of-bounds by local width, AI steering relative to the
     local frame with look-ahead and a curvature feed-forward, the harness bot, Freeride and LAN spawns, board heading
     fallback, ring orientation, kicker-lip and rail lookups by distance.
  4. **Builder.** Slab as a ribbon mesh with a mesh collider, walls along both edges, surface patches as ribbon strips,
     kickers/rails/slalom gates placed with `FrameAt` inside feature zones, start and finish arches on the frame.
  5. **Scenery.** Banks and forest follow the ribbon; peaks stay put.
  6. **Summit Peaks shapes.** Author Summit Run, Ridge Run and Big Air Park curved; re-place gates, rings and
     snowflakes from frames; check ring apexes with the bot.
  7. **Checks.** New `course` check: `ToLocal(ToWorld(p)) ≈ p`, progress never decreases along the centreline, the bot
     finishes every track through every gate without a wall stall; per-track runs with `-track`. Then a playtest for
     feel: camera on berms, speed on steep pitches, AI on bends.
- 🟡 **Mountain 1 — Summit Peaks** (2 races + 1 showoff, final greybox → art pass). *Scenery and mood done: stylized
  toon-ramp shader, gradient sky with sun and clouds, bright-midday `MountainTheme`, faceted snow banks and rock ridges,
  pine forest and distant peaks generated on load (visual only), pine edge trees. Props done: snow kicker shells with
  orange edge stripes and a glowing lip, round rail pipes on posts, inflatable checkpoint/start/finish arches,
  checkered finish banner and line, torus rings, star snowflakes. Fire shaders done (D7.13): `Snowbound/Fire` for the
  IGNITE trail, embers, hand aura and light; `Snowbound/UIFire` for the lit letters, flame bridge and SUPERCHARGED
  border. Fire playtest passed 2026-11-27. Shortcuts done (D7.5): **Berm Cut** on Summit Run and **Tree Line** on
  Ridge Run, both ice tunnels with high-skill AI entry. Still to do: full mountain playtest (including the shortcuts).*
- ✅ **Display typeface and two-trick ticker** (D7.14–D7.15). `Snowbound Display` is generated from
  `scripts/font/build_display_font.py` and used by the HUD, pause menu and front end; the trick ticker shows at most
  two trick names at once.
- ✅ **Board decks** (D7.16). Five generated deck atlases and a low-poly deck mesh with raised tips; the player's
  `BoardDef` swaps the atlas. Built on the greybox rider; rider/outfit art is still the next pass.
- 🟡 **Crowd stands** (D7.19). Four bleacher stands per track on level snow shelves cut into the banks; the
  spectators are generated 2D sprite strips for now. Visual only, no colliders. *Needs a windowed look along the
  racing line.*
- 🟡 **Mountains 2–4** (Glacier Cavern, Neon Timberline, Meltdown Caldera). Each with its own surface mix, lighting,
  and ambient palette, following `MOUNTAINS.md`.
  *Glacier Cavern (D7.18): blue-ice theme, seracs, roofed caves with skylights; Ice Shelf, Crevasse Dash and Frozen
  Falls Park, with the Meltwater Line and Narrows shortcuts. Neon Timberline (D7.20): night theme, string lights, lit
  sign/lodge/gondola, rail-heavy Pine Circuit, Lumber Line and Neon Park, with The Flume and Ghost Train. Meltdown
  Caldera (D7.21): sunset/lava theme, Slush surface, fissures, steam vents and snow bridges; Lava Chute, Ash Run and
  Caldera Park, with The Fissure and The Vent. All 12 tracks are real in GameData (no placeholder scenes) and pass the
  headless `course`/`all` checks per track. Open: the windowed course-feel playtests in `HUMAN_TODO.md`.*
- ✅ **Rider art and animation** (D7.22). Board pose states for tuck, carve, brake, grind, nose/tail manual, grabs and
  wipeout; 3–4 per-rider Tier-1 uber sequences plus the signature IGNITE uber, with feet off the bindings and one
  `RiderPreview` row per uber. *Procedural pose sheets rendered headless; final mesh/rig polish is an optional art pass.*
- ✅ **Roster.** Settled by D5.2: 6 starters + 4 rival challengers.
- ✅ **Outfits.** Three shared schemes (Team/Neon/Gold), per-part textures, scarf accessory, Q/E selection, unlocked
  at tier Gold (D7.17).

Greybox geometry stays the default until a track passes playtest; the builder remains the regeneration path.

Decisions: `DECISIONS.md` D7.1–D7.19 (procedural art, Summit Peaks first, curved courses, fire shaders, one shortcut
per race track, display typeface and two-trick ticker, glacier caves and 2D crowd stands). Shortcut implementation notes
live under the Phase 7 interpretations.

**Exit criteria:** all 12 tracks real (no placeholder scenes), each passes headless checks and playtest; riders have
final poses, ubers and outfits. ✅ *Headless: all 12 tracks are real and pass `course` + the full checks (showoff parks
use `showoff,course,lap`); rider poses and ubers render in the preview sheets. 🟡 Windowed playtests in
`HUMAN_TODO.md`.*

---

## Phase 8 — Polish, performance & release (3–4 weeks)

- 🟡 **Performance targets.** *(`FramePacing` cap; a headless five-second probe now logs fps and managed heap growth as the `perf` check: 60 fps and ~244 KB growth on the reference run, with cached HUD strings.)* Still to verify on M1 base / M-series Pro/Max with Metal System Trace.
- 🟡 **Input.** Full keyboard and gamepad test pass (DualSense, Xbox controller). *Remap menu done (`D8.2`): keyboard and gamepad paths for the core actions, persisted and checked by a synthetic remapped jump. Real hardware pass stays human.*
- ✅ **Settings** (D8.1). Display (windowed/fullscreen, 720p–4K list), per-mixer-group levels (Master/Music/SFX/Wind/Foley), camera FOV and landing shake, accessibility (reduced motion, colourblind-safe boost/freshness palettes, callout subtitles), persisted in PlayerPrefs and checked by `settings`. *Audio/display feel still needs a windowed pass.*
- 🟡 **Save migration and crash soak** (D8.3–D8.4). *v1 grudge saves migrate to v2 (fixture check), unknown versions still drop; `scripts/soak.sh` runs every track and mode with exception and heap monitoring.* Final QA on macOS stays human.
- ⬜ **Universal binary build** signed and notarized for macOS.
- 🟡 **QA.** *Save migration and the headless crash soak are done; the full World Circuit run and final sign-off are human.*

Harness: `-checks all` now also runs `settings` (display/audio/camera/accessibility/persistence), `remap` (a remapped
jump drives the board), `migration` (v1/v2/v3/garbage fixtures) and `perf` (fps + heap growth). `scripts/run.sh
--modes` and `--lan` stay separate. `scripts/soak.sh` is the long cross-track/cross-mode pass.

**Exit criteria:** Universal build passes QA; notarized; 60 fps on target hardware in all four mountains.

---

## Phase 9 — Arcade feel (rework)

Goal: make the run read and feel like a golden-era arcade snowboard racer — long floaty air, loud feedback, a
personality on every rival and a reason to chase one more event. Everything below is original content; the target is
the genre's feel, never a specific game's characters, courses, music or lines.

**Already delivering the feel (keep it):** the speed model and sticky carve (75/105/135/155 km/h), charged ollies and
rails, per-rider ubers with procedural poses, I-G-N-I-T-E letters, six-rider races with shoves and grudges, FOV that
opens with speed/boost/IGNITE, the fire/particle FX, the two-trick ticker, the course radar and the medal circuit.

**Missing or too quiet (mapped to the work items):**
- Air is short and flat: air gravity 24 m/s² and a 14.5 m/s peak pop give roughly 1.5–2 s off an L kicker; rotation rate
  is constant. Item: **air fantasy**.
- Landings only split clean/bail; there is no reward for a textbook touchdown. Item: **perfect landing**.
- Camera shake is landing-only, there are no speed lines and the chase camera does not pull back in big air. Item:
  **speed feel**.
- A tweaked grab only pays at touchdown; it does not feed the meter while held. Item: **tweak boost**.
- Manuals pause the combo clock, but there is no wall-ride link and the chain is not checked. Item: **ground tricks**.
- Each rider has 3–4 uber names and poses (Phase 7), but landing the whole set means nothing. Items: **uber sets** and
  **IGNITE super state**.
- Each race track has one risky tunnel shortcut; there is no second route and no route-specific check. Item:
  **course routes**.
- Scenery is procedural but no mountain has a scripted spectacle. Item: **set pieces**.
- Rivals share four generic bark lines; rubber-banding only exists for a Nemesis. Item: **rival personality**.
- Callouts are limited to countdown/finish/Nemesis; there is no event announcer. Item: **announcer**.
- Music is a flat two-track playlist with an air low-pass; it does not react beyond ducking. Item: **reactive music**.
- HUD information is complete but static; new trick names, letters and multipliers do not punch. Item: **HUD punch**.
- The results screen shows a text score only; the run's best trick is never replayed. Item: **best-trick replay**.
- The circuit records medals, but events pay no attribute points and outfit/board/rider rewards are tier-only. Item:
  **career pass**.
- No long cross-track/cross-mode/perf regression run after the rework. Item: **regression**.
- Decisions, roadmap status, feel-test script and human-only checks need a final pass. Item: **docs**.

Status: ✅ implemented and headless-verified (2026-11-28). `checks all` passes **31/31**; all 12 tracks pass
`course,routes`; Showoff/Freeride, LAN and the 60 s soak pass. Windowed feel/audio items stay in `PLAYTEST.md` and
`HUMAN_TODO.md` until the owner's pass. Each item shipped as its own Conventional Commit.

---

## Open Decisions

These conflict between the GDD and current code. Pick one before Phase 1 ends.

Settled decisions live in `DECISIONS.md` (Phase 1: D1.x, Phase 2: D2.x).

1. ✅ **Base cruise / tuck speeds.** **Resolved: GDD values** (75 / 105 / 135 / 155 km/h) in `RiderTuning`; `ARCHITECTURE.md` updated.
2. ✅ **Freshness decay.** **Resolved: GDD tiers** (100 / 60 / 30 / 10%, 4th+ floor) in `RiderTuning.FreshnessTiers`.
3. ✅ **Boost scale.** **Resolved (D2.4):** 0..1 internally, HUD shows 0–100.
4. ✅ **Roster size for v1.** **Resolved (D5.2):** 6 starting riders + one unlockable rival per tier Gold (10 max).
5. ✅ **Audio middleware.** **Resolved (D6.2):** Unity AudioMixer.
6. ✅ **Race size.** **Resolved (D3.14):** 6 riders, player + 5 AI.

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
