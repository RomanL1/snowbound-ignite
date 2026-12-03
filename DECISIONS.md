# SNOWBOUND: IGNITE — Decisions

Owner decisions that **override** `game_design_document_snowbound_ignite.md` (GDD) and `ROADMAP.md`. When the GDD, the
roadmap and this file disagree, this file wins. Add new decisions at the end of their phase; don't edit old ones
silently. Mark a superseded one ~~struck through~~ with a pointer to its replacement.

Values are tuning defaults; the live numbers sit in `RiderTuning` (`Assets/Settings/RiderTuning.asset`) or on
`Rider.prefab`.

---

## Phase 0

- **D0.1 Speeds.** GDD speed targets: 75 cruise / 105 tuck / 135 boost / 155 IGNITE km/h.
- **D0.2 Freshness tiers.** GDD tiers 100 / 60 / 30 / 10% (4th+ floor).

## Phase 1 (2026-11-19)

- **D1.1 Tuck drag.** The 105 km/h tuck top speed wins over the GDD's "−35% drag". Tuck drag is derived from the speed
  targets (~−49%).
- **D1.2 Ollie charge.** Keep the timed sweet-spot curve instead of the GDD's linear 0.45 s charge: ×1.5 held, ×3.3
  Perfect Pop at 0.66 s. Pop = 8 m/s × √multiplier (Perfect Pop = 14.5 m/s).
- **D1.3 Landing tolerance.** (Playtest, 2026-11-21, overrides GDD ±35° / ±40°.) Bail only when the board's up is more
  than ~~30°~~ 40° (D12.4) off the ground normal (pitch/roll). Yaw never bails: straight, fakie or sideways all land clean. A
  sideways board loses speed: `SidewaysLandingSpeedLoss` (40%) × sin(yaw), so 90° loses 40%, 30° loses 20%. ~~The 2.5 m
  landing assist stays.~~ (Superseded by D12.3.) Touching down with grab held, or mid-uber, always bails (no assist either).
- **D1.4 Gravity.** GDD 35 m/s² = grounded stick force, 24 m/s² = air gravity. Slope gravity stays 22 m/s².
- **D1.5 Rotation rates.** 540 / 480 °/s are base rates, scaled by √charge multiplier.
- **D1.6 Greybox surfaces.** Powder band 545–665 m; ice strip before `Kicker_L` (900–978 m).
- **D1.7 Surface feedback.** Phase 1 ships physics plus placeholder particles. Surface audio is Phase 6.
- **D1.8 Rails.** GDD rail values: 0.15× drag, 105% top speed.
- **D1.9 Greybox course.** 1520 m long, 9 kickers (S, S, M, M, M, L, M, L, L) about 150 m apart, starting at 220 m.

## Phase 2 (2026-11-19)

- **D2.1 Combo window.** 20 s of riding without a new trick (overrides GDD 1.2 s). Bails and shoves still lose the combo
  at once.
- **D2.2 Uber State.** A **full** boost meter is required once to enter Uber State. After that it ends **only** on a bail,
  a shove, or 15 s without landing an uber trick (a full meter also restarts that clock). The meter level doesn't
  matter (overrides GDD "as long as Boost ≥ 25%").
- **D2.3 No uber landing cost.** Landing an uber costs no boost (the old −25 is removed).
- **D2.4 Boost scale.** Meter stays 0..1 internally; the HUD shows 0–100. GDD amounts convert ÷100.
- **D2.5 New inputs.** Add Tweak and Flatland Press now.
  - Tweak (hold while grabbing → tweaked grab): keyboard `K`, gamepad `L2`/`LT`. *(The GDD gives no binding.)*
  - Press: keyboard `I` (nose) / `M` (tail), gamepad right stick up / down (GDD §6).
- **D2.6 Tier-2 Ignite Uber.** One placeholder signature uber ("Ignite Overdrive") for every rider until the Phase 5
  roster exists. While IGNITE is active, the uber button performs it.
- **D2.7 GDD values first.** Adopt GDD point values and boost rates as written; rebalance in playtest.
- **D2.8 Only tricks refill boost.** (Playtest, 2026-11-19.) A plain jump or landing gives no boost (overrides GDD +10).
  Each landed trick, grind or manual gives +12 × freshness, plus points × 0.004, capped at +45 per landing. A fresh 360
  gives about +17; a stale 4th repeat gives about +1, so spamming one small trick doesn't refill the meter.

### Phase 2 interpretations (where the GDD is ambiguous)

Implementation choices made without an explicit owner call. Change them here if they're wrong.

- **Rotation points.** One GDD table entry per landing, by the larger of spin or flip degrees (180°: 500, 360°: 1,200,
  540°: 2,200, 720°: 3,500, 900°+: 5,000). Spin and flip together (off-axis) earn +50%.
- **Grab points.** 800 pts/s (tweaked 1,400 pts/s), no flat base. Minimum hold 0.15 s.
- **Trick boost.** Paid per landing instead of at bank time (the 20 s window would delay it): landed points × 0.004,
  capped at +45. Grinds use the same rule. *(D2.8 adds a flat +12 × freshness.)*
- ~~**Clean landing boost.** +10 for a clean landing with no trick, only after ≥ 0.6 s of air, so ollie spam doesn't
  refill the meter.~~ Superseded by D2.8: no boost without a trick.
- **Grind multiplier.** Each grind adds +1.0 to the combo multiplier (other tricks +0.5). Cap ×5.
- **Flatland press.** Holding Press on the ground starts a Nose/Tail Manual. It pauses the combo window for up to 3.0 s
  and scores 500 pts/s (no GDD value). Holding Press while grinding names the grind Nosepress / Tailpress.
- **Freshness refresh.** The 3rd distinct trick in a combo lowers the repeat count of every trick **not** in that combo by
  one tier. Once per combo.
- **Letter bonus.** Each letter 1–5 gives +2% top speed (all caps and drag targets) and +35 boost on that landing.
- **Tier-1 uber.** 10,000 base points. It keeps the single uber button; the GDD's "uber modifier + grab" is not required.
- ~~**IGNITE aura.** In IGNITE, boosting into a rival within 1.5 m knocks them aside like a shove (1 s cooldown per victim).
  It gives no boost and records no grudge.~~ Superseded by D3.17.

## Phase 3 (2026-11-19)

- **D3.1 Shove controls.** Separate Shove Left / Shove Right, as in the GDD: keyboard `Q` / `E`. Gamepad: `B` / `Circle`
  plus left stick left/right picks the side; with no stick input it shoves toward the nearest rival. `F` and `LB` no
  longer shove.
- **D3.2 Uber key.** Uber moves from `E` to `U` on the keyboard. Gamepad stays `Y` / `Triangle`.
- **D3.3 Shove effects.** Both shove types keep the 35% speed loss for the victim. Light (tap): 3.5 m lateral push.
  Heavy (hold 0.3 s, or shove while boosting): stronger push. Range 2.2 m lateral / 1.8 m longitudinal (GDD).
