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
- **IGNITE aura.** In IGNITE, boosting into a rival within 1.5 m knocks them aside like a shove (1 s cooldown per victim).
  It gives no boost and records no grudge.
