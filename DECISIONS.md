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
- **D1.3 Landing tolerance.** GDD ±35° tilt / ±40° yaw, with the 2.5 m landing assist.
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
- **D3.13 Circuit stays Race → Showoff.** (2026-11-19.) The greybox World Circuit keeps two events instead of the
  GDD's 2 races + 1 showoff per tier. Showoff stays solo (GDD §5.3); its countdown and HUD say "SOLO" so the empty
  course is expected.
- **D3.14 Race size.** (2026-11-19.) Races run 6 riders: the player plus 5 AI (GDD §5.2). The greybox adds Sora
  (cyan, skilled, calm, wide right lane) and Rook (orange, aggressive, center lane, starts behind the player).

## Phase 4 (2026-11-19)

- **D4.1 LAN 1v1 mode.** A fifth mode, **LAN**, joins the `Tab` cycle (World Circuit → Race → Showoff → Freeride →
  LAN). It runs Race rules for two human riders, no AI. Peers find each other by UDP broadcast on port 47777 (no
  lobby, no IP entry; `-lanpeer <ip>` adds a unicast target for networks that drop broadcast). The first other copy
  heard becomes the partner; the lower session id hosts and starts the countdown once both scenes are loaded.
  `R` / `Enter` after the finish restarts both machines; `Tab` leaves LAN and tells the partner.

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

### Phase 3 playtest (2026-11-19)

- **D3.15 Neutral AI never starts a shove.** (Playtest: 7 unprovoked shoves in one race felt too aggressive.) A Neutral
  AI only shoves a rider that shoved it within the last 3 s (`RetaliateWindow`), at 1.0/s × (0.5 + aggression)
  (`DefensiveShoveRate`). Annoyed and Nemesis AI start shoves against their grudge target only, never at bystanders.
  Consequence: AI-vs-AI grudges (D3.8) only grow from fights the player starts, because no AI throws the first shove.
- **D3.16 Heavy shove bail 50%.** (Playtest: 75% felt like "always".) Light stays 20%.
- **D3.17 IGNITE aura.** (Playtest: not noticeable.) Range 4 m, heavy-shove push (10 m/s), 50% bail chance, 1 s
  cooldown per victim. Still no boost steal, no grudge and no Nemesis reward. The player sees an "IGNITE KNOCK" /
  "IGNITE KNOCKDOWN" callout, and the victim flashes ember for 0.5 s.
- **D3.7 kept.** A Nemesis that knocks the player down loses 10 grudge and can drop back to Annoyed, which hides the
  NEMESIS tag. Intended: the knockdown settled its grudge.