- ~~**D3.4 Shove bail chance.** Every landed shove rolls for a forced wipeout: light 20%, heavy 75% (overrides the GDD's
  "heavy always knocks down").~~ Heavy changed to 50% by D3.16; light stays 20%.
- **D3.5 Boost steal.** Real steal: the attacker gains and the victim loses the same amount (victim floors at 0).
  Light +10, heavy +25, Nemesis knockdown +50.
- **D3.6 Grudge gain.** Grudge is a 0–100 float. Heavy shove +15, light +5, added to the victim's grudge against the
  attacker.
- **D3.7 Revenge.** When a rider knocks down the target of its grudge, its grudge against that target drops by 10. No
  passive decay.
- **D3.8 AI vs AI.** AI riders shove each other and hold grudges against each other, using the same gain, revenge and
  tier rules.
- **D3.9 Save file.** Grudge moves from PlayerPrefs to a small versioned JSON save in `Application.persistentDataPath`
  (grudge only for now; Phase 5 extends it). The pause menu gets "Reset rivalries". Harness runs stay in-memory.
- **D3.10 Nemesis reward.** Knocking down a Nemesis (an AI at grudge ≥ 70 against you) adds 15,000 points straight to
  the banked score with a "NEMESIS DOWN" callout. Not multiplied, doesn't touch the combo.
- **D3.11 Trash talk.** Annoyed and Nemesis AI show short HUD text callouts (rider name + line, ~2 s, rate-limited) until
  Phase 6 voice audio.
- **D3.12 Network-ready, not networked.** No multiplayer now, but hits go through events: the attacker's side detects a
  hit and sends it, the victim's side applies push, bail roll, steal and grudge. Rider state stays in plain data so
  netcode can slot in later.

### Phase 3 interpretations

- **Steal and grudge follow the hit type, not the bail roll.** A heavy shove that doesn't bail still steals 25 and
  adds 15 grudge. A light shove that bails stays light (+10, +5). The Nemesis reward needs an actual wipeout.
- **Tiers apply per pair.** Neutral / Annoyed / Nemesis (0–29 / 30–69 / 70–100) are judged from an AI's grudge toward
  its current target, whether that's the player or another AI. The red skull and the +5% rubber band only apply against
  the player.
- **Push strength.** The GDD's 3.5 m light push is a sideways speed: light 6 m/s, heavy 10 m/s
  (`LightShovePush` / `HeavyShovePush`). Tune in playtest.
- ~~**Neutral AI.** Shoves a rider inside its shove box at about 0.3/s × (0.5 + base aggression). Annoyed AI shove their
  target at 1.2/s.~~ Superseded by D3.15; Annoyed AI still shove their target at 1.2/s. "Straightaway" = no kicker lip within 30 m ahead.
- **Trash talk.** Shown only for lines aimed at the player, one at a time, at most one line per AI every 10 s.
- **Nemesis icon.** Red "NEMESIS" text tag over the rider until there's skull art (Phase 6).
- **Player grudge.** Only AI hold grudges; shoving the player adds nothing to a player-side grudge.
- ~~**D3.13 Circuit stays Race → Showoff.** (2026-11-19.) The greybox World Circuit keeps two events instead of the
  GDD's 2 races + 1 showoff per tier.~~ Superseded by D5.1. Showoff stays solo (GDD §5.3); its countdown and HUD say
  "SOLO" so the empty course is expected.
- **D3.14 Race size.** (2026-11-19.) Races run 6 riders: the player plus 5 AI (GDD §5.2). The greybox adds Sora
  (cyan, skilled, calm, wide right lane) and Rook (orange, aggressive, center lane, starts behind the player).

### Phase 3 playtest (2026-11-19)

- **D3.15 Neutral AI never starts a shove.** (Playtest: 7 unprovoked shoves in one race felt too aggressive.) A Neutral
  AI only shoves a rider that shoved it within the last 3 s (`RetaliateWindow`), at 1.0/s × (0.5 + aggression)
  (`DefensiveShoveRate`). Annoyed and Nemesis AI start shoves against their grudge target only, never at bystanders.
  Consequence: AI-vs-AI grudges (D3.8) only grow from fights the player starts, because no AI throws the first shove.
- **D3.16 Heavy shove bail 50%.** (Playtest: 75% felt like "always".) Light stays 20%.
- **D3.17 IGNITE aura.** (Playtest: not noticeable.) Range 4 m, heavy-shove push (10 m/s), 50% bail chance, 1 s
  cooldown per victim. Still no boost steal, no grudge and no Nemesis reward. The player sees an "IGNITE KNOCK" /
  "IGNITE KNOCKDOWN" callout, and the victim flashes ember for 0.5 s.
- **D3.18 IGNITE look and boost.** (Playtest, 2026-11-21.) The IGNITE aura is shown as both hands glowing ember and
  leaving fire trails, for as long as IGNITE lasts; the board no longer glows. It is drawn on every rider, so AI rivals
  and the LAN partner show it too (the IGNITE flag rides in the LAN state packet). IGNITE no longer boosts by itself:
  the 155 km/h cap, the board fire trail, the boost sound and the wide FOV need Boost held (the meter stays locked full).
- **D3.7 kept.** A Nemesis that knocks the player down loses 10 grudge and can drop back to Annoyed, which hides the
  NEMESIS tag. Intended: the knockdown settled its grudge.

## Phase 4 (2026-11-19)

- **D4.1 LAN 1v1 mode.** A fifth mode, **LAN**, joins the `Tab` cycle (World Circuit → Race → Showoff → Freeride →
  LAN). It runs Race rules for two human riders, no AI. Peers find each other by UDP broadcast on port 47777 (no
  lobby, no IP entry; `-lanpeer <ip>` adds a unicast target for networks that drop broadcast). The first other copy
  heard becomes the partner; the lower session id hosts and starts the countdown once both scenes are loaded.
  `R` / `Enter` after the finish restarts both machines; `Tab` leaves LAN and tells the partner.

- **D4.2 Showoff medals.** (2026-11-20.) Per-course thresholds in the course layout: Bronze 100,000 / Silver 200,000 /
  Gold 400,000 for the greybox (a strong playtest run scored ~403k). Target time 75 s; finishing later costs 1,000
  points per whole second (GDD §5.3), shown live as OVERTIME. The medal is judged live on the penalised score and fixed
  at the finish. Replaces the old 25,000-point and ×3 best-multiplier targets. Circuit points: 10 / 20 / 30 per medal
  in both Race and Showoff.
- **D4.3 Multiplier rings.** Flying through a 2× / 3× / 5× ring multiplies the points of the next trick or grind scored
  from that jump. It's lost on any landing (plain landings too) and on a bail. Each ring works once per run.
  Playtest (2026-11-20): only a good jump should reach a ring, and higher multipliers are smaller. Rings sit at the
  apex of a good pop: M kickers ~12-13.5 m up at lip+33 m, L kickers ~17-17.5 m at lip+38 m, and past each rail
  ~6-6.5 m up 16 m after the end (needs a charged ollie off the rail). Radius 2× 3.5 m, 3× 2.5 m, 5× 1.75 m.
