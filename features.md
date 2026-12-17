# SNOWBOUND: IGNITE — Complete Feature & Systems Reference

> Extracted from the game code and data in this repository: the C# scripts under `Assets/Scripts`, the
> ScriptableObject assets under `Assets/Settings` and `Assets/Resources`, the rider prefab, the generated scenes,
> the shaders, and the editor/build tooling. Where a design document and the code disagree, **this file follows the
> code**; the notable mismatches are listed at the end.

**Game:** arcade snowboarding / combative downhill racing, SSX-style.
**Engine:** Unity **6000.7.1f1**, Universal Render Pipeline, Input System.
**Platforms:** macOS (Universal, Metal) and Linux (Vulkan with OpenGL Core fallback).
**Core loop:** carve and tuck → launch → spin/flip/grab/grind → build combo and boost → land ubers → spell
**I-G-N-I-T-E** → unlimited boost → finish.

---

## Contents

1. [The game at a glance](#1-the-game-at-a-glance)
2. [How the game is put together](#2-how-the-game-is-put-together)
3. [Controls](#3-controls)
4. [Rider physics and movement](#4-rider-physics-and-movement)
5. [Tricks, scoring, freshness and combos](#5-tricks-scoring-freshness-and-combos)
6. [Boost, Uber State, I-G-N-I-T-E and Super State](#6-boost-uber-state-i-g-n-i-t-e-and-super-state)
7. [Shoves, grudges and rivalry](#7-shoves-grudges-and-rivalry)
8. [AI opponents](#8-ai-opponents)
9. [Modes, run flow and results](#9-modes-run-flow-and-results)
10. [Courses, tracks and generated world](#10-courses-tracks-and-generated-world)
11. [Roster, boards, outfits, progression and saves](#11-roster-boards-outfits-progression-and-saves)
12. [HUD and menus](#12-hud-and-menus)
13. [Camera, effects and art](#13-camera-effects-and-art)
14. [Audio](#14-audio)
15. [Settings, accessibility and remapping](#15-settings-accessibility-and-remapping)
16. [LAN 1v1](#16-lan-1v1)
17. [Platform, build and test tooling](#17-platform-build-and-test-tooling)
18. [Code/documentation mismatches and quirks](#18-codedocumentation-mismatches-and-quirks)
19. [Source map](#19-source-map)

---

## 1. The game at a glance

- **Twelve tracks across four mountains**, three per tier: two Race events and one Showoff event.
- **Six-rider races** (player + five AI) and **solo Showoff** runs. Freeride is a no-rival practice mode. LAN is a
  two-human, one-versus-one race.
- **Ten roster riders** (six starters, four unlockable rivals), each with four stats, 3–4 named Tier-1 ubers and a
  signature IGNITE uber.
- **Five boards** with stat modifiers, **three outfit schemes**, generated board-deck art and generated rider textures.
- **Physics-first arcade handling:** sticky slope gravity, momentum-preserving carving, surface-dependent grip/speed,
  chargeable ollies, air spin/flip, wipeouts, magnetic rails, board slides, wall rides.
- **Trick economy:** spins, flips, off-axis bonuses, grabs and tweaked grabs, grinds, manuals, wall rides, ubers,
  freshness decay, a 20-second combo window and a ×5 multiplier cap.
- **Boost economy:** meter fills from tricks and shoves, drains while boosting, unlocks Uber State at full, feeds the
  six-letter I-G-N-I-T-E word, and ends in permanent IGNITE with unlimited boost and a Tier-2 uber.
- **Persistent rivalry:** shoves, light/heavy knockdowns, boost stealing, grudges (0–100) with Annoyed and Nemesis
  tiers, revenge, AI trash talk, and saved grudges across runs.
- **Full presentation layer:** dynamic chase camera, speed lines, fire trails, hand auras, surface particles,
  procedural crowd stands, set pieces, HUD, announcer, best-trick replay, reactive music layers and a synthesized SFX
  set.
- **Data-driven content:** tuning, roster, boards, outfits, track shapes, course layouts, mountain themes, saves.
  Most of the world is generated deterministically in code rather than authored as mesh assets.

### Important numbers

| Thing | Value |
|---|---|
| Cruise / tuck / boost / IGNITE top speeds | **75 / 105 / 135 / 155 km/h** on the 15° reference slope |
| Grounded stick force / slope gravity / air gravity | **35 / 22 / 14 m/s²** |
| Boost acceleration | **18 m/s²** (air: no boost; rail: 50%) |
| Boost drain | **0.16 meter/s** (16 points/s on the 0–100 HUD scale) |
| Starting boost | **0.5** (50%) |
| Uber State idle timeout | **15 s** without an uber landing |
| Combo window | **20 s** of grounded riding without a new trick |
| Max combo multiplier | **×5** |
| I-G-N-I-T-E letters | **6**, +2% top speed and +35 boost for letters 1–5 |
| Perfect Pop | **×2.2** charge multiplier, 12.61 m/s pop |
| Perfect Landing | **15° tilt / 15° yaw**, ≥0.4 s air, +15 boost (code value; see §18) |
| Race checkpoint width | **40 m** |
| Showoff medals | **100,000 / 200,000 / 400,000** |
| Showoff target time | **75 s**, −1,000 points per whole second late |
| Golden snowflake | **+5,000** |
| Nemesis knockdown | **+15,000** and +50 boost steal |
| Race countdown | **3 s** |

---

## 2. How the game is put together

### 2.1 One rider, a swappable brain

There is one `Rider.prefab`. The player and every AI use the same body and gameplay components. The only difference is
the `RiderInputSource` attached to it:

- `PlayerInputSource` — keyboard/gamepad.
- `AIInputSource` — course-following, tricks, rubber-banding, grudge behaviour.
- `NetInputSource` — LAN partner input received over UDP.
- `AutopilotInputSource` — test harness bot.

`BoardController` and `BoostManager` both read the same `RiderInputState` struct. Swapping the input component swaps
the “brain”.

### 2.2 Event-driven systems

Each system is a small MonoBehaviour on the rider. They talk through C# events and read-only properties; nothing
reaches into another system’s internals.

```
RiderInputSource → RiderInputState
        │
        ▼
BoardController ── OnTakeoff, OnLand(LandingInfo), OnGrindStart/End, OnBail, OnHit,
        │           OnWallRideEnd, OnPop
        ▼
TrickSystem ── OnTrickLanded, OnComboBanked, OnComboLost, OnIgniteLetter, OnIgnite,
        │       OnUberStarted, OnPerfectLanding, OnSuperState, OnWallRide
        ▼
BoostManager ── OnUberStateChanged, OnIgnite, OnBoostGained
        │
RivalSystem ── shove hit/result, OnShoved, OnShoveLanded, OnAuraLanded, OnTrashTalk
        │
GameModeManager ── countdown, timers, positions, gates, respawns, results
        │
HUDController, ArcadeCamera, IgniteFX, SurfaceFX, RiderAudio, GameAudio, Announcer, ReplayDirector,
MusicDirector  (all read-only consumers)
```

Execution order is explicit: `BoostManager` runs before `BoardController` (−10), `BoardController` at 0,
`TrickSystem` and `RivalSystem` at 10, `ArcadeCamera` at 100.

### 2.3 Data assets

- `Assets/Settings/RiderTuning.asset` — every gameplay number. Systems fall back to C# defaults if it is unassigned.
  **The asset stores only a subset of fields; unlisted fields use the C# defaults** in `RiderTuning.cs`.
- `Assets/Resources/GameData.asset` — the roster, board list and four World Circuit tiers.
- `Assets/Settings/Roster/*.asset` — `RiderDef` and `BoardDef`.
- `Assets/Resources/Outfits/*.asset` — Team, Neon, Gold schemes.
- `Assets/Settings/Themes/*.asset` — lighting, sky, fog and scenery palettes per mountain.
- `Assets/Settings/Shapes/*.asset` — the centreline shape of every track.
- `Assets/Settings/*Course.asset` — checkpoint gates, multiplier rings, golden snowflakes and Showoff thresholds.
- `Assets/Resources/GameMixer.mixer` — generated audio mixer.

### 2.4 Scene and content generation

`Snowbound ▸ Build Greybox Scene` (`GreyboxBuilder`) rebuilds, deterministically:

- all twelve track scenes,
- the `FrontEnd` scene,
- materials, physics material and saved prop meshes,
- the rider prefab,
- roster, boards and outfit assets,
- mountain themes,
- course shapes and course layouts,
- build settings scene list.

Track geometry, ground colliders, walls, surface strips, shortcuts, caves and scenery are generated at load time from
the `CourseShape` and `CourseGround`/`MountainScenery` components. The committed scenes therefore carry relatively
little mesh data.

### 2.5 Session flow

`FrontEnd` (build index 0) → `Session.Start(track, tier, mode)` → track scene → `GameModeManager` reads
`Session.Track` and `GameModeManager.PendingMode` (static, survives reloads) → finishes or restarts. World Circuit
finishes return to the tier map; other modes reload the same scene on “continue”.

`Session.CastRiders` runs in `GameModeManager.Awake`: it assigns the player’s saved rider/board/outfit and picks five
AI opponents from the roster. AI always rides the starter board; only the player gets the selected board and career
stat points.

---

## 3. Controls

### 3.1 Default keyboard and gamepad

| Action | Keyboard | Gamepad |
|---|---|---|
| Steer / carve | `A`/`D` or Left/Right | Left stick |
| Tuck / brake | `W`/`S` or Up/Down | Left stick up/down |
| Jump (hold to charge, release) | `Space` | Cross / A |
| Spin / flip | `WASD` while charging, or in air | D-pad or left stick |
| Boost | `Left Shift` | Square / X (on the ground) |
| Grab | `J` | Shoulders, or `J` equivalent |
| Melon / Indy | `J` + `A`/`D` | L1 / R1 |
| Tailgrab / Nosegrab | `J` + `S`/`W` | L2 / R2 |
| Method / Double Heelgrab | — | L1+R1 / L2+R2 |
| Tweak (while grabbing) | `K` | Square / X (in the air) |
| Uber (in Uber State, in the air) | `U`, or press `K` | Press Square / X |
| Nose / tail press | `I` / `M` | Right stick up / down |
| Shove left / right | `Q` / `E` | Circle / B + left stick (no stick = nearest rival) |
| Restart (Freeride: tap = warp, hold = set marker) | `R` | Triangle / Y |
| Next mode | `Tab` | Pause menu |
| Pause menu | `Esc` | Select / Start |

Keyboard nuance: while Jump is held, WASD and the left stick set up the trick; the arrow keys still steer. The D-pad
always feeds trick input. In the air, `BoardController` merges `TrickMove` into `Move`.

Gamepad nuance: left stick steers; while Jump is held it sets up the trick. Square is Boost on the ground and Tweak in
the air, so a **fresh Square press in the air** is the Uber gesture in Uber State. A Square held over from boosting on
the ground counts as neither Tweak nor Uber until pressed again. Any HID gamepad is read through Unity’s generic
`<Gamepad>` layout; the left stick uses a 0.15–0.95 deadzone.

### 3.2 Grab selection

- Gamepad shoulders map exactly: L1 Melon, R1 Indy, L2 Tailgrab, R2 Nosegrab, L1+R1 Method, L2+R2 Double Heelgrab.
- Keyboard/directional grabs choose from the stick at grab start:
  - neutral → Method,
  - up → Nosegrab, down → Tailgrab,
  - right → Indy, left → Melon.
- A two-button shoulder grab may be recognised a frame apart: the game upgrades the grab during the first 0.12 s.

### 3.3 Remapping

`InputBindings` persists **11 single-button actions** in `PlayerPrefs`: Jump, Boost, Grab, Tweak, Uber, Press Nose,
Press Tail, Shove Left, Shove Right, Restart, Next Mode. Movement axes and the six shoulder-grab combos stay fixed
because they are multi-button gestures. Changing a binding rebuilds every `PlayerInputSource` at runtime.

Defaults: `Space`, `Left Shift`, `J`, `K`, `U`, `I`, `M`, `Q`, `E`, `R`, `Tab`; gamepad South, West, L1, L2,
(unbound), right-stick up/down, (unbound), (unbound), North, Select.

---

## 4. Rider physics and movement

### 4.1 Rigidbody and state machine

- Mass 70 kg, sphere collider radius **0.4 m**, frictionless physics material, rotation frozen, interpolation on,
  continuous dynamic collision detection, gravity disabled and integrated manually.
- Rider is on layer 2 (“Ignore Raycast”) so riders never block their own ground probes.
- Four states: **Grounded**, **Air**, **Grinding**, **Wipeout**.
- Velocity is driven directly; the board’s rotation is authored, not torque-driven.

### 4.2 Speed model

Top-speed targets are converted from km/h. Quadratic drag is derived so terminal speed on the **15° reference slope**
equals the target:

```
k = gravity × sin(15°) / (topSpeed_m_s)²
```

This gives separate drag coefficients for cruise (75), tuck (105), boost (135) and IGNITE (155). Everything scales by
`TopSpeedBonus` (I-G-N-I-T-E letters), `RubberBand` (AI catch-up) and the rider’s Speed stat.

- Cruise: no tuck, ordinary drag.
- Tuck: input Y > 0.4; **−40% turn rate** and lower drag.
- Brake: input Y < −0.4; higher drag, extra 6 m/s² decel, but 35% more turn rate.
- Boost: +18 m/s² only up to the current cap; it cannot push past the cap.
- IGNITE raises the boost cap to 155 km/h only while Boost is held.
- Super State multiplies the boost cap by **1.1** (170.5 km/h) while active.
- Air drag is not applied; air gravity is 14 m/s²; Boost does nothing in the air (no push,
  drain, effects or sound; applies in IGNITE and Super State too).
- Grind speed uses rail profile: drag ×0.15, cap ×1.05, boost acceleration ×0.5, minimum 4 m/s.

### 4.3 Grounded movement

Each physics step:

1. Probe for walkable ground. No ground → enter Air.
2. Blend the ground normal.
3. Re-project velocity onto the surface and restore magnitude lost in slope transitions.
4. Apply turn input. Turn rate lerps from **150°/s** at low speed to **80°/s** at max speed, multiplied by tuck
   (0.6), brake (1.35), surface grip and Edging stat.
5. If riding switch (velocity opposes heading by >20%), flip the heading.
6. Run wall-ride detection.
7. Edge grip converts lateral velocity into forward speed. Lateral speed decays at `EdgeGrip × grip × edging`
   (base 7); 80% of the removed lateral speed is converted forward (`CarveConversion`).
8. Add slope gravity (22 m/s² projected on the slope).
9. Push when below 12 m/s (4 m/s² acceleration).
10. Add boost acceleration if boosting and below the cap.
11. Apply quadratic drag; brake adds 6 m/s²; above the cap, an extra 2 × excess removes overspeed.
12. Charge Jump while held; release to ollie; ground rail snap; rotation aligns to the ground.

Sticky gravity adds **35 m/s²** along `−groundNormal` while grounded, keeping the board glued over crests.

### 4.4 Jumping and air control

- Holding Jump charges. Release uses a smooth charge curve:
  - ×1 at tap,
  - ×1.4 fully held at the sweet spot (0.66 s),
  - a narrow Gaussian peak of **×2.2** exactly on the sweet spot (window 0.06 s, widened by Edging),
  - holding past the sweet spot falls back to ×1.4.
- Pop speed = **8.5 m/s × √multiplier**:
  - tap 8.5 m/s,
  - held 10.1 m/s,
  - Perfect Pop **12.61 m/s** (about 5.7 m high on flat ground).
- Kicker lips add an upward kick when leaving without an ollie: **×1.12** normal, **×1.3** on an L kicker, and an L
  launch is floored at **26 m/s** upward so even a slow entry gets 3–6 s of air, within
  16 m of the lip. L-kicker launches are expected to produce at least **3 s** of air.
- Air spin: base **540°/s** yaw; flip: **480°/s** pitch. Both scale with `√(charge multiplier)` and with the Trick
  stat.
- The rotation rate slows with airtime: after 0.2 s it loses **15%/s**, floored at **40%**.
- The charge multiplier only applies to the rotation **prepared** on the trick inputs while charging the jump. Asking
  for any other direction in the air (including adding an unprepared axis) drops it to 1 for the rest of that jump and
  restarts that axis from 0°/s.
- Spin and flip accelerate and stop at 3,000°/s² (× the rate multiplier). Releasing the stick stops the rotation where
  it is; there is **no snapping** to 180° / 360° steps.
- The takeoff tilt smoothly relaxes to level (`AutoLevelRate` 5).
- Air steering adds a small lateral push (1.5 m/s² in the heading’s side direction).
- `HeightAboveGround` is raycast downward up to 200 m.

### 4.5 Landing and wipeout

At touchdown the board is judged on its **own orientation** against the surface actually hit:

- **Clean** if board up is within **±40°** of the ground normal. Yaw never bails.
- **Fakie** is allowed (yaw >90° is measured as its short side).
- **Sideways landing** scrubs speed: `speed × (1 − 0.4 × sin(yawError))`, so 90° loses 40%, 30° loses 20%.
- Touchdown converts part of the impact into forward speed: `lerp(projected speed, full speed, 0.35)`.
- **No landing assist:** nothing levels the board before touchdown.
- **Blocked landing:** holding Grab at touchdown, or touching down mid-uber, always bails.
- **Perfect Landing:** clean, tilt ≤ **15°**, yaw ≤ **15°**, airtime ≥ **0.4 s** → +**0.15 boost** and a
  `PERFECT LANDING` callout.
- **Bail:** enters Wipeout for **1.6 s × toughness resistance**, keeps 40% of velocity, loses the unbanked combo and
  drains **30% of current boost**. Landing mid-uber also drains an extra **0.5** boost.
- Wipeout recovery: the rider settles flat to the ground normal and, in contact, slides along it (no velocity into the
  snow); gravity plus 1.5/s damping; when the timer ends, the rider is grounded if a ground probe hits,
  otherwise airborne.

### 4.6 Rails and grinds

- Rails are `Rail` components in a static list; each is a segment with a direction and length.
- Snap conditions: within **1.8 m** horizontally, 0.3 m inside either end, vertical offset between −1.8 and +2.5 m
  from the ground (air range is −0.4 to +2.5), and roughly aligned (at speed >3 m/s, at least 60% of velocity along
  the rail).
- On a rail the board becomes kinematic: gravity accelerates along the rail, rail drag ×0.15, cap ×1.05, boost
  acceleration at half strength, speed floor 4 m/s.
- Jump release pops off with a normal charged ollie; running off the end gives a 2 m/s pop.
- Holding a lateral direction >0.5 at snap time makes it a **Boardslide** (visual 80° yaw).
- Rail cooldown after leaving is 0.4 s. Grinds always count as “airborne” for trick flow.
- Grind score is 1,000 points/s and adds **+1.0** to the combo multiplier.

### 4.7 Wall rides

Press into a wall at speed:

- Requires speed > **8 m/s** and lateral input > 0.2.
- Sphere-cast (0.35 m radius, 1.3 m) finds a wall with `|normal.y| < 0.45`.
- Wall rides last up to **2 s**, score **700 points/s**, count as a combo link, and require **0.25 s** to count.
- 0.45 s cooldown after ending. Release scores; it keeps the combo alive.

### 4.8 Surfaces

Colliders carry a `Surface` tag; default is packed snow. Handling blends toward the surface profile at **8/s**, so
edges are not hard steps.

| Surface | Friction | Max speed | Turn grip | Notes |
|---|---:|---:|---:|---|
| Packed snow | 1.00× | 1.00× | 1.00× | default |
| Powder | 1.35× | 0.82× | 1.15× | heavy plume |
| Blue ice | 0.45× | 1.12× | 0.55× | fast, hard to turn |
| Slush | 1.45× | 0.78× | 1.05× | Caldera |
| Rail | 0.15× | 1.05× | unused | spline-locked |

`Friction` scales drag, `MaxSpeed` scales every speed cap, `TurnGrip` scales turn rate and edge grip.

### 4.9 Collisions, pinning and respawns

- Hard impacts on near-vertical surfaces reduce momentum; slope transitions do not.
- PhysX can pin a continuous-dynamic body after a bail onto a kicker face. If the board wants to slide but has no
  motion for **10 steps** and is not against a wall, it is lifted **0.3 m** (`Unpin`).
- A shove hit applies speed loss and a sideways push, and staggers the rider for **0.6 s** (input ignored).
- Respawn: local height below **−15 m**, or lateral position more than `halfWidth + 10 m`, or speed <1.5 m/s for
  **3 s** (not in wipeout). Respawn at centreline `z + 5`, 2 m up, facing downhill at **10 m/s**.
- Race gate resets and Freeride warps use `Teleport`, which cancels grinds/wipeouts and starts the rider airborne.

---

## 5. Tricks, scoring, freshness and combos

### 5.1 Base points

Rotation points use the **larger** of total spin or flip, rounded to 180° steps:

| Rotation | Points |
|---:|---:|
| 180° | 500 |
| 360° | 1,200 |
| 540° | 2,200 |
| 720° | 3,500 |
| 900°+ | 5,000 |

- Spin **and** flip together (off-axis / rodeo / misty) adds **+50%**.
- Grabs: **800 points/s**; tweaked grabs **1,400 points/s**; minimum grab time **0.15 s**.
- Grinds: **1,000 points/s**.
- Manuals: **500 points/s**, minimum 0.3 s, maximum 3 s.
- Wall rides: **700 points/s**, 0.25 s minimum, 2 s maximum.
- Uber tricks: **10,000** (Tier 1) or **25,000** (Tier 2 IGNITE).
- Tweak feed: a held tweaked grab additionally feeds **320 points/s** and **0.055 boost/s**, scaled by freshness.
  The points are added to the landing’s base score and the boost fills live.

### 5.2 Trick names

The ticker/score name is built from the air contents:

- spins: `FS 360` / `BS 720` (sign of yaw),
- grab: `Indy`, `Melon`, `Tailgrab`, `Nosegrab`, `Method`, `Double Heelgrab`, prefixed `Tweaked` when more than half
  the grab hold was tweaked,
- flips: `Frontflip`, `Backflip`, `Double Frontflip`, `Double Backflip`,
- ubers appear first and chain with ` + `,
- manuals: `Nose Manual` / `Tail Manual`,
- grinds: `50-50 Grind`, `Boardslide`, `Nosepress`, `Tailpress`.

Example: `FS 720 Tweaked Indy + Backflip`.

### 5.3 Freshness (diminishing returns)

Every trick name stores a repeat count for the run:

| Time seen | Score factor |
|---:|---:|
| 1st | 1.00 |
| 2nd | 0.60 |
| 3rd | 0.30 |
| 4th+ | 0.10 (floor) |

The third **distinct** trick in one combo lowers the repeat count of every trick **not** in that combo by one tier.
This refresh happens once per combo.

The HUD marks freshness `FRESH!` on first use and `STALE` at 30% or below.

### 5.4 Combo and multiplier

- Every landed trick, grind, manual or wall ride adds a link.
- The first link starts at **×1**. Each additional trick adds **+0.5**; each grind adds **+1.0**. Cap **×5**.
- Combo score is the sum of link points (after freshness and ring multipliers).
- The combo timer is **20 s** of grounded riding without a new trick. It does **not** tick down during airtime.
  A manual pauses it, up to 3 s.
- Banking: `banked = round(comboScore × multiplier)`. It banks automatically when the timer expires, or manually at
  the finish line.
- A bail or a shove loses the whole unbanked combo immediately.
- Flat “bonus” points (Nemesis knockdown, golden snowflake) go straight into the banked total and do not touch the
  combo.

### 5.5 Uber tricks

- Require **Uber State** and height ≥ **2 m**.
- Start with the Uber button, or a fresh Tweak press in the air (no grab input needed). A press held since before
  takeoff does not count; a press made below 2 m and held starts the uber once high enough.
- Each uber has **one fixed grab** (the one its name mentions, else picked by name hash), shown in the trick name, e.g.
  `Phoenix Flip (Indy)`. It adds no extra points.
- Sequence: grab the board, slip the feet out of the bindings, trick, catch, strap back in, let go.
- Each runs **1.6 s ÷ Trick stat**; landing is blocked while one is running, so touching down mid-uber bails.
- Landing after one completes scores its points and, for Tier 1, lights one I-G-N-I-T-E letter **per uber**, not per
  landing.
- Landing an uber costs **no boost**; bailing mid-uber drains an extra **0.5**.
- Chaining: a press during an uber queues the next only if still in Uber State and ≥2 m up; otherwise the queue is
  dropped. Holding Tweak starts only the first; every further uber needs a fresh press.
- Every landed uber scores in full; names chain (`Supernova Spin + Phoenix Flip + …`).
- AI riders use only one uber per jump, above 6 m and only if a ballistic fall from there outlasts the uber.
- In IGNITE, the uber button performs the rider’s Tier-2 signature move.

### 5.6 Super State (full Tier-1 uber set)

- Landing **every** Tier-1 uber name in the rider’s set starts an **8-second** Super State.
- Meter locks full, Uber State stays on, top boost speed ×1.1, HUD callout and music intensity hook.
- It is separate from IGNITE; IGNITE still requires all six letters.
- Because the landed-name set is retained, once the full set is complete any later clean landing can re-activate the
  8-second state.

---

## 6. Boost, Uber State, I-G-N-I-T-E and Super State

The meter is **0..1 internally**, displayed **0–100**.

### 6.1 Gain, drain and latch

- Start: **0.5**.
- Drain while boosting: **0.16/s**.
- Boost only works with meter >0.001; cannot boost during wipeout or while frozen.
- Trick refill per landing:
  `min(0.12 × freshness + points × 0.00004, 0.45)`
  So a fresh 360 gives ~+0.17 (17 points), while a 4th-repeat (10%) 360 gives ~+0.017 (about 1.7 points).
- Plain landings give **no boost**; only tricks, grinds, manuals, wall rides, perfect landings and shoves do.
- Perfect Landing gives +0.15.
- Shoves steal fixed amounts: light 0.10, heavy 0.25, Nemesis 0.50. The attacker gains the amount; the victim loses
  the same (floored at 0).
- When the meter reaches ≥0.999 it **latches Uber State**. A full meter also restarts the 15 s idle timer.
- Uber State otherwise ends on bail, shove, or 15 s without an uber landing. If the meter is still full after an
  explicit exit, it cannot re-latch until it dips below full and refills.
- IGNITE locks the meter at 1 permanently; `Add`/`Drain` are ignored.
- Super State locks the meter at 1 for its 8 s.

### 6.2 I-G-N-I-T-E letters

- Six letters: `I G N I T E`, sequential.
- Every landed Tier-1 uber lights exactly one letter.
- Letters **1–5** each grant:
  - permanent **+2% top speed** for the run (all cap/drag targets scale),
  - **+0.35 boost** on the landing that lights it.
- Letter **6** activates **IGNITE**:
  - meter locked full,
  - Uber State permanently on,
  - boost cap 155 km/h while boosting,
  - Tier-2 signature uber available,
  - fire trail, embers, hand auras and point light,
  - aura shove: while boosting in IGNITE, any rival within **4 m** is knocked aside; 50% bail chance, 1 s cooldown
    per victim, heavy-shove push, no boost steal, no grudge, no Nemesis bonus.
- IGNITE does **not** accelerate by itself: the 155 km/h cap, fire trail and wide FOV require holding Boost.

---

## 7. Shoves, grudges and rivalry

### 7.1 Shove flow

- One `ShoveHit` is produced by the attacker and resolved by the victim, returning a `ShoveResult`. This is the
  network seam used by LAN.
- Range box: **2.2 m lateral**, **1.8 m longitudinal**, **1.6 m height difference** (a rider high above or below
  can’t be shoved); wrong-side targets are rejected; riders dead ahead/behind count for either side. Cooldown **1 s**.
- Tap = light. Hold ≥ **0.3 s** or shove while boosting = heavy.
- Every shove:
  - victim loses **35% speed**,
  - victim is pushed sideways at **6 m/s** (light) or **10 m/s** (heavy), scaled by the victim’s toughness,
  - attacker gains **35% × 25% = 8.75%** of their own speed as a fraction,
  - boost is stolen as above,
  - victim gains grudge against the attacker if the victim is AI.
- Bail roll: light **20%**, heavy **50%**, multiplied by the victim’s toughness resistance.
- A shove hit that does not bail still steals the full hit-type boost and adds full grudge.
- IGNITE aura knocks are `Aura` hits: push only, 50% bail, flash, no steal/grudge/Nemesis.

### 7.2 Grudge (0–100)

- AI-only; the player holds none, and LAN partners hold none.
- Gains: light shove **+5**, heavy **+15**. AI-vs-AI grudges use the same rules; because Neutral AI never starts a
  fight, those feuds normally begin from a fight the player triggers.
- Revenge: knocking down the target drops the attacker’s grudge by **10**.
- No passive decay.
- Tiers: **Neutral 0–29**, **Annoyed 30–69**, **Nemesis 70–100**.
- Stored in `save.json` and loaded at startup. Saved on finish and application quit; “Reset rivalries” clears it.

### 7.3 Tier behaviour

| Tier | Behaviour |
|---|---|
| Neutral | Never starts a shove. Retaliates only against a rider that shoved it within the last **3 s**, at `1.0/s × (0.5 + aggression)`. |
| Annoyed | Contests its target’s line on straights, shoves the target at **1.2/s**, trash-talks. |
| Nemesis | Hunts the target everywhere, attempts heavy knockdowns within **3 m**, gets **+5% top speed** while behind the player, shows a pulsing red skull and NEMESIS tag. |

“Straight” = no kicker lip within 30 m ahead. “Hunt” range = 25 m.

A Nemesis knockdown pays **+50 boost** steal and **+15,000** straight into the banked score with a `NEMESIS DOWN!`
callout.

### 7.4 Trash talk

- Per-rider Annoyed and Nemesis line tables in `RiderBarks`.
- AI picks a line about **0.15/s** when within 30 m of its target; one AI line at a time; at most one per AI every
  **10 s**.
- HUD displays lines aimed at the player for 2.5 s, coloured by the rider.
- All ten riders have both sets; fallback lines exist for unknown IDs.

### 7.5 Announcer

`Announcer` pushes original text callouts through the HUD when:

- a clean landing has ≥2.5 s airtime → Big Air,
- a combo banks ≥3,000 → Combo,
- a bail → Bail,
- an uber starts → Uber,
- the player’s race position changes → Position,
- the player finishes with a rival within 7 m of the line → Photo Finish.

Each category has three lines; global rate limit 1.2 s; a synthesized sting plays with each line.

---

## 8. AI opponents

AI uses the normal physics and trick systems, driven by `AIInputSource`:

- **Line following:** targets its lane plus random jitter (±6 m every 1.5–3.5 s), looks ahead by
  `clamp(speed × 0.5, 4, 25) m`, clamps inside `halfWidth − 6 m`, and steers into the next gate within **120 m**.
- **Target choice:** the highest-grudge rider within **25 m**; below Annoyed it has no target and stays Neutral.
- **Race gates:** AI must pass the same checkpoints; a miss triggers the same 2 s frozen reset (without the black
  fade).
- **Shortcuts:** takes a route only when `Skill >= shortcut.AiSkill`.
- **Rubber band:** every AI gets a gentle catch-up/drop-off relative to the player:
  - if player is >40 m ahead: up to **+6%** top speed over 250 m,
  - if player is >60 m ahead (AI ahead): up to **−4%** top speed.
  - A Nemesis AI behind the player adds another **+5%**.
- **Speed control:** tucks when the player is not far ahead, boosts when >20 m behind and meter >0.3.
- **Jumps:** charges a jump within **12 m** of a kicker lip.
- **Air:** random spin direction and a 180° multiple based on Skill; attempts a grab while >0.2 s airborne and >1.5 m
  up; uses one uber per jump if in Uber State, >6 m high and Skill >0.5.
- **Combat:** per-tier shove logic from §7; never throws an unprovoked shove outside its grudge target.
- **Identity:** name, colour, stats, skill, aggression and board come from `RiderDef`; AI always uses the starter
  board and cycles outfits.

---

## 9. Modes, run flow and results

### 9.1 Mode enum and cycle

`GameMode`: **WorldCircuit → Race → Showoff → Freeride → Lan** (Tab cycles in that order). `PendingMode` is static and
survives scene reloads; `-mode <name>` can override it from the command line.

### 9.2 Run flow

1. Scene loads; riders are cast from the roster.
2. State = **Countdown**, everyone frozen, **3 s** countdown with beeps. LAN waits for both machines.
3. `GO!` → Running; timer starts.
4. Finish line trigger → `RiderFinished`; player combo banks; state = Finished.
5. Results text appears; Enter/A continues, R/Triangle retries, Tab/pause changes mode.

### 9.3 Race

- **Six riders**: player + five AI.
- Start grid: player at centre, z 10; AI at x −5/+5 z 8, x −10/+10 z 6 and x 0 z 4 (lanes stay with the body slots
  when the roster is recast).
- **Checkpoints:** one 40 m-wide gate between each pair of kickers; x offset up to ±10 m. Gate count is per layout:
  **5–9** (not a fixed 8).
- A gate is crossed when local z passes it inside `|x − gate.X| ≤ width/2`.
- Missing a gate:
  - freeze the rider,
  - fade the player’s screen to black over 2 s,
  - halfway through, teleport 4 m before the gate at zero speed,
  - release at **15 m/s** facing downhill,
  - pending combo is kept; ring/snowflake sweep is reset.
  - AI follows the same rule without the fade.
- Placement is live from course progress. Finishers keep their order; the HUD shows `1ST / 6` and gaps.
- Medal: 1st Gold, 2nd Silver, 3rd Bronze, 4th+ none.
- Respawn if out of bounds/stuck (see §4.9).

### 9.4 Showoff

- Solo; no rivals.
- Multiplier rings (`×2`, `×3`, `×5`) are placed at jump apexes; flying through one multiplies the **next** trick or
  grind from that jump. Taking a higher ring overrides a lower one. The effect is lost on **any** landing (plain
  landings too) and on a bail. Each ring works once per run.
- Golden snowflakes: **+5,000** straight into the banked score, once each per run.
- Medal thresholds: **Bronze 100,000 / Silver 200,000 / Gold 400,000**.
- Target time **75 s**; after that, **−1,000 per whole second** of overtime. Score is clamped at 0.
- The medal is judged live on the penalised score and fixed at the finish.
- HUD: score, live medal, next target, time left / `OVERTIME -n`, and a score bar with Bronze/Silver ticks toward
  Gold.

### 9.5 Freeride

- No rivals, no timer pressure; results still show score/time.
- Restart is the marker key:
  - tap = warp to the marker (or the start if none),
  - hold **0.5 s** = set the marker, grounded only,
  - warp restores the position, heading and speed captured when the marker was set,
  - marker survives scene restarts within the session, cleared when leaving the mode.
- Enter/A reloads the run; Tab changes mode.

### 9.6 World Circuit

- Four tiers × three tracks: two Race + one Showoff each.
- `GameModeManager.Mode` stays WorldCircuit; `ActiveRules` resolves to the picked track’s Race/Showoff rules.
- Results are recorded through `Progression`:
  - best medal, best score, best time per track,
  - beaten challengers,
  - new unlocks (tier, track, board, outfit, rider),
  - circuit points.
- Enter/A returns to the tier map; Retry reloads; HUD shows the tier/track title and circuit points.

### 9.7 Results text

- Race: `FINISHED 1st - 32.45s GOLD` (LAN: `YOU WIN` / `P2 WINS (time)`).
- Showoff: `SCORE 412,000 GOLD`, overtime breakdown if any, and all three thresholds.
- Freeride: `FREERIDE - 123,450 pts in 88.12s`.
- World Circuit adds `CIRCUIT POINTS n` and unlock lines.
- Bottom line lists the correct continue/retry/mode-change keys.

---

## 10. Courses, tracks and generated world

### 10.1 Course shape (centreline)

`CourseShape` stores control nodes:

- `Z` distance along the run, `Yaw` heading (+ right), `Pitch` downhill angle (8–24°), `Bank` (+ right edge lower),
  `HalfWidth` (17.5–40 m).
- Values ease with smoothstep between nodes. A single node = straight run.
- Frames are sampled every **2 m** from `−60 m` to past the finish, integrating position forward from the start line
  and backward for the lead-in.
- `CourseInfo` converts world ↔ local:
  - local **z** = distance along the centreline,
  - local **x** = across (on the banked surface),
  - local **y** = along the surface normal.
- `ToLocal` does a nearest-sample search plus six Newton projection passes; `ToLocalFlat` ignores height for scenery.
- Used for gates, rings, snowflakes, progress, respawns, AI lines, warps and LAN placement.

### 10.2 Ground generation

`CourseGround` builds at load:

- **Slab:** a ribbon mesh along the centreline, 2 m rows, 8 columns across, from −30 m to finish +100 m, with a mesh
  collider.
- **Walls:** invisible box colliders along both edges, 8 m pieces, 2 m thick, 6 m above / 10 m below the surface,
  plus overlapping back and end caps. No renderers.
- **Surface strips:** ribbon patches lifted 0.005 m, carrying `Surface` tags and materials for powder/ice/slush.
- **Shortcut lanes:** narrow ice ribbons lifted 0.02 m, tunnel shell (visual only), tunnel walls, glowing entry arch;
  fence routes get a breakable fence; rail-chain routes get arches through existing rails.
- **Caves:** visual vaulted ice shell (no collider), skylight holes, icicles, point lights. The floor remains the
  normal slab.

### 10.3 Course props and layout

- Every track gets a start line/arch at z 14 and six slalom gate props at z 45, 73, 101, 129, 157, 185, alternating
  ±12 m.
- Kickers are unit wedges with three sizes:
  - **S** 14 m wide, 6 m long, 20°,
  - **M** 16 m wide, 9 m long, 25°,
  - **L** 20 m wide, 12 m long, 30°.
- Rails are tubes; kicker shells replace the wedge’s look while the unit-wedge collider remains; checkpoint/start/
  finish arches are visual only, and the finish uses a separate trigger box.
- Finish: trigger box 4 m deep / 10 m high at the finish, finish arch 17 m high with checkered banner, checkered line.
- `CourseLayout` assets hold gates, rings and snowflakes in course-local coordinates. `CourseContent` spawns them at
  runtime:
  - gates only in Race,
  - rings/snowflakes only in Showoff.
- Rings/snowflakes are sweep-tested between frames, so they cannot be hit like walls.
  - ring test: crossing its z between two frames and passing within its radius of the centre,
  - snowflake test: distance from the frame segment ≤ **2 m**.
- Gate arches are 7.5 m tall; ring radii: **3.5 m** (×2), **2.5 m** (×3), **1.75 m** (×5).

### 10.4 Generated layout pattern

For a generated track:

- one 40 m gate between each pair of kickers, kept clear of rails and shortcut merges, x offset ±10 m;
- rings at the apex of a good pop: M kicker = lip +33 m, 13 m up; L kicker = lip +38 m, 17.5 m up; rail end +16 m,
  6.5 m up;
- snowflakes over S kickers (lip +13, 4 m up), over rails (rail z, 1.6 m above rail), and four edge flakes at
  z 450/750/1050/1350, 1.5 m up;
- Showoff thresholds and 75 s target are the same on every track.

### 10.5 Shortcut routes

Every track has at least two alternate routes, drawn from three kinds:

- **Tunnel** — authored narrow ice lane, rock shell, walls and glowing arch. Skill threshold varies.
- **Fence** — an open lane blocked by a breakable fence. A rider at ≥ **8 m/s** breaks it; otherwise it is a wall.
- **RailChain** — an open lane through existing rails, framed by arches.

All routes stay inside the normal course width, so progress, gates and respawns keep their meaning. The AI only takes
one when its Skill meets `AiSkill`. Two copies of the game can therefore follow different lines with no progress
exploit.

### 10.6 Set pieces

One scripted set piece per mountain, placed around **72%** of the track length (clamped, moved past kickers), with a
90 m trigger range:

| Mountain | Piece | Presentation |
|---|---|---|
| Summit Peaks | **Chasm Jump** | glowing arch, dark chasm band, camera pulls back and rises |
| Glacier Cavern | **Chasing Collapse** | avalanche wall follows behind the rider, camera pulls up |
| Neon Timberline | **Ring Jump** | giant ring + arch, camera pulls back, +10° FOV |
| Meltdown Caldera | **Chasm Jump** | glowing arch, dark chasm band, camera pulls back |

The trigger and props are in the scene; the camera treatment and callout are runtime. The piece fires once.

### 10.7 Tracks

All tracks are fully built (no placeholder scenes).

| Tier | Track | Id | Scene | Mode | Length | Start pitch | Start half-width | Theme |
|---|---|---|---:|---|---:|---:|---:|---|
| Summit Peaks | Summit Run | t1-1 | Greybox_Mountain | Race | 1600 m | 14° | 40 m | Summit |
| Summit Peaks | Ridge Run | t1-2 | Greybox_Ridge | Race | 1650 m | 15° | 38 m | Summit |
| Summit Peaks | Big Air Park | t1-3 | Greybox_Park | Showoff | 1560 m | 14° | 40 m | Summit |
| Glacier Cavern | Ice Shelf | t2-1 | Greybox_IceShelf | Race | 1520 m | 14° | 40 m | Glacier |
| Glacier Cavern | Crevasse Dash | t2-2 | Greybox_Crevasse | Race | 1700 m | 15° | 38 m | Glacier |
| Glacier Cavern | Frozen Falls Park | t2-3 | Greybox_FrozenFalls | Showoff | 1640 m | 13° | 40 m | Glacier |
| Neon Timberline | Pine Circuit | t3-1 | Greybox_PineCircuit | Race | 1580 m | 13° | 38 m | Neon |
| Neon Timberline | Lumber Line | t3-2 | Greybox_LumberLine | Race | 1600 m | 15° | 36 m | Neon |
| Neon Timberline | Neon Park | t3-3 | Greybox_NeonPark | Showoff | 1640 m | 13° | 40 m | Neon |
| Meltdown Caldera | Lava Chute | t4-1 | Greybox_LavaChute | Race | 1560 m | 16° | 34 m | Caldera |
| Meltdown Caldera | Ash Run | t4-2 | Greybox_AshRun | Race | 1740 m | 14° | 40 m | Caldera |
| Meltdown Caldera | Caldera Park | t4-3 | Greybox_CalderaPark | Showoff | 1620 m | 13° | 40 m | Caldera |

### 10.8 Track-by-track content

Each line lists kickers (size @ z), rails (x @ z, length), surface strips, caves, shortcuts, set piece and layout
counts (gates / rings / snowflakes).

**Summit Run (t1-1)** — 8 kickers: S0@215, S6@335, M−4@400, M4@660, M−3@820, L2@1150, M−5@1265, L3@1460.
Rails: −16@290×50, 14@760×60. Powder 530–610, ice 1080–1148. No cave.
Routes: **Berm Cut** (tunnel, 905–960, x−20, merge 25, skill 0.70) and **Fence Break** (465–510, x16, merge 22,
skill 0.55). Set piece: Chasm Jump. Layout: 7 gates / 8 rings / 8 flakes.

**Ridge Run (t1-2)** — 8 kickers: S0@345, M−6@500, L0@790, M7@905, M5@1190, L−3@1270, M5@1480, L0@1560.
Rails: 16@440×60, −12@1125×70. Ice 730–788, powder 1000–1060. No cave.
Routes: **Tree Line** (220–300, x−20, merge 35, skill 0.65) and **Fence Break** (565–610, x16). Chasm Jump.
7 / 9 / 7.

**Big Air Park (t1-3)** — 8 kickers: S0@200, M−4@330, L3@420, L0@750, M−6@860, L−2@1140, M6@1240, L0@1400.
Rails: −17@270×50, 17@680×60, −16@945×50, 16@1330×50. Ice 690–748, powder 1020–1080. No cave.
Routes: **Fence Break** (490–535, x−16) and **Rail Chain** (237–303, x−17, merge 10, skill 0.35).
Chasm Jump. 7 / 11 / 9.

**Ice Shelf (t2-1)** — 6 kickers: M−6@140, L2@420, M6@540, L0@900, M−5@1000, L4@1290.
Rails: −14@480×60, 14@880×60, −12@1310×60. Ice 400–620, 820–1060, 1230–1340; powder 660–720.
Cave 660–800, 20 m high. Routes: **Meltwater Line** (1120–1170, x−16, merge 25, skill 0.72) and **Fence Break**
(215–260, x16). Chasing Collapse. 5 / 9 / 7.

**Crevasse Dash (t2-2)** — 8 kickers: M−4@120, M5@380, L−2@490, M0@760, S6@880, L3@1120, M−6@1230, L0@1500.
Rails: 10@430×60, −8@800×60, 12@1160×60, −10@1540×60.
Ice 340–540, 700–760, 1080–1300, 1600–1680; powder 980–1040. Cave 990–1070, 15 m.
Routes: **The Narrows** (600–660, x−14, merge 20, skill 0.78) and **Fence Break** (190–235, x16).
Chasing Collapse. 7 / 11 / 9.

**Frozen Falls Park (t2-3)** — 8 kickers: S0@240, M−5@370, L3@470, L0@750, M−6@900, L4@1220, M−2@1350,
L0@1500. Rails: −18@300×50, 16@730×60, −16@980×50, 17@1300×50, −16@1450×50.
Ice 190–360, 960–1020, 1270–1330, 1460–1560; powder 540–600. Cave 670–750, 20 m.
Routes: **Fence Break** (140–185, x−16) and **Rail Chain** (267–333, x−18, merge 10, skill 0.35).
Chasing Collapse. 7 / 12 / 10.

**Pine Circuit (t3-1)** — 9 kickers: M−4@210, L3@330, S−2@610, M5@700, L0@800, M−5@1080, L4@1160,
L0@1380, M−3@1490. Rails: −15@385×44, 14@620×60, −13@1030×60, 12@1360×40.
Ice 575–610, 1335–1365; powder 900–940, 1240–1270. No cave.
Routes: **The Flume** (880–935, x−16, merge 25, skill 0.70) and **Fence Break** (465–510, x16).
Ring Jump. 8 / 12 / 9.

**Lumber Line (t3-2)** — 10 kickers: M−4@180, L3@300, S−2@550, M5@750, S0@900, M−5@980, L3@1040,
L0@1290, M−4@1420, L4@1510. Rails: −14@350×50, 12@770×20, 15@930×40, −15@1070×20, 14@1370×40,
−12@1460×40, 10@1560×30. Ice 150–190, 900–940, 1340–1380; powder 450–490, 1120–1160.
Cave 815–875, 14 m. Routes: **Ghost Train** (620–690, x−13, merge 25, skill 0.74) and **Fence Break**
(415–460, x16). Ring Jump. 9 / 15 / 13.

**Neon Park (t3-3)** — 9 kickers: S0@220, M−5@320, L3@420, L0@720, M−6@820, L4@930, L−2@1250, M5@1370,
L0@1500. Rails: −17@180×50, 16@530×60, −16@1030×60, 15@1450×40.
Ice 190–230, 760–800, 1400–1440; powder 610–650, 1130–1170. No cave.
Routes: **Fence Break** (615–660, x−16) and **Rail Chain** (492–568, x16, merge 10, skill 0.35).
Ring Jump. 8 / 12 / 9.

**Lava Chute (t4-1)** — 8 kickers: M−4@150, L3@240, M4@550, L−2@630, S0@820, M−5@960, L3@1200, M−3@1400.
Rails: −13@280×40, 12@480×50, 14@890×60, −12@1150×50, 13@1450×50.
Slush 180–240, 500–560, 860–920, 1250–1310, 1420–1480; ice 330–360, 1050–1080; powder 740–770.
Cave 900–960, 14 m. Routes: **The Fissure** (660–705, x−13, merge 30, skill 0.80) and **Fence Break**
(340–385, x16). Chasm Jump. 7 / 12 / 10.

**Ash Run (t4-2)** — 9 kickers: M−5@210, L3@330, S0@640, M−5@740, L3@880, L0@1140, M−4@1240, L4@1520,
M−3@1640. Rails: −15@400×50, 14@700×40, −14@1090×50, 12@1480×60.
Slush 240–300, 700–760, 1140–1200, 1540–1600; powder 500–540; ice 1340–1370. Cave 910–960, 13 m.
Routes: **The Vent** (780–840, x−15, merge 25, skill 0.82) and **Fence Break** (465–510, x16).
Chasm Jump. 8 / 12 / 9.

**Caldera Park (t4-3)** — 9 kickers: S0@210, M−5@320, L3@420, L0@500, M−6@760, L4@900, L−2@1280,
M5@1400, L0@1520. Rails: −17@180×50, 16@460×30, −16@730×40, 15@1000×50, −14@1440×40.
Slush 240–300, 1170–1210, 1480–1540; powder 610–650; ice 780–820, 1300–1330. No cave.
Routes: **Fence Break** (565–610, x−16) and **Rail Chain** (967–1033, x15, merge 10, skill 0.35).
Chasm Jump. 8 / 13 / 10.

### 10.9 Scenery

`MountainScenery` builds banks, a far terrain grid, forests, distant peaks and crowds from a per-track seed. It is
**visual only** (no colliders) and skips itself when there is no GPU.

- Near bank: 11 strips from the edge out to 60 m, narrower on the inside of bends.
- Far grid: 25 m cells, 800 m margin, sharing the same height function.
- Forest: `ForestTrees` per side, with clearings and no trees on steep faces; density rises near the run.
- Crowd stands: four per track, alternating sides, spaced 12%–92% along the course, 16–20 m wide, cut into level
  shelves in the bank. Spectators are generated 2D sprite cards (5 rows, three variants), no colliders.
- Distant peaks: a ring of low-poly peaks at 320–900 m depending on the theme.

Theme summary:

| Theme | Mood | Sun | Fog density | Forest/side | Ridges | Peaks | Signature |
|---|---|---|---:|---:|---:|---:|---|
| Summit Peaks | bright midday | 1.7 warm white | 0.0022 | 1500 | 280 m | 16, 380–760 m | snow banks, pines, blue sky |
| Glacier Cavern | cold blue | 1.15 pale blue | 0.0035 | 320 | 340 m | 14, 450–900 m | 52 seracs/side, vaulted caves |
| Neon Timberline | night | 0.5 cool blue | 0.0032 | 1900 | 210 m | 12, 320–640 m | string lights, sign, lodge, gondola, valley lights |
| Meltdown Caldera | sunset volcano | 0.95 orange | 0.0038 | 420 | 270 m | 10, 330–720 m | lava fissures, basalt, steam, ruined lifts, snow bridges, caldera lake |

Exact colours and light values live in `Assets/Settings/Themes/*.asset`.

Caldera lava, fissures, steam, basalt, snow bridges and ruined lift towers are **presentation only**: the slab
underneath stays continuous, so a missed line costs speed, never the run. Likewise, glacier seracs and cave shells
have no colliders. Crowd stands and forest meshes are visual only; only the slab, walls, kickers, rails and edge-tree
trunks are gameplay geometry.

### 10.10 Procedural props and meshes

- Inflatable arches for start/finish/checkpoints.
- Torus multiplier rings.
- Six-armed golden snowflakes.
- Rail tubes.
- Kicker shells with orange edge stripes.
- Cylinder/tube/box meshes for scenery, crowd stands and set pieces.

No imported models are used for the world; everything is low-poly, vertex-coloured and generated in code.

---

## 11. Roster, boards, outfits, progression and saves

### 11.1 Riders

Stats are 1–10, **5 = baseline**. Skill/aggression drive AI. Challenger tier `-1` = starter; otherwise the tier whose
Gold unlocks them.

| Rider | Id | Stats (Spd/Edg/Trk/Tgh) | Skill | Aggr. | Challenger | Colour | Tier-1 ubers | IGNITE uber |
|---|---|---|---:|---:|---:|---|---|---|
| Kaito | Kaito | 6/5/6/5 | 0.50 | 0.30 | starter | purple | Board Helicopter, Headspin Stall, Kaito Kick | Thunder Lotus |
| Mira | Mira | 7/6/4/5 | 0.75 | 0.30 | starter | green | Handstand Surf, Mirage Spin, Emerald Twist | Aurora Bloom |
| Jax | Jax | 5/4/5/8 | 0.60 | 0.60 | starter | yellow | Guitar Shred, Jackhammer, Crowd Surf | Big Rig Inferno |
| Sora | Sora | 5/8/6/3 | 0.70 | 0.20 | starter | cyan | Sky Walk, Cloud Ballet, Feather Drop | Stratosphere |
| Rook | Rook | 6/4/4/8 | 0.55 | 0.80 | starter | orange | Wrecking Ball, Castle Crush, Iron Cartwheel | Siege Breaker |
| Nova | Nova | 4/5/9/4 | 0.65 | 0.40 | starter | pink | Supernova Spin, Star Split, Orbit Flip, Comet Tail | Big Bang |
| Blaze | Blaze | 8/5/6/5 | 0.80 | 0.60 | tier 0 | red-orange | Phoenix Flip, Wildfire Method, Ember Twirl | Solar Flare |
| Frost | Frost | 5/9/6/4 | 0.85 | 0.40 | tier 1 | ice white | Glacier Slide, Snow Angel, Ice Sculpture | Absolute Zero |
| Volt | Volt | 6/5/9/4 | 0.85 | 0.50 | tier 2 | lime | Lightning Rod, Static Spin, Circuit Breaker | Overload |
| Onyx | Onyx | 6/5/4/9 | 0.90 | 0.70 | tier 3 | charcoal | Black Hole, Obsidian Roll, Eclipse | Event Horizon |

### 11.2 Stat maths

`RiderStats` is the only stat-to-multiplier mapping:

```
multiplier = 1 + (stat − 5) × 0.02      // stat 1 = 0.92×, stat 10 = 1.10×
```

Rider stat points + board delta are added, then clamped to 1–10. Career attribute points are added before that.

- **Speed:** every top speed and boost acceleration.
- **Edging:** turn rate, edge grip, Perfect Pop width.
- **Trick:** spin/flip rate; uber duration is divided by it.
- **Toughness:** `Resist = max(0.1, 2 − toughnessMultiplier)`, used for shove push taken, bail chance and wipeout
  duration. At stat 10 Resist is 0.9; at stat 1 it is 1.08.

### 11.3 Boards

| Board | Id | Speed | Edging | Trick | Toughness | Unlock |
|---|---|---:|---:|---:|---:|---|
| Standard | standard | 0 | 0 | 0 | 0 | starter |
| Ice Blade | iceblade | 0 | +2 | −1 | 0 | Gold every track of tier 1 |
| Rocket | rocket | +2 | −1 | 0 | 0 | Gold tier 2 |
| Spin Deck | spindeck | 0 | 0 | +2 | −1 | Gold tier 3 |
| Tank | tank | −1 | 0 | 0 | +2 | Gold tier 4 |

Each has a colour, a generated 1024² deck atlas (top/base/rail strip) and a low-poly shaped deck at runtime.

### 11.4 Outfits

| Outfit | Id | Unlock | Jacket accent | Mix | Pants | Helmet accent | Mix | Scarf |
|---|---|---|---:|---:|---|---:|---:|---|
| Team | team | free | identity colour | 0 | dark blue-grey | identity colour | 0 | no |
| Neon | neon | Gold on any tier-1 event (or tier Gold) | deep purple | 0.85 | dark purple | cyan | 0.25 | yes, cyan |
| Gold | gold | Gold on any tier-2 event (or tier Gold) | antique gold | 0.85 | dark olive | bright gold | 0.30 | yes, gold |

Textures are generated and tinted per part: puffer/shell/metal jacket, weave pants, brushed helmet, knit scarf. AI
riders cycle all three schemes. The scarf is a neck gaiter plus tail, hidden when the scheme has no scarf.

### 11.5 Unlocks and records

- **Track open:** previous track in the tier has at least Bronze.
- **Tier open:** every track in the previous tier has at least Bronze.
- **Board:** Gold on every track of its `RewardTier`.
- **Outfit:** Gold on a track of its tier, or tier Gold as fallback.
- **Challenger:** appears in the field once its `ChallengerTier` is Gold. Finish ahead of a debut challenger in a
  Race to beat them. Beat them (or reach the final tier) to make them playable.
- **Opponent field:** five riders — challengers debuting in the current tier first, then starters, then any other
  active challengers; never the player’s own rider. A debut challenger gets a race-start callout
  (`RIVAL CHALLENGER: NAME — FINISH AHEAD TO UNLOCK`).
- **Starting roster** is always playable.
- **Circuit points:** every best medal is worth **10 / 20 / 30** (Bronze/Silver/Gold), summed across all tracks.
- **Attribute points:** a new best medal pays **1 / 2 / 3** points (Bronze/Silver/Gold). `SpendAttributePoint` can
  spend them on Speed/Edging/Trick/Toughness, but **no front-end spending screen is present in the code**; the
  function is only exercised by the harness. Points do affect stats when spent.
- **Track record:** best medal, best score, best time.
- **Results** list newly opened tiers/tracks, boards, outfits, riders and rival debuts.

### 11.6 Save file

`Application.persistentDataPath/save.json`, version **3**. Writes are atomic (`.tmp`, replace). Unknown/corrupt
versions start fresh. Versions 1 and 2 migrate to 3.

Fields:

- `Version`
- `Grudges` — holder, target, value
- `Tracks` — id, medal, score, time
- `BeatenChallengers`
- `SelectedRider`, `SelectedBoard`, `SelectedOutfit`
- `AttributePoints`
- `SpentSpeed`, `SpentEdging`, `SpentTrick`, `SpentToughness`
- `UnlockedOutfits`

Harness/autopilot runs set `Persist = false`: they never read or write the player’s save.

---

## 12. HUD and menus

### 12.1 HUD layout

Built at runtime as a uGUI Canvas, reference **1920×1080**, `ScaleWithScreenSize`. All HUD art is code-drawn and
tinted at runtime: the radar dot, boost half-rings, flame tongue, Nemesis skull and edge vignette.

- **Top-left:** mode panel.
  - Race: `1ST / 6   TIME 12.34`, ahead/behind gaps, `GATE 3/8`.
  - Showoff: score, medal, next target, time left / OVERTIME, score bar with thresholds.
  - Freeride: marker state and controls.
  - World Circuit: tier/track title + circuit points.
  - LAN: partner status.
- **Top-right:** large score.
- Race split gaps (shown in the mode panel) are `course-distance difference ÷ max(5 m/s, player speed)`, with `--`
  when nobody is on that side. The radar maps course progress 0→1 from START at the top to FINISH at the bottom.
- **Right edge, vertical:** course radar, START at top, FINISH at bottom; player dot, rival dots, pulsing
  Nemesis skull.
- **Bottom-left:** speed in km/h.
- **Bottom-centre:** curved boost arc.
  - cyan = normal,
  - gold + flame border = SUPERCHARGED / Uber ready,
  - plasma white-blue = IGNITE,
  - label shows percentage, `SUPERCHARGED`, or `IGNITE UNLIMITED`.
- **Above boost arc:** trick ticker. At most **two** trick names at once: the live trick plus the most recent
  landed trick, or the two most recent landed tricks. Each has a freshness badge; combo score and live multiplier
  follow.
- **Right-middle:** I-G-N-I-T-E letters on an upper half-circle, each lit letter with a flame tongue and pop scale;
  flame bridge across the whole word in IGNITE. Below: combo timer and Uber timer bars.
- **Centre:** large callout (tricks, combo bank/lost, bail, perfect pop/landing, uber, letter, IGNITE, super state,
  checkpoints, shoves, set pieces, announcer lines), taunt text above it, results text below.
- **Overlays:** missed-gate black fade, screen-edge glow, screen-edge speed lines, Nemesis skulls over riders,
  countdown / `WAITING FOR PLAYER 2`, `ESC MENU & CONTROLS` hint for the first 10 s.
- **Subtitles setting** suppresses callout text (countdown still displays).

### 12.2 Front end

Runtime IMGUI, keyboard/gamepad navigable:

- **Main:** World Circuit, Quick Race, Showoff, Freeride, LAN 1v1, Quit.
- **Circuit map:** four tiers, track cards with mode, medal, best time/score, lock state, rewards. Shows circuit points.
- **Rider select:** roster list with lock state, board row, outfit row (Q/E or LB/RB), stat bars comparing rider vs
  board-adjusted stats, uber names.
- **Unlock notice:** lists new unlocks after an event.
- Selecting a rider saves the selection and launches.
- Quick Race uses the first Tier-1 track; Showoff uses the first Showoff track (Tier 1); Freeride and LAN use the
  first Tier-1 track.
- Harness/LAN flags (`-autopilot`, `-checks`, `-autoquit`, `-shot`, `-mode`, `-track`, `-lanpeer`) skip the front end
  and load the first track (or `-track`).

### 12.3 Pause menu

Esc / Select / Start opens a full-screen menu; time scale 0, audio paused, player inputs disabled.

Main items: Display, Audio, Camera, Accessibility, Controls, Remap Controls, Reset Rivalries, Resume, Restart Run,
Next Mode, Main Menu, Quit.

- **Display:** fullscreen/windowed, resolution, VSync, frame cap, graphics quality.
- **Audio:** master, music on/off, music level, mixer Music/SFX/Wind/Foley, your-rider level, opponents level.
- **Camera:** FOV 55–80°, landing shake 0–100%.
- **Accessibility:** reduced motion, colourblind palette, callout subtitles.
- **Controls:** full keymap page.
- **Remap:** 11 actions × keyboard/gamepad; capture any key/button; persists.
- **Reset rivalries:** clears the grudge table and saves.
- **Restart / Next Mode / Main Menu / Quit.**

---

## 13. Camera, effects and art

### 13.1 Chase camera

- Velocity-oriented chase: 7.5 m behind, 2.8 m up, 6 m look-ahead; position sharpness 6, rotation 10.
- Ignores rider yaw during spins; follows travel direction.
- Terrain avoidance raycast keeps the camera at least 1.2 m above ground.
- FOV:
  - base from settings (default 65°),
  - +8° at boost top speed (scaled by speed),
  - +7° while boosting,
  - +7° boost kick (scaled by speed),
  - **88°** absolute in IGNITE while boosting,
  - up to **~87°** in normal boost.
- Landing shake: strength from airtime, ×2 for a bail, scaled by the camera-shake setting and disabled by reduced
  motion.
- Big-air pull-back: up to **+2.6 m** distance / +0.78 m height at height >6 m and airtime >1.2 s; disabled by
  reduced motion.
- Set-piece framing:
  - Chasm Jump: +6 m distance, +2.4 m height,
  - Chasing Collapse: +3.5 / +3.2,
  - Ring Jump: +4 / +1.5, +10° FOV.

### 13.2 Speed lines

44 generated screen-edge lines. Intensity fades in from **65 km/h** and saturates at **145 km/h**; boost raises the
intensity and adds 0.45. Hidden entirely with reduced motion.

### 13.3 Fire and trails

- Blue/purple boost trail while boosting.
- IGNITE fire trail (orange/yellow), wider while boosting, with rising embers.
- Both hands get ember orbs, halos and fire trails for the duration of IGNITE.
- A flickering point light (range 6 m) warms the snow.
- Uber State pulses the board emission blue.
- `Snowbound/Fire` shader: alpha-blended ribbon/particle/shell modes, moving noise carves the silhouette; vertex
  colours carry the trail gradient.
- `Snowbound/UIFire` shader: alpha-blended sprite mask with noise erosion for HUD flames, letter tongues, bridge and
  SUPERCHARGED border.

### 13.4 Surface effects

Runtime particle system per rider:

| Surface | Look |
|---|---|
| Packed | white spray, moderate rate |
| Powder | heavy white plume, larger and slower |
| Ice | cyan shards/sparks, fast and small |
| Slush | grey-brown spray |
| Rail | yellow-orange grind sparks |

Landings burst particles in the landing surface’s look, scaled by airtime; grinds burst sparks.

### 13.5 Rider rig and poses

- The blocky prefab is turned into a procedural rig at runtime: hip pivot, torso/head/helmet/goggles, two-bone IK
  arms and legs, hands, scarf.
- Poses:
  - grounded stand, jump crouch/charge, tuck, brake, shove, nose/tail manual,
  - grind lean and boardslide,
  - air stand, six grabs (Indy, Melon, Tailgrab, Nosegrab, Method, Double Heelgrab) plus tweaks,
  - wipeout: falls onto the backside, lies flat, then sits up (timed to the wipeout length; no spinning).
- Uber poses are selected by name archetype: flip, board spin, hand plant/crowd surf, method/grab, vertical spin;
  name hashing varies angles and foot lift, so every rider’s ubers look different. Each runs the same timeline: grab
  (the uber’s fixed grab), feet slip out and hang free under the hips, whole-turn trick, catch, feet back in, let go.
  The grabbing hand keeps the board, except in the board-spin type, which tosses and re-catches it. IGNITE ubers are
  bigger again (board and feet lift, torso roll, extra turn).
- `RiderVisual` adds tip height to grab targets so nose/tail grabs touch the raised deck.
- Aura knocks flash the whole rider ember for 0.5 s.

### 13.6 Board art

- Runtime deck mesh: 24 segments, chamfered rails, tapered tips starting at 32% of the board, tip rise 1.6× board
  thickness (0.112 m at prefab scale).
- Atlas layout: top 0.00–0.20, base 0.20–0.40, rail edge 0.40–0.46.
- Each board has a generated 1024² atlas with its name; missing art falls back to the board colour.

### 13.7 World art

- Procedural low-poly banks, ridges, forest, peaks, crowds.
- `Snowbound/Stylized` shader: toon ramp lighting, vertex colours, world-space snow grain and sparkle, per-material fog.
- `Snowbound/Sky` shader: gradient sky plus stretched noise clouds thinning at the horizon.
- Glacier caves and seracs, neon signs/lights/lodge/gondola, caldera lava/steam/basalt are all generated.
- Display font: generated all-caps `SnowboundDisplay.ttf`; fallback `LegacyRuntime.ttf`.
- Rider outfit textures and board atlases are generated by Python scripts under `scripts/art`.

### 13.8 Best-trick replay

`ReplayDirector` records a rolling **420-frame** (~7 s at 60 fps) ring of the player’s position/rotation. It keeps the
highest-scoring landed trick, then at the results screen plays that clip back at **0.35× speed** with a translucent
cyan ghost (board + capsule body) and a `BEST TRICK REPLAY` callout. Once played it stays hidden. Recording allocates
fixed arrays, so it does not churn the managed heap.

---

## 14. Audio

### 14.1 Mixer

Generated `Resources/GameMixer.mixer`:

```
Master
├── Music
│   └── MusicLead
├── SFX
├── Wind
└── Foley
```

- Exposed volumes: `MasterVolume`, `MusicVolume`, `MusicLeadVolume`, `SfxVolume`, `WindVolume`, `FoleyVolume`.
- Snapshots: **Ground** (low-pass open 22 kHz) and **Air** (low-pass **650 Hz**, Wind **+3 dB**).
- Air snapshot engages while airborne above **6 m**; transition in **0.35 s**, back in **0.12 s**. Once ducking
  starts it holds for the rest of that airtime.

### 14.2 Music

- Front end: loops `Resources/MenuMusic/Summit_Breath.mp3`.
- Runs: shuffled playlist of `Resources/Music/Carve_the_Ridge.mp3` and `Frozen_Starting_Gate.mp3`, one track at a
  time until the finish line; stops/fades at the goal; restarts from the top on each reload.
- Fade time 1.5 s. Music on/off and volume from settings.
- Reactive `MusicDirector` layers:
  - `LayerLevel = clamp(0.25 + 0.5×speed01 + 0.22×air + 0.35 if super)`,
  - landing surge decays over 0.9 s,
  - lead group gain = layer × 0.8; quiet lead/pulse loops synthesized at 44.1 kHz.

### 14.3 Rider audio

- Player is 2D; rivals are 3D with 70 m max distance and Doppler.
- Loops: wind, packed carve, powder hush, ice scrape, rail grind, boost loop. Crossfade by surface/speed/steer/brake.
- One-shots: pop, clean/sloppy landing, powder/ice landing layers, bail, hit, rail clank, grab rustle, trick chime,
  combo bank/lost, IGNITE letter note, uber rise, uber-state chord, super-state cue, IGNITE impact, boost start, empty
  meter, countdown beep, GO, finish jingle, crowd cheer, announcer sting.
- Countdown beeps on 3/2/1; GO and FINISH; 2D crowd cheer on the player’s finish.

### 14.4 Synthesized SFX

All non-music clips are generated at runtime (mono, 44.1 kHz) and cached. Examples:

- pentatonic IGNITE letter notes (C5–C6),
- filtered-noise pops/landings/bails,
- metallic grind with scheduled clatter,
- powder and ice loops,
- turbine boost loop with jet hiss,
- finish-line crowd with 90 scheduled claps and whistles.

Music is the only imported audio; the rest is procedural.

---

## 15. Settings, accessibility and remapping

### 15.1 Display

- Windowed/fullscreen.
- Fixed resolutions: **1280×720, 1600×900, 1920×1080, 2560×1440, 3840×2160** (default 1080p).
- VSync on by default; frame caps **30, 60, 90, 120, 144, 165, 240** (default 120; headless 60).
- Frame pacing is always applied; there is deliberately no “unlimited” option.

### 15.2 Quality presets

| Preset | Unity level | Render scale | MSAA | Shadow distance |
|---|---|---:|---:|---:|
| Low | Mobile | 0.70 | 1× | 25 m |
| Medium | Mobile | 0.85 | 2× | 40 m |
| High (default) | PC | 1.00 | 2× | 60 m |
| Ultra | PC | 1.00 | 4× | 100 m |

### 15.3 Camera / accessibility

- FOV **55–80°** (default 65).
- Landing shake **0–100%** (default 100).
- Reduced motion: disables the boost FOV kick, the IGNITE wide FOV, boost/landing shake, speed lines and air pull-back;
  base FOV and chase remain.
- Colourblind palette: swaps cyan/gold/red for blue/orange/white; freshness uses blue vs amber.
- Subtitles: callouts on/off (default on).

### 15.4 Audio settings

- Master 0–10 steps (default 8).
- Music on/off; music channel default 6.
- Mixer groups: Music 6, SFX 10, Wind 10, Foley 10.
- Your rider 10, opponents 6.
- All in `PlayerPrefs`; applied every frame to the mixer.

### 15.5 Persistence

- Settings: `PlayerPrefs` (`settings.*`, `input.*`).
- Career: `save.json` (v3).
- Selected outfit/rider/board: `save.json`.
- Grudges: `save.json`.

---

## 16. LAN 1v1

### 16.1 Transport

- Plain UDP, no third-party package. Survives scene reloads via `DontDestroyOnLoad`.
- Data socket on a random port; discovery binds the first free port in **47777–47780** exclusively.
- Beacons every **0.5 s** to broadcast, loopback, each interface’s broadcast address, and optional `-lanpeer <ip>`
  unicast targets.
- Magic `SBI1`; packet header: magic, type, sender id, round.
- Message types: Beacon, Ready, Start, State, Hit, HitResult, Finish, Restart, Bye.
- First other copy heard becomes the partner. Lower session id is host and starts the countdown after both scenes
  are loaded. Peer timeout **5 s**.
- Restart bumps the round on both sides; packets from other rounds are dropped. Three Restart sends.

### 16.2 Race link

- Two humans, no AI. The first AI body becomes P2; its `AIInputSource` is disabled and `NetInputSource` added.
- Host starts left, guest right; P2 labelled `P2`.
- Each machine is authoritative over its own rider.
- State sent at **30 Hz**: position, velocity, rotation, state, input axes, flags (jump/boost/grab/tweak/IGNITE),
  press, grab kind, uber count, boost meter.
- Remote rider is simulated locally and corrected toward received state with blend **0.3**; snap if error > **5 m**.
- Bails replicate as state. IGNITE state replicates so the partner’s hand aura shows.
- Shoves/aura knocks on the partner are sent as `ShoveHit` and resolved on the partner’s machine; the result is sent
  back as `ShoveResult`.
- Each side reports its own finish time; the faster time wins on both screens even if the message is late.
- Enter/A or R/Triangle after the finish restarts both machines; Tab leaves LAN and tells the partner.
- No grudge or Nemesis between human players.
- `Status` line: searching / vs name / HOST / LAN unavailable.

---

## 17. Platform, build and test tooling

### 17.1 Platform

- Unity **6000.7.1f1**, URP, Input System (active input handler = 1).
- macOS: Universal x64+ARM64, Metal only.
- Linux: x86_64, Vulkan with OpenGL Core fallback.
- Windows: x86_64 (`BuildScript.BuildWindows`, needs Unity's Windows Build Support (Mono) module), default graphics APIs.
- Product name `SNOWBOUND IGNITE`, company `Snowbound`, bundle `com.snowbound.ignite`, version **0.1.1** (Player Settings `bundleVersion`; not shown in game).
- Default window 1600×900, resizable, windowed, runs in background.
- VSync on for every quality level; frame pacing guards against uncapped high-refresh swap chains.
- Builds use Development options unless `-releaseBuild` is passed; scenes from build settings.

### 17.2 Editor tools

- `Snowbound ▸ Build Greybox Scene` — rebuild all content.
- `Snowbound ▸ Sync GameData` — re-link tiers/scenes without rebuilding.
- `Snowbound ▸ Build Audio Mixer` — rebuild `GameMixer.mixer`.
- `Snowbound ▸ Build macOS Player` / `Build Linux Player` / `Build Windows Player`.
- `TrackPreview` — headless GPU renders of every track from four views.
- `RiderPreview` — headless GPU renders of every rider pose/outfit from four angles.
- `MixerBuilder`, `ProjectSetup`, `BuildScript`.

### 17.3 Headless harness

Flags: `-autopilot`, `-cheatboost`, `-loopcourse`, `-autoquit <s>`, `-shot <path>@<s>`, `-checks <list>`.

Autopilot drives through kickers, spins, grabs, ubers (alternating the Uber button and a Tweak press), grinds, manual,
gates and rail lanes; `-cheatboost` keeps the
meter full; `-loopcourse` warps back to the start after the finish so long checks accumulate.

Checks:

`lap`, `trick`, `combo`, `ignite`, `surfaces`, `landing`, `points`, `press`, `letters`, `rivalry`, `gates`, `chain`,
`stats`, `progress`, `presentation`, `course`, `settings`, `remap`, `migration`, `perf`, `airtime`, `perfectland`,
`speedfx`, `tweak`, `groundchain`, `uberset`, `superstate`, `routes`, `announcer`, `musicstate`, `replay`.

Mode-only checks: `lan`, `showoff`, `freeride`, `soak`.

Each check prints `CHECK <name> PASS/FAIL` and a final `RESULT PASS/FAIL`; exit code 0/1. The `soak` check passes after
55 s; `scripts/soak.sh` additionally runs a 5 s perf window (fps + managed heap growth) on every track and mode.

### 17.4 Headless behaviour

- No audio components; `AudioListener` muted.
- No screenshots (`-shot` needs rendering).
- `MountainScenery` skips itself without a GPU.
- Harness runs keep saves/grudges in memory.
- One player instance at a time for perf; multiple copies can starve the frame loop.

---

## 18. Code/documentation mismatches and quirks

These are worth knowing because they affect what the code actually does:

1. **Air gravity is 14 m/s²**, not the GDD’s 24. Grounded stick force remains 35; slope gravity remains 22.
2. **Clean-landing tilt tolerance is 40°**, not the GDD’s 35°. Yaw never bails; it only scales speed loss.
3. **Perfect Landing uses 15° tilt / 15° yaw / 0.4 s air** in `RiderTuning`, the asset and `DECISIONS.md` D9.3.
4. **Plain landings give no boost.** The GDD’s +10 clean-landing boost is superseded; only Perfect Landing gives
   +15, and tricks/grinds/manuals/wall rides/shoves fill the meter.
5. **Boost amounts are stored 0..1**, displayed 0–100. GDD values are divided by 100.
6. **Save version is 3**, and v1/v2 migrate; old comments still say “version 2”.
7. **Race gate count is per-track layout, 5–9**, not a fixed 8.
8. **Grudges live in `save.json`**, not `PlayerPrefs`.
9. **The HUD’s SUPERCHARGED label says `[TWEAK]`** and does not name the bound key; keyboard `U` also works.
10. **Attribute points have data and spending functions but no front-end spending UI**; only the harness spends
    them.
11. `Screen.SetResolution` is skipped in batch mode.
12. `MinSpeedToBoost` exists on `BoostManager` but is not used by the boost gate; meter and freeze/wipeout state are
    the real conditions.
13. `BoardController` still carries legacy serialized jump/air fields (`OllieSpeed`, `HeldMultiplier`,
    `PeakMultiplier`, `AirGravity`) for prefab compatibility; the live values come from `RiderTuning`.
14. A completed uber set can re-trigger the 8 s Super State on later landings, because the landed-name set is kept
    for the run.
15. Completion/exit of Uber State at a full meter blocks re-latching until the meter dips below full and refills.
16. The GDD says “unlimited boost” in IGNITE; the code locks the meter full, but the 155 km/h cap and effects still
    require holding Boost.
17. `Announcer`/`ReplayDirector`/`MusicDirector` are added by the HUD at runtime, not serialized in the scene.
18. Music is imported MP3; every other sound is synthesized at runtime.

---

## 19. Source map

| Area | Files |
|---|---|
| Input | `Assets/Scripts/Input/RiderInputSource.cs`, `PlayerInputSource.cs`, `InputBindings.cs`, `AIInputSource.cs`, `NetInputSource.cs` |
| Physics | `Assets/Scripts/Rider/BoardController.cs`, `Rail.cs`, `Surface.cs`, `RiderTuning.cs`, `RiderStats.cs` |
| Tricks / boost | `Assets/Scripts/Systems/TrickSystem.cs`, `BoostManager.cs` |
| Rivalry | `Assets/Scripts/Systems/RivalSystem.cs`, `GrudgeStore.cs`, `RiderBarks.cs` |
| Modes / rules | `Assets/Scripts/Systems/GameModeManager.cs`, `CourseContent.cs`, `CourseLayout.cs`, `Freeride.cs`, `FinishLine.cs` |
| Course | `CourseShape.cs`, `CourseInfo.cs`, `CourseGround.cs` |
| World art | `Assets/Scripts/World/MountainTheme.cs`, `MountainScenery.cs`, `PropMeshes.cs`, `SetPieceDirector.cs` |
| Roster / progression | `GameData.cs`, `RiderDef.cs`, `BoardDef.cs`, `OutfitDef.cs`, `Progression.cs`, `SaveGame.cs`, `Session.cs` |
| Rider visuals | `Assets/Scripts/Rider/RiderVisual.cs`, `RiderPoses.cs`, `RiderOutfit.cs`, `BoardArt.cs` |
| HUD / menus | `Assets/Scripts/UI/HUDController.cs`, `HudSprites.cs`, `GameFont.cs`, `SettingsMenu.cs`, `FrontEndMenu.cs` |
| Camera / FX | `Assets/Scripts/Camera/ArcadeCamera.cs`, `Assets/Scripts/FX/IgniteFX.cs`, `SurfaceFX.cs`, `SpeedFx.cs`, `FireMaterials.cs` |
| Audio | `Assets/Scripts/Audio/GameAudio.cs`, `RiderAudio.cs`, `MusicState.cs`, `AudioMix.cs`, `SfxSynth.cs` |
| Networking | `Assets/Scripts/Net/LanSession.cs`, `LanRaceLink.cs` |
| Settings | `Assets/Scripts/Systems/GameSettings.cs`, `FramePacing.cs` |
| Authoring / build | `Assets/Scripts/Editor/GreyboxBuilder.cs`, `BuildScript.cs`, `ProjectSetup.cs`, `MixerBuilder.cs`, `RiderPreview.cs`, `TrackPreview.cs` |
| Test harness | `Assets/Scripts/Debug/AutoTestHarness.cs` |
| Data | `Assets/Resources/GameData.asset`, `Assets/Settings/RiderTuning.asset`, `Assets/Settings/Roster/*`, `Assets/Settings/Shapes/*`, `Assets/Settings/Themes/*`, `Assets/Settings/*Course.asset`, `Assets/Resources/Outfits/*` |
| Shaders | `Assets/Shaders/Stylized.shader`, `Sky.shader`, `Fire.shader`, `UIFire.shader` |