- **D4.4 Race checkpoints.** 40 m wide gates, one between each pair of kickers from 345 m on (8 on the greybox), offset
  up to ±10 m. Crossing a gate's line outside it freezes the rider for 2.0 s: fade to black, reset 4 m before the
  gate's centre, fade in, leave at 15 m/s. AI riders follow the same rule (no fade) and steer into the next gate from
  120 m out.
- **D4.5 Freeride markers.** In Freeride, Restart becomes the marker key: tap = warp to the marker (with the speed and
  heading it was set with; no marker = the start), hold 0.5 s = set the marker (on the ground only). The marker lasts
  until you leave Freeride. Restart is in the pause menu.
- **D4.6 Gamepad layout.** (Supersedes the gamepad parts of D2.5, D3.1 and D3.2.)
  - L-stick: steer; while holding Jump it only sets up the trick (like WASD). D-pad: spin and flip in the air. Both
    rotate in the air.
  - Cross: jump. Square: boost on the ground, tweak in the air. Circle: shove (tap light, hold heavy, L-stick picks the
    side). Triangle: restart (Freeride: warp / set marker).
  - Grabs on the shoulders: L1 Melon, R1 Indy, L2 Tailgrab, R2 Nosegrab, L1+R1 Method, L2+R2 Double Heelgrab.
  - Uber: grab + tweak while in Uber State (keyboard: `U`, or `J` + `K`). In Uber State a grab + tweak always tries the
    uber once you're 2 m up, so a tweaked grab is only possible after the uber or below 2 m. An uber started too low
    can bail.
  - R-stick up/down: nose/tail press. Select or Start: pause menu (it gains Restart and Next Mode). Keyboard unchanged
    apart from `J` + `K` for the uber.

- **D4.7 Chained ubers.** (2026-11-20.) Several ubers per jump, one after another: each runs its full 0.75 s, and an
  uber press during one queues the next, which starts as soon as it finishes (if you're still in Uber State and 2 m
  up; otherwise the queue is dropped). Holding grab + tweak starts only the first; each further uber needs a fresh
  press. Every uber scores in full (10,000 / 25,000 in IGNITE), names chain ("Supernova Spin + Phoenix Flip + ..."),
  and each Tier-1 uber landed lights one I-G-N-I-T-E letter (owner call: per uber, not per landing). Landing during an uber still bails. AI riders stay at
  one uber per jump.

### Phase 4 interpretations

- **Netcode.** Each machine is authoritative over its own rider and streams its inputs + position/velocity/state at
  30 Hz. The partner's rider is simulated locally from those inputs and blended toward the received state (snap past
  5 m). Bails replicate through the state. Good enough on a LAN; not built for internet latency.
- **Shoves over the network.** Shoves and IGNITE aura knocks on the partner go out as `ShoveHit` and resolve on the
  partner's machine, which replies with `ShoveResult` (D3.12). No grudge or Nemesis between human players.
- **Result.** Each side reports its own finish time; the faster time wins on both screens, even if its message
  arrives late.
- **Partner body.** The greybox reuses the first AI rider (Kaito, yellow) as the partner's body, labelled P2. Host
  starts on the left lane, guest on the right.
- **Course data.** Gates, rings, snowflakes and the Showoff numbers live in a `CourseLayout` asset
  (`Assets/Settings/GreyboxCourse.asset`). The greybox builder creates it once; after that the asset is the source of
  truth. Gates are judged by course-frame position, not colliders, and rings and snowflakes are sweep tests, so none of
  them can be hit like a wall.
- **Golden snowflakes.** +5,000 straight into the banked score (like the Nemesis bonus), once each per run. 8 on the
  greybox, above rails and kickers and along the course edges.
- **Missed-gate reset.** The pending combo is kept. Rider respawns (stuck or out of bounds) put the rider at x = 0,
  which lies inside every greybox gate.
- **Freeride HUD.** No run timer; the mode panel shows the marker keys.

## Phase 5 (2026-11-20)

- **D5.1 Tracks.** The greybox builder generates three Tier-1 (Summit Peaks) tracks: 2 Race + 1 Showoff, each with its
  own kicker/rail layout and `CourseLayout`. Tiers 2–4 (Glacier Cavern, Neon Timberline, Meltdown Caldera) appear on
  the tier map with placeholder tracks until Phase 7. Supersedes D3.13: the World Circuit follows the GDD's
  2 races + 1 showoff per tier.
- **D5.2 Roster.** 6 starting riders (the current Kaito, Mira, Jax, Sora, Rook plus one more), and one unlockable
  rival challenger per tier Gold (10 riders at most). Resolves ROADMAP Open Decision 4.
- **D5.3 Rider choice.** The player picks any unlocked rider and board. AI opponents come from the rest of the roster
  (5 per race) and use the same stat math as the player.
- **D5.4 Stat range.** Each 1–10 stat maps to a multiplier around the current tuning, about ±10% across the range
  (stat 5 ≈ today's feel). All stat math lives in one place.
- **D5.5 Boards.** Boards add or subtract stat points (e.g. Edging +2 / Trick −1); the sum is clamped to 1–10 before
  the stat → multiplier mapping. One starter board, plus one board per tier Gold.
- **D5.6 Per-rider ubers.** Each rider's data holds 3–4 Tier-1 uber names and one named signature Ignite Uber
  (replacing the shared "Ignite Overdrive" of D2.6). Points stay 10,000 / 25,000; all riders keep the shared
  placeholder animation until Phase 7 art.
- **D5.7 Unlocks.** Bronze on a track unlocks the next track in the tier. The next tier opens when all three tracks of
  the current tier have at least Bronze. Gold on all three pays the tier reward (board + rival challenger).
- **D5.8 Outfits deferred.** No outfits in Phase 5; they arrive with rider art in Phase 7.
- **D5.9 Rival challengers.** A tier Gold adds that tier's rival to the next tier's races as an AI opponent, with a
  callout. Beating them in a race (finishing ahead) makes them playable.
- **D5.10 Front end.** A new FrontEnd scene holds the tier map, track select, rider + board select and unlock
  notifications, and loads the track scenes. The `Tab` mode cycle stays as a dev shortcut.
- **D5.11 Save v2.** `save.json` moves to version 2 with grudges, per-track best medal / score / time, unlocks and the
  selected rider and board. Version 1 files are discarded, not migrated (dev data only). Settings stay in PlayerPrefs.
  Circuit points are derived from best medals.

### Phase 5 interpretations

- **Stat curve.** Multiplier = 1 + (stat − 5) × 0.02 (stat 1 = 0.92×, 10 = 1.10×). Toughness inverts where lower is
  better (knockback taken, bail chance, wipeout time).
- **Tier-4 rival.** Meltdown Caldera has no next tier, so its Gold rival becomes playable at once.
- **Stat effects.** Speed scales every top speed and boost acceleration. Edging scales turn rate and edge grip (carve
  radius, ice grip) and widens the Perfect Pop window (ollie stability). Trick scales spin/flip rate and shortens the
  uber (0.75 s ÷ Trick). Toughness lowers shove push taken, shove bail chance and wipeout time; it doesn't add push to
  your own shoves. The IGNITE aura's bail chance ignores Toughness.
- **Roster.** Six starters: Kaito, Mira, Jax, Sora, Rook and the new **Nova** (magenta, trick specialist). Every starter
  has 22 stat points. Rival challengers have 24: Blaze (Tier 1 Gold), Frost (Tier 2), Volt (Tier 3), Onyx (Tier 4).
  Stats, uber names and AI skill/aggression are in `Assets/Settings/Roster/Rider_*.asset`.
- **Boards.** Standard (starter, no modifiers), Ice Blade (Edging +2, Trick −1, Tier 1), Rocket (Speed +2, Edging −1,
  Tier 2), Spin Deck (Trick +2, Toughness −1, Tier 3), Tank (Toughness +2, Speed −1, Tier 4). AI riders use Standard.
- **Field.** The 5 AI are, in order: challengers debuting in this tier, then starters, then other unlocked challengers,
  never the player's own rider. A body's lane and spawn spot stay with the body. Skill and aggression come with the rider.
  The player keeps the id "Player" for grudges, whichever rider they pick.
- **Beating a challenger.** The challenger is still on the course when the player finishes a World Circuit race. Quick
  modes record nothing.
- **Placeholder tiers.** Tiers 2-4 reuse the three Tier-1 scenes under their own track ids and names, so their medals
  are separate.
- **Front end.** Main menu: World Circuit, Quick Race, Showoff, Freeride, LAN 1v1, Quit. Every mode goes through rider +
  board select, and the pick is saved. Esc / Circle goes back; on the main screen, Esc opens the settings/pause menu,
  which gains MAIN MENU. Finishing a circuit event returns to the tier map (any unlock notices first). Harness and LAN
  command lines skip the front end (`-track t1-2` picks the track, `-rider` / `-board` the loadout; default: first
  starter on Standard).

## Audio mix (2026-11-21)

- **Music.** `Carve the Ridge` and `Frozen Starting Gate` (`Assets/Resources/Music/`, streamed) play during runs in
  every mode: shuffled once per launch, then back to back, looping. ~~Race music keeps going across restarts.~~
  Superseded by D6.10: race music stops at the finish line and the current track starts again from its top on each run
  (re)load. Any clip dropped into that folder joins the playlist.
- **Menu music.** The front end loops `Summit Breath` (`Assets/Resources/MenuMusic/`); it crossfades with the race
  playlist on scene changes.
- **Pause.** The pause menu silences everything, music included; music resumes where it stopped.
- **Audio page.** The pause menu's VOLUME row became AUDIO, a sub page with MASTER, MUSIC (on/off), MUSIC VOLUME,
  YOUR RIDER and OPPONENTS, each 0–100% in 10% steps, saved in PlayerPrefs. Defaults: master 80%, music 60%, your
  rider 100%, opponents 60% (rival board/snow sounds sit below the player's own). Countdown cues follow master only.

## Phase 6 (2026-11-21)

- **D6.1 Sound source.** Surface sounds (powder hush, ice scrape, rail clatter, grind) extend `SfxSynth`: generated in
  code, no clip assets. Real recordings can replace recipes later.
- **D6.2 Audio middleware.** Unity AudioMixer (resolves ROADMAP Open Decision 5). One mixer asset with Music, SFX, Wind
  and Foley groups; the Audio page's master and music sliders drive mixer group volumes. YOUR RIDER / OPPONENTS stay
  per-source gains, since both feed the same groups.
- **D6.3 Air ducking.** An "Air" mixer snapshot puts a low-pass on the Music group; the rider's height above terrain
  over 6 m blends into it, landing blends back to the default snapshot (music at 100%). Wind and grab foley stay
  unfiltered.
- **D6.4 Voice.** No voice in Phase 6. Announcer callouts and trash talk stay HUD text (D3.11) until real recordings
  exist.
- **D6.5 Boost gauge.** Moves to the GDD layout: curved arc at bottom-center, trick ticker directly above it. Colors:
  cyan (0–99), blazing gold (100, uber ready / SUPERCHARGED), plasma white-blue (IGNITE). The right-hand column keeps
  the IGNITE arc and combo/uber timers.
- **D6.6 Radar.** The top-right "elevation radar" is a vertical course-progress strip: start at the top, finish at the
  bottom, the player and every rival placed by course progress. The Nemesis icon pulses red.
- **D6.7 Splits.** Race top-left shows `1st / 6` plus time gaps to the riders ahead and behind (`+1.4 / -0.8`),
  estimated from course-distance gap ÷ current speed.
- **D6.8 Nemesis skull.** A code-generated skull sprite, pulsing red, replaces the "NEMESIS" text tag over the rider
  and marks the Nemesis on the radar. Swappable for art in Phase 7.
- **D6.9 Fire visuals.** Greybox procedural only: particles plus animated color, scale and glow from code for the
  IGNITE trail, lit letters, the flame bridge across the finished word and the SUPERCHARGED border. No custom shaders
  or textures; real fire shaders wait for the Phase 7 art pass.
- **D6.10 Finish-line crowd.** (Playtest, 2026-11-27.) The player's finish plays a 2D crowd cheer with the `FINISH!`
  cue. Race music fades out at the finish and restarts from the top of the current track when the run reloads or
  retries (supersedes "race music keeps going across restarts"). The cheer is synthesized in `SfxSynth` like the other
  placeholder SFX.
- **D6.11 Boost audio.** (Playtest, 2026-11-27.) The boost loop adds a bright turbine whine and jet hiss above the wind
  band, plus a short engage whoosh when boost starts. Pressing boost with an empty meter, or running dry while holding
  it, plays a dry click/puff; that cue is player-only.

### Phase 6 interpretations

- **Height above terrain** for ducking is a downward raycast from the rider against the course, not height above the
  takeoff point. Blend times and the low-pass cutoff are starting values to tune by ear (Phase 6 playtest).
- **Ducking hold.** Once ducked, the music stays muffled for the rest of that airtime, even below 6 m; touchdown, a grind
  or a wipeout releases it (0.35 s in, 0.12 s out). The Air snapshot also lifts Wind by 3 dB so the rush takes over.
- **Freshness badges.** FRESH! at 100% (first use), nothing at 60%, STALE at 30% and the 10% floor. The ticker keeps
  landed tricks with points and badge, then the live trick, then combo score and multiplier; it clears when the combo
  banks or is lost, and shows at most two trick names at once (D7.14).
- **Layout.** With the boost bar gone the right column holds only the letter arc and timers (timers widened to 144 px).
  The radar strip sits on the right edge, 560 px tall; rivals are dots in their rider colour, the player a larger
  white dot. The ESC hint moved to top-centre because bottom-centre is the boost arc. Speed stays bottom-left and score
  top-right, as before Phase 6.
- **Splits** compare against every active rival's course progress, finished ones included; `--` when nobody is ahead
  or behind. Speed is floored at 5 m/s for the estimate.
- **IGNITE trail** now burns the whole time IGNITE is active (GDD §1.1 "persistent"), wider while boosting; before it
  only showed while boosting.

---

## Phase 7 (2026-11-21)

- **D7.1 Art source.** Stylized procedural: all art is generated in code (low-poly meshes, Shader Graph/HLSL
  materials, procedural terrain, sky and fog). No imported models or textures; the builder stays the regeneration path.
  Real fire shaders (D6.9) and the Nemesis skull art (D6.8) come from this pass.
- **D7.2 Order.** Summit Peaks goes first, all the way to final quality (art, lighting, fire shaders), as the template.
  Mountains 2–4 follow.
- **D7.3 Mountain identity.** Each mountain has its own surface mix plus one signature feature: Summit Peaks packed +
  powder; Glacier Cavern heavy blue ice + a cave section; Neon Timberline trees + night rails; Meltdown Caldera
  melting slush and lava-lit gaps.
- **D7.4 Lighting.** One mood per mountain: Summit bright midday, Glacier cold blue with a cave interior, Neon
  Timberline night with neon lights, Caldera sunset with lava glow.
- **D7.5 Shortcuts.** Each race track gets one risky shortcut (tunnel or cliff line), faster but harder. Only
  high-skill AI takes it.
- **D7.6 Ubers.** Each rider's 3–4 Tier-1 uber names get their own pose sequence in `RiderPoses` (feet off the
  bindings, board held or spun), checked in the `RiderPreview` sheets. Replaces the shared placeholder of D5.6.
- **D7.7 Outfits.** Cosmetic only: 2–3 colour schemes plus accessories (helmet, scarf) per rider, unlocked by tier
  Gold. Resolves D5.8.
- **D7.8 Exit criteria.** All 4 mountains × 3 tracks are real (no placeholder scenes), each passes the headless checks
  and a playtest, and riders have their final poses, ubers and outfits.
- **D7.9 Curved courses.** (2026-11-22.) Courses bend: long sweeping turns (radius ≥ 150 m, ≤ 60° per bend) plus
  1–2 tighter banked berms per race track (radius ≥ 60 m), where the slope tilts into the turn.
- **D7.10 Steepness changes speed.** Pitch varies from 8° to 24° along a course. Physics decides: the existing drag
  model already makes steep pitches faster and flats slower. The GDD speeds (75 / 105 / 135 / 155 km/h) hold at the
  15° reference pitch (`RiderTuning.ReferenceSlopeDeg`).
- **D7.11 Width varies.** The run is 35–80 m wide, as data along the course: narrow chutes for shove fights, wide
  bowls around kicker sections.
- **D7.12 Rollout.** One spline course system for every track; a straight course is a spline with no bends. All three
  Summit Peaks tracks are rebuilt curved and their layouts re-placed. LAN was re-run on the curved tracks
  (2026-11-27): both copies pair, race and trade a shove, `RESULT PASS`.
- **D7.13 Fire shaders.** (2026-11-27.) Replaces the D6.9 greybox fire with two procedural HLSL shaders (no
  imported fire textures):
  Snowbound/Fire (alpha-blended ribbon, particle and aura-shell modes) for the IGNITE board trail, hand trails,
  embers and hand aura, plus a short-range point light; Snowbound/UIFire (alpha-blended, sprite-mask) for the
  I-G-N-I-T-E letter tongues, flame bridge and SUPERCHARGED boost border. Materials live in Resources/FX so the
  shaders stay in player builds; the code-drawn HUD sprites remain as masks. Alpha rather than additive keeps the
  orange/red hue readable over bright snow.
- **D7.14 Trick ticker limit.** (2026-11-27.) At most **two trick names** are visible at once: the live trick plus the
  most recent landed trick, or the two most recent landed tricks between tricks. The combo score and multiplier still
  follow. Supersedes the "last 4 tricks then the live trick" note in the Phase 6 interpretations.
- **D7.15 Display typeface.** (2026-11-27.) HUD, pause menu and front end text use **Snowbound Display**
  (`Assets/Resources/Fonts/SnowboundDisplay.ttf`), a chiselled all-caps display face generated from
  `scripts/font/build_display_font.py`; lowercase maps to capitals. `GameFont` loads it and falls back to
  `LegacyRuntime.ttf` only when the asset is missing. The TTF ships with the project because Unity imports it as the
  runtime font. First pass; tune the glyphs/weight in a windowed run.
- **D7.16 Board deck art.** (2026-11-27.) The five boards get generated deck atlases instead of flat colours.
  `scripts/art/build_board_textures.py` draws one 1024² atlas per board (top, base, rail strip) with procedural
  shapes + Snowbound Display names and writes `Assets/Resources/Textures/Boards/<id>_atlas.png`; the script owns
  the PNGs and their `.meta`, so they stay reproducible. This is the D7.1 interpretation for boards: no imported or
  third-party art, only generated committed textures. `BoardArt` replaces the prefab's board cube at runtime with a
  low-poly deck (raised tapered tips, chamfered rails) whose UVs index the atlas; `Session.Cast` swaps the atlas with
  the player's `BoardDef` and falls back to the def colour when the art is missing. The board mesh stays in the
  board transform's unit space, so the existing foot/hand grab points still work; `RiderVisual.OnBoard` adds the tip
  rise so nose/tail grabs touch the raised deck.
- **D7.17 Outfit art and selection.** (2026-11-27.) Implements D7.7 with three shared schemes: **Team** (free),
  **Neon** (Gold on tier 1) and **Gold** (Gold on tier 2). `OutfitDef` assets live in `Resources/Outfits`; Team keeps
  the rider's identity jacket and helmet, while Neon and Gold lead with the scheme's jacket colour and blend the
  rider colour into the helmet. Each sets pants/goggles/scarf colours, picks a tileable texture per part, and may
  add the scarf accessory. `RiderOutfit` applies the scheme to the part materials; `RiderVisual` builds a hidden
  scarf (neck gaiter + tail) under the upper-body pivot, and the pose preview applies Team in edit mode, or the
  scheme passed with `-outfit` (Session.Cast never runs there). `SaveData.SelectedOutfit` persists the player's
  pick; the front-end rider screen has a Q/E (LB/RB) outfit row and marks locked schemes; AI riders cycle all
  three. Textures are generated by `scripts/art/build_rider_textures.py` (procedural, D7.1) and committed.
  Shared schemes with per-rider helmet/identity tinting satisfy D7.7's 2–3 colour schemes plus accessory; bespoke
  per-rider outfits and the final rider mesh/poses remain optional later art passes.
- **D7.18 Glacier Cavern.** (2026-11-27.) The second mountain follows `MOUNTAINS.md`: a cold blue ice shelf that
  descends into roofed cave sections. Three tracks replace the Tier-2 placeholders: **Ice Shelf** (Race),
  **Crevasse Dash** (Race) and **Frozen Falls Park** (Showoff), each a `CourseShape` with two race shortcuts
  (**Meltwater Line**, **The Narrows**). The cave is a **fully roofed visual shell** (`CourseGround.Caves`, no
  collider) with skylight openings, icicles and cool point lights, so the chase camera stays inside; the floor,
  gates and respawns are the normal course. `MountainTheme` gains a `Style` (Summit, Glacier, Neon, Caldera) and an
  `Ice` colour; `MountainScenery` adds jagged seracs on the banks for the Glacier style. Theme-dependent materials
  and the pine mesh are now per-theme assets (`Snow_GlacierCavern`, `Pine_GlacierCavern`, ...) so rebuilding one
  mountain cannot change another. Generated checkpoints shift out of a shortcut's lane and merge. The builder points
  GameData's Glacier tracks at the new scenes and clears their placeholder flag; Neon and Caldera stay placeholders
  until their own passes. Slush and the Caldera gaps are not decided here.
- **D7.19 Crowd stands.** (2026-11-27.) Each track generates four bleacher stands along the banks, alternating
  sides and spaced from ~12% to ~92% of the course, always on a straight or the outside of a bend so the near band is
  full width. `MountainScenery` cuts a level snow shelf into the bank for each stand (blended at the edges), places a
  simple stepped stand block, and puts the spectators on it as **2D sprite strips** for now (three generated crowd
  textures, one card per row, no imported art). The stands and crowds are visual only, with no colliders; pines and
  glacier seracs skip their footprints. Crowd audio is still the finish-line 2D cheer (D6.10); proximity cheers are a
  later pass. This is the placeholder crowd pass, not final 3D spectators.

### Phase 7 interpretations

- **Scenery is generated on load, not saved.** `MountainScenery` (on the Course object) builds the banks, ridges,
  forest and peaks from the track's seed and `MountainTheme` when the scene loads, so the repo carries no large mesh
  assets. It has no colliders; the slab, invisible walls and edge-tree trunks stay the gameplay geometry. It skips
  itself without a GPU, so headless checks run unchanged.
- **Walls are invisible.** The side, back and end walls keep their colliders but lose their renderers; the snow berm
  of the scenery shows where the run ends.
- **Themes are assets.** `Assets/Settings/Themes/<Mountain>.asset` holds the sun, sky, fog, ambient and scenery
  palette. The builder bakes lighting, fog and sky into the scenes; tune the asset, then rebuild the scenes.
- **Linear vertex colours.** The palette is authored in sRGB like material colours and converted to linear before it
  goes into the vertex colours.
- **Track preview.** `TrackPreview` renders each track from four views headless (GPU, no window), the track-art
  counterpart of `RiderPreview`.
- **Props keep their colliders.** Kicker shells, rail pipes and arches only replace the look: kickers still collide
  with the unit wedge, rails grind on the same segment, checkpoint arches span the same gate width (now 7.5 m tall)
  and have no colliders. Kicker edges carry orange stripes so the take-off reads against white snow.
- **Course coordinates on a spline (D7.9).** Course-local stays (x, y, z) but along the centreline: z = distance along
  it, x = across (+ right, measured on the possibly banked surface), y = along the surface normal. `CourseLayout` gate,
  ring and snowflake numbers keep that meaning, so the data format is unchanged.
- **Feature zones.** Kickers and rails sit only on stretches that are straight and hold their pitch within 1° over
  the feature plus its landing; the shape generator marks these zones. Bends and berms carry gates, powder and the
  odd snowflake, never a kicker or rail.
- **No ice on berms.** Blue ice grip (55%) while tucked at IGNITE speed gives about a 90 m turning radius, wider than a
  berm. Ice patches stay on straights or sweeping bends.
- **Closed run ends.** (Playtest 2026-11-22: riders fell through a gap past the finish.) Course walls are thick box
  colliders reaching 10 m below the surface; the end caps overlap the slab's last metre. The `course` check rays the
  whole slab for ground and the run-out for the end wall.
- **Fire shader playtest.** (2026-11-27.) D7.13 passed the windowed pass: the IGNITE trail reads as fire at speed,
  the blue boost trail stays distinct, the hand aura and point light warm the snow without washing out the rider, the
  HUD letter tongues, bridge and SUPERCHARGED border animate and stay readable, and six-rider IGNITE holds frame rate.
- **Shortcut implementation (D7.5).** (2026-11-27.) One shortcut per race track, stored on `CourseShape.Shortcut`:
  a narrow ice lane tapers off the main line at `Z0 - Merge`, runs through a rock tunnel to `Z1`, and merges back.
  It stays inside the normal course width, so race progress, gates and respawn keep their meaning. `CourseGround`
  generates the lane, walls, arched rock shell and glowing entry arch from the shape; `AIInputSource` only takes it
  when `Skill >= AiSkill`. Summit Run gets **Berm Cut** (905–960, −20 m, merge 25, skill 0.7); Ridge Run gets
  **Tree Line** (220–300, −20 m, merge 35, skill 0.65). The `course` check verifies lane bounds, ground, passability
  and gate clearance. The tunnel roof is visual-only: a roof collider is hit by the chase camera's terrain raycast,
  which lifts the camera on top of the shell.

- **D7.20 Neon Timberline.** (2026-11-27.) The third mountain becomes a night forest with neon props, built from
  `NeonTimberline.asset`: **Pine Circuit** (Race), **Lumber Line** (Race) and **Neon Park** (Showoff). Surfaces are
  packed-heavy with powder/ice accents; the signature is rail-heavy routing (four to eight rails per track) rather than
  a new physics surface. Scenery adds string lights between bank posts, a lit roadside sign, an amber lodge, a gondola
  tower and a valley-light carpet, with a handful of point lights (not one per bulb). Shortcuts: **The Flume** (skill
  0.70) and **Ghost Train** (0.74). Rejected: a fourth surface type for neon (rails already model the line) and a
  fully emissive tree material (frame pacing; the stylized shader plus a few lights reads at night). Track names and
  modes follow MOUNTAINS.md.
- **D7.21 Meltdown Caldera.** (2026-11-27.) The final mountain becomes a sunset volcano: **Lava Chute** (Race),
  **Ash Run** (Race) and **Caldera Park** (Showoff), with a new **Slush** surface (`SurfaceType.Slush`, friction
  1.45×, max speed 0.78×, turn grip 1.05×) and slush spray. Lava, fissures, steam vents, basalt columns, ruined lift
  towers and snow bridges are presentation-only: the slab stays continuous, so a missed line costs speed, never the
  run. Shortcuts: **The Fissure** (0.80) and **The Vent** (0.82). Rejected: a death-pit volume and a separate lava
  material per prop (one emissive pair suffices and keeps the frame budget).
- **D7.22 Rider uber animation.** (2026-11-27.) Each roster uber name gets its own procedural pose sequence in
  `RiderPoses.TryUber`: the name selects a vertical-spin / flip / board-spin / hand-plant / method archetype and hashes
  the board angles, hand targets and foot lift, so all 3–4 Tier-1 ubers plus the signature IGNITE uber differ. Feet
  leave the bindings (`BodyPose.FootLift/FootSpread`); the preview emits one row per rider uber. Rejected: one shared
  spin (D5.6 placeholder) and hand-authoring 40 clips (no imported animation, D7.1).

## Phase 8 (2026-11-27)

- **D8.1 Settings.** Display (windowed/fullscreen, fixed 720p–4K resolution list), per-mixer-group levels (Master,
  Music, SFX, Wind, Foley; the mixer exposes all four group volumes), camera FOV 55–80° and landing shake 0–100%,
  accessibility (reduced motion, blue/amber colourblind boost and freshness palettes, callout subtitle toggle), all
  persisted in PlayerPrefs. Rejected: a separate settings file (PlayerPrefs already owns UI/audio prefs) and
  free-form resolutions (the headless host reports none).
- **D8.2 Input remap.** Core actions (jump, boost, grab, tweak, uber, press nose/tail, shove left/right, restart, next
  mode) are rebindable to keyboard or gamepad paths, stored in PlayerPrefs by `InputBindings`; the pause menu gains a
  REMAP page and `PlayerInputSource.ReloadBindings`. Movement axes and the six shoulder-grab combos stay fixed because
  they are multi-button gestures, not single bindings. Rejected: Input System asset rebinding (the project builds
  actions in code) and a full remap of every composite.
- **D8.3 Save migration.** Supersedes the “v1 discarded” part of D5.11: a version-1 grudge-only save now migrates to
  v2 in memory (grudges kept, Phase 5/8 fields defaulted). Unknown or unreadable versions still start fresh. A harness
  fixture proves v1, v2, v3 and garbage inputs.
- **D8.4 Headless performance and soak.** The player logs a five-second perf window (fps + managed heap growth) as a
  harness check; per-frame HUD strings are cached (speed, boost label, score, ticker, mode panel) so the steady-state
  heap stays flat. `scripts/soak.sh` runs every track and mode for a long autopilot pass and fails on exceptions,
  `-batchmode` errors or heap growth. Real-hardware profiling (Metal System Trace, 60 fps on target Macs) stays in
  `HUMAN_TODO.md`.

## Phase 9 (2026-11-28)

- **D9.1 Scope and bar.** Phase 9 reworks the existing game toward golden-era arcade feel: longer air, louder feedback,
  readable rival personality, more reasons to replay an event. The Phase 0–8 rules still stand (procedural original
  art, headless verification, `RiderTuning` numbers). Every item gets its own commit and check; an item that cannot be
  felt headless is written into `PLAYTEST.md` / `HUMAN_TODO.md`, never marked verified. The gap analysis lives in
  `ROADMAP.md` under "Phase 9 — Arcade feel".
- **D9.2 Air fantasy.** Air gravity drops 24 → 14 m/s²; the Perfect Pop goes 14.5 → 17.8 m/s (`OllieSpeed` 8.5 ×
  √4.4) and a held pop 1.8×. Leaving a kicker lip without an ollie adds a 12% upward kick (`KickerLaunchBoost`), so an
  L kicker carries 3–6 s. Spin/flip rate ramps while the stick stays held (delay 0.12 s, +0.55/s, cap +90%). The
  `airtime` check requires one real L-kicker launch ≥3 s and an observed rate ramp. Kicker sizes are data on
  `CourseInfo` (`KickerSizesZ`) so the check knows it was an L, not any launch.
- **D9.3 Perfect landing.** A clean landing inside 15° tilt / 15° yaw after ≥0.4 s of air is **Perfect**: +15 boost
  (0.15) and a PERFECT LANDING callout. It is judged from the pre-assist orientation, like the bail rule, so it cannot
  be farmed by the landing assist. The `perfectland` check exercises the window edges and requires one observed
  perfect landing with the full boost payout.
- **D9.4 Speed feel.** Boost adds a separate 7° FOV kick and a continuous camera shake (scaled by the camera-shake
  setting); screen-edge speed lines fade in from 65 km/h and get loud on boost; the chase camera pulls back up to
  2.6 m in big air. Reduced motion turns off the kick, shake, lines and pull-back completely (base camera FOV still
  applies); a 0% shake setting kills the shake on its own. The `speedfx` check covers every toggle plus observed lines
  and pull-back.
- **D9.5 Tweak feed.** A held tweaked grab feeds 320 pts/s and 0.055 boost/s, both × the grab's freshness tier; the
  feed points ride the landing score and the meter fills live. The `tweak` check requires an observed feed and proves
  the fresh feed beats the stale one.
- **D9.6 Ground tricks.** Manuals keep their existing combo-pause rule. A wall ride is scored as a combo link
  (700 pts/s, 0.25 s minimum, 2 s cap) when the rider presses into a wall at speed; it keeps the combo alive between
  airs and rails. The `groundchain` check drives the same combo engine through air → rail → manual → air and requires
  one combo to survive all four links; a real-run chain also satisfies it.
- **D9.7 Uber sets.** Each roster rider keeps their 3–4 Tier-1 original uber names; every name must resolve to a
  board-off/impossible pose (`FootLift > 0`) in `RiderPoses`. The `uberset` check verifies the count, uniqueness and
  pose for every rider; the pose sheet is rendered separately.
- **D9.8 IGNITE super state.** Landing every Tier-1 uber in the rider's set starts a timed (8 s) unlimited-boost
  **super state** with a HUD callout/edge treatment and a music-intensity hook. It is separate from IGNITE (which
  still needs the six letters) and raises the boost cap by 10%. The `superstate` check stages the full set, then
  verifies the timer, locked meter, Uber State and screen treatment.
- **D9.9 Course routes.** Every track carries at least two alternate routes of different kinds: the authored ice
  tunnel (`Tunnel`), a breakable-fence line (`Fence`) that only opens when hit with speed, and a rail-chain line
  (`RailChain`) through existing rails. Route lanes stay inside the run and clear of gates. The `routes` check
  validates the lane geometry and props, then teleports the bot onto each route and rides it through the merge.
- **D9.10 Set pieces.** One scripted set piece per mountain: **Chasm Jump** (Summit Peaks and Meltdown Caldera),
  **Chasing Collapse** (Glacier Cavern) and **Ring Jump** (Neon Timberline). Each has a trigger range, a visible
  builder-placed prop, its own camera framing and a HUD callout; the collapse wall follows the rider. The `course`
  check requires the piece, its range and its prop; TrackPreview renders it.
- **D9.11 Rival personality.** Every AI gets a gentle catch-up/drop-off rubber band (up to +6% behind, −4% ahead)
  in addition to the Nemesis +5%; bark lines are per rider and per tier in `RiderBarks`, not shared. The `rivalry`
  check keeps the grudge table, then requires barks for every roster rider, the rubber-band curve, and at least one
  rival trick landed in the race. Grudges still persist through the save across events.
- **D9.12 Announcer.** Event-driven original text for big air (≥2.5 s), banked combos (≥3,000), bails, ubers,
  position changes and photo finishes (rival within 7 m of the line at the player's finish). A 1.2 s global rate limit
  stops stacking; the text goes through the existing callout subtitles and a synthesized sting is the audio hook. The
  `announcer` check verifies every category has at least two original lines and one fired during the run.
- **D9.13 Reactive music.** The race playlist stays the bed. Two procedural 8 s loops (lead pad and 2 Hz pulse) are
  generated by `SfxSynth`, mixed on a **MusicLead** child group of Music (so the Music slider and Air low-pass still
  own them), and driven by speed/air/super state plus a 0.9 s landing surge. Audio is heard only in a windowed run;
  the `musicstate` check covers the bus/parameter/clips and the pure layer/duck/surge rules. Listening stays in
  `HUMAN_TODO.md`.
- **D9.14 HUD punch.** Trick-name hits and boost gains scale the ticker/boost arc briefly (1.22× peak, decaying),
  letters keep their pop scale, and the existing colourblind palettes stay the only palette switch. The pure
  `PunchScale` / `LetterPopScale` helpers are exercised by the extended `presentation` check.
- **D9.15 Best-trick replay.** A fixed 420-frame ring records position/rotation; the highest-scoring landed trick is
  copied into a best clip and replayed at 0.35× with a translucent ghost after the finish. No heap churn in the
  recording path. The `replay` check requires a clip, a ghost and playback progress; the actual look is a human check.
- **D9.16 Career.** Save **v3** adds attribute points, spent points per stat, and per-event unlocked outfits. A new
  best medal pays 1 / 2 / 3 points (Bronze / Silver / Gold); Gold on an event unlocks that tier's outfit at once
  (refining D7.17's all-three rule). Spent points feed the player's `RiderStats` before the 1–10 clamp. v1 and v2
  saves migrate to v3; v4 is rejected. `progress` and `migration` carry the fixtures. There is no front-end spending
  UI yet; the API and save data are ready.

## Grab ubers (2026-12-03)

- **D10.1 Uber trigger.** (Owner, replaces the grab + tweak gesture of D4.6/D4.7.) In Uber State a fresh Tweak press in
  the air starts an uber; no grab input is needed. `U` still works. Interpretations: a Tweak already held at takeoff
  does not count, and a Square held over from ground boost is ignored until pressed again. Tweaked grabs are possible
  only outside Uber State or below 2 m.
- **D10.2 One fixed grab per uber.** (Owner.) The grab the name mentions, else one picked by the name hash; shown in
  the trick name. No player choice, no extra points. Rejected: the held grab picking the uber's grab.
- **D10.3 Board-off sequence** (extends D7.22). Grab → feet slip out → trick → catch → feet back → let go. The hand
  keeps the board, except the board-spin type, which tosses it. `UberDuration` goes from 0.75 s to 1.6 s (owner:
  ubers should take longer) so the phases read; landing before the end still bails.

## Pop and spin flattening (2026-12-03)

- **D11.1 Pop height.** (Owner, supersedes the pop numbers of D9.2.) The pop was far too strong. Perfect Pop
  multiplier 4.4 → 2.2 (12.6 m/s, half the height: ~11.4 m → ~5.7 m on flat ground), held pop 1.8 → 1.4.
- **D11.2 Air rotation speed.** (Owner, supersedes the ramp cap of D9.2.) Spin/flip ramp cap +90% → +35%. With the
  smaller pop (rate still scales with √multiplier, D1.5) peak spin on a Perfect Pop roughly halves, ~2150 → ~1080°/s.
  Interpretation: "speed multiplier" meant air rotation speed.

## Air control (2026-12-03)

- **D12.1 Rotation slows with airtime.** (Owner, supersedes the held-stick ramp of D9.2 and D11.2.) After 0.2 s the
  spin/flip rate loses 15% of full per second of air, floored at 40%.
- **D12.2 Unprepared rotation.** (Owner.) The pop's charge bonus (√multiplier, D1.5) applies only to the rotation held
  on the trick inputs while charging. Asking for any other direction in the air drops the bonus for the rest of that
  jump, and the new direction starts from 0°/s. The airtime slowdown keeps counting. Interpretations: charging without
  a trick input prepares nothing; a newly added second axis counts as a change; releasing and re-pressing the same
  direction does not.
- **D12.3 No auto reset.** (Owner, supersedes the release magnet and the landing assist of D1.3 and GDD §1.3.)
  Releasing the stick stops the rotation where it is, and nothing levels the board before touchdown. The takeoff tilt
  still relaxes to level, so a jump without any rotation input doesn't keep the kicker's angle.
- **D12.4 Landing tilt.** (Owner, supersedes the 30° of D1.3.) Clean up to 40° of tilt off the ground normal, bail
  above it. Perfect Landing stays at 15°.

## Platforms (2026-11-25)

- **Linux build.** (Owner, overrides the GDD's macOS-only target.) macOS stays the primary target; the project also
  builds a Linux x86_64 player (`BuildScript.BuildLinux`, Vulkan with OpenGL Core fallback) so it can be developed and
  tested on a Linux PC. `scripts/platform.sh` picks the editor, build and player for the host OS, and
  `ProjectSetup.Apply` switches the active build target to the host's.
- **LAN discovery ports 47777–47780** (refines D4.1). Each copy binds the first free port in that range on its own
  and beacons to all four. The old shared port (`ReuseAddress`, which Mono turns into `SO_REUSEPORT` on Linux) let
  Linux hash a beacon back to its sender's socket, so two copies on one machine failed to pair about one run in four.
  Between machines everything still goes over 47777; a firewall rule needs the range only for several copies per host.

## Shove height (2026-12-03)

- **D12.1 Shove height limit.** (Owner, extends D3.3.) A shove only connects within 1.6 m height difference
  (`ShoveRangeVertical`). Interpretation: 1.6 m is about a rider's height and leaves room for the drop between two
  riders 1.8 m apart on a steep pitch. The IGNITE aura already measures 3D distance and is unchanged.

## No air boost (2026-12-03)

- **D13.1 No boost in the air.** (Owner, overrides the earlier 25% air push.) While airborne Boost does nothing: no
  push, no meter drain, no boost effects or sound, IGNITE and Super State included. Holding it through a jump resumes
  boost on landing. Interpretation: "all boost" means using boost; trick/landing refills and the kicker lip kick are
  unchanged, and rail grinds keep boost. A shove in the air is therefore only heavy when held, and the IGNITE aura
  (D3.17) is off in the air.
