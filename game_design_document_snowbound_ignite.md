# SNOWBOUND: IGNITE — Master Game Design & Technical Specification

> Owner decisions in `DECISIONS.md` override this document where they differ.

**Target Platform:** macOS (Apple Silicon M1–M4+, Universal Binary, Metal Graphics API)  
**Engine:** Unity 6 (Universal Render Pipeline / URP)  
**Genre:** High-Speed Arcade Snowboarding / Combative Downhill Racing  
**Core Loop:** `Carve & Tuck -> Launch -> Chain Tricks & Grinds -> Fill Boost -> Land Uber Tricks -> Spell I-G-N-I-T-E -> Unlimited Boost Sprint`

---

## 1. Core Physics & Movement Specification (`BoardController.cs`)

**SNOWBOUND: IGNITE** uses a custom kinematic/hybrid rigidbody arcade physics controller rather than realistic snow simulation. The board must feel weighty when carving, magnetic on rails, and forgiving upon landing.

### 1.1 Speed & Gravity Parameters
* **Base Cruise Speed (No Tuck):** $75\text{ km/h}$ ($20.8\text{ m/s}$) on a $15^\circ$ downward slope.
* **Tuck Top Speed (No Boost):** $105\text{ km/h}$ ($29.2\text{ m/s}$). Holding the Tuck input lowers the rider's center of mass, reduces aerodynamic drag by about $49\%$ (whatever the $75 \rightarrow 105\text{ km/h}$ targets require on the $15^\circ$ slope), and reduces turn responsiveness by $40\%$.
* **Standard Boost Top Speed:** $135\text{ km/h}$ ($37.5\text{ m/s}$) with an instantaneous acceleration impulse of $+18\text{ m/s}^2$.
* **IGNITE Mode Top Speed:** $155\text{ km/h}$ ($43.1\text{ m/s}$) with persistent fiery trail VFX and dynamic camera FOV widening ($65^\circ \rightarrow 88^\circ$).
* **Sticky Slope Gravity:** Downward normal force scales with slope angle ($35\text{ m/s}^2$ grounded vs. $24\text{ m/s}^2$ airborne) so the rider hugs undulating terrain instead of unintentionally bouncing off small bumps.

### 1.2 Surface Material Modifiers
| Surface Type | Friction Multiplier | Max Speed Modifier | Turn Grip | Audio / VFX Feedback |
| :--- | :--- | :--- | :--- | :--- |
| **Packed Snow** | $1.0\times$ | $100\%$ | $100\%$ | Standard white snow spray |
| **Deep Powder** | $1.35\times$ | $82\%$ | $115\%$ | Heavy particle plume; deeper carve trenches |
| **Blue Ice** | $0.45\times$ | $112\%$ | $55\%$ | High-pitched scraping SFX; spark/ice-shard spray |
| **Metal / Wood Rail** | $0.15\times$ | $105\%$ | Spline-locked | Metallic grind sparks; rhythmic clatter |

### 1.3 Jump, Air Control & Auto-Leveling
* **Pre-Wind (Ollie Charge):** Holding Jump compresses the rider's knees, building a charge multiplier that rises from $\times 1$ (tap) to $\times 1.5$ at the $0.66\text{ s}$ sweet spot. Releasing exactly on the sweet spot (a narrow $\sim 0.06\text{ s}$ window) gives a **Perfect Pop** of $\times 3.3$; holding past it falls back to $\times 1.5$. Launch speed is $8\text{ m/s} \times \sqrt{\text{multiplier}}$: $8\text{ m/s}$ tap, $\approx 9.8\text{ m/s}$ held, $14.5\text{ m/s}$ Perfect Pop. Jump height scales linearly with the multiplier.
* **Air Rotations:**
  * **Spins (Yaw):** $540^\circ/\text{sec}$ base angular velocity (scales with rider's *Trick* stat).
  * **Flips (Pitch/Roll):** $480^\circ/\text{sec}$ base angular velocity.
  * Both rates scale by $\sqrt{\text{charge multiplier}}$ of the pop (up to $\approx \times 1.8$ on a Perfect Pop).
* **Landing Tolerance & Auto-Level:** When within $2.5\text{ m}$ of the ground while descending, the board smoothly auto-levels if pitch/roll are within $\pm 35^\circ$ of the slope normal and yaw is within $\pm 40^\circ$ of travel direction.
* **Wipeout (Bail) Condition:** Landing outside the $\pm 35^\circ / \pm 40^\circ$ tolerance triggers a ragdoll/tumble wipeout ($1.6\text{ s}$ recovery), forfeiting the active unbanked combo and draining $30\%$ of the current Boost Meter.

---

## 2. Boost & `I-G-N-I-T-E` Progression System (`BoostManager.cs`)

The Boost Meter is a continuous $0\text{ to }100$ floating-point gauge anchored at the bottom-center of the HUD.

### 2.1 Boost Gain & Drain Rates
* **Clean Landing (No Tricks):** $+10\text{ Boost}$
* **Standard Trick Combo Banked:** $+\left(\text{Combo Score} \times 0.004\right)\text{ Boost}$ (capped at $+45$ per landing)
* **Shoving / Knocking Down a Rival:** $+25\text{ Boost}$ stolen directly from the victim's meter
* **Boost Consumption Rate:** $-16\text{ Boost/sec}$ while holding Boost
* **Uber Unlock Threshold:** Reaching **$100\text{ Boost}$** shifts the gauge into **SUPERCHARGED** state (pulsing amber-white flame border), unlocking **Uber Tricks** as long as Boost remains $\ge 25\%$.

### 2.2 Spelling `I-G-N-I-T-E`
Across the top-center of the HUD sits the 6-letter emblem: **`[ I ] [ G ] [ N ] [ I ] [ T ] [ E ]`**.
1. **Triggering a Letter:** Successfully landing **any Uber Trick** (without bailing) illuminates the next sequential letter with a burst of fire and an announcer callout.
2. **Letter Thresholds:**
   * **Letters 1–5 (`I - G - N - I - T`):** Each lit letter grants a permanent $+2\%$ base top-speed bonus for the current run and immediately refills $+35\text{ Boost}$ upon landing.
   * **Letter 6 (`E` — Full Word Complete):** Activates **IGNITE MODE** for the remainder of the run.
3. **IGNITE Mode Effects:**
   * **Infinite Boost:** Boost meter locks at $100\%$ and burns blue-white plasma; player can hold Boost indefinitely without depletion.
   * **Super Uber Access:** Unlocks the character's signature **Tier-2 "Ignite Uber"** (worth $25,000$ base points).
   * **Aggressive Aura:** Touching rivals while boosting in IGNITE mode automatically knocks them aside without needing to press the shove button.

---

## 3. Trick, Grab & Combo Architecture (`TrickSystem.cs`)

### 3.1 Trick Categories & Base Point Values
* **Spins & Flips:**
  * $180^\circ$: $500\text{ pts}$ | $360^\circ$: $1,200\text{ pts}$ | $540^\circ$: $2,200\text{ pts}$ | $720^\circ$: $3,500\text{ pts}$ | $900^\circ+$: $5,000\text{ pts}$
  * Off-Axis / Rodeo / Misty Flips: $+50\%$ bonus over flat spins.
* **Board Grabs (Left/Right Triggers + Directional Input):**
  * Standard Grabs (Indy, Mute, Melon, Stalefish, Nose, Tail): $800\text{ pts/sec}$ held.
  * Tweaked Grabs (holding Grab + pressing Tweak button): $1,400\text{ pts/sec}$ held.
* **Rail Grinds & Flatland Presses:**
  * Rail Grind (50-50, Boardslide, Nosepress, Tailpress): $1,000\text{ pts/sec}$ + $+1\times$ Combo Multiplier per rail transition.
  * Flatland Manual/Press (Nose/Tail buttering on snow): Links airborne combos across flat ground for up to $3.0\text{ seconds}$ before balance meter expires.
* **Uber Tricks (Requires Supercharged Boost + Uber Modifier Button + Grab Input):**
  * **Tier-1 Ubers (3–4 animations per character):** Rider detaches feet from bindings mid-air (e.g., *Board Helicopter*, *Headspin Stall*, *Handstand Surf*, *Guitar Shred*). Awards **$10,000\text{ base pts}$** + **1 Letter of `I-G-N-I-T-E`**.
  * **Tier-2 Ignite Uber (1 signature move per character):** Available only during IGNITE Mode. Awards **$25,000\text{ base pts}$**.

### 3.2 Diminishing Returns (Freshness Decay)
To prevent players from spamming the exact same spin or grab down the mountain, `TrickSystem.cs` stores a rolling history of executed trick IDs during the active run:
* **1st Execution ("FRESH!"):** $100\%$ point value
* **2nd Execution:** $60\%$ point value
* **3rd Execution:** $30\%$ point value
* **4th+ Execution ("STALE"):** $10\%$ point value (minimum floor)
* *Note:* Performing **3 distinct tricks** in a single combo partially refreshes older tricks by $+1$ tier.

### 3.3 Combo Scoring Formula
$$\text{Banked Score} = \left( \sum (\text{Trick Base Points} \times \text{Freshness Multiplier}) \right) \times \text{Combo Chain Multiplier}$$

---

## 4. Roster Stats & Rivalry Combat System (`RivalSystem.cs`)

### 4.1 Character Attributes (1–10 Scale)
Every eccentric rider on the roster has four core stats modified by their selected snowboard:
1. **Speed:** Governs maximum tuck velocity and boost acceleration efficiency.
2. **Edging:** Governs carving turn radius, ice grip, and pre-wind jump stability.
3. **Trick:** Governs mid-air spin/flip angular velocity and Uber Trick animation speed (allowing tighter landing windows).
4. **Toughness:** Governs shove knockback force, resistance to being knocked down, and wipeout recovery speed.

### 4.2 Proximity Combat (Shoving & Knockdowns)
* **Trigger:** Pressing **Shove Left** or **Shove Right** when an opponent is within $2.2\text{ m}$ laterally and $1.8\text{ m}$ longitudinally.
* **Light Shove (Tap):** Pushes opponent $3.5\text{ m}$ laterally, disrupts their carve line, and steals $+10\text{ Boost}$.
* **Heavy Knockdown (Hold $0.3\text{ s}$ or Shove while Boosting):** Triggers a full-contact elbow/board smash that forces the opponent into a wipeout, steals $+25\text{ Boost}$, and increments the **Grudge Meter**.

### 4.3 Persistent Grudge & AI Nemesis System
`RivalSystem.cs` maintains a persistent `Dictionary<string, float>` (`grudgeScore` from $0\text{ to }100$) between the player and every AI character across the entire World Circuit:
* **0–29 (Neutral):** AI races standard spline lines and only shoves defensively if crowded.
* **30–69 (Annoyed):** AI actively steers toward the player on straightaways to contest rails and ramps; plays mid-race trash-talk voice lines.
* **70–100 (NEMESIS — Red Skull Icon over Rider):**
  * AI receives a $+5\%$ rubber-band speed boost when behind the player to stay within striking distance.
  * AI actively attempts heavy knockdowns whenever within $3\text{ m}$ of the player.
  * Knocking down a **Nemesis** rewards **$2\times$ Boost steal ($+50$)** and **$15,000\text{ Showoff/Race bonus points}$**.

---

## 5. Game Modes & Progression Rules (`GameModeManager.cs`)

### 5.1 World Circuit (Career Mode)
* **Structure:** 4 Mountain Tiers (Summit Peaks, Glacier Cavern, Neon Timberline, Meltdown Caldera), each containing **3 tracks** (2 Race events + 1 Showoff event).
* **Medal Requirements:**
  * **Race Events:** 3rd Place = Bronze, 2nd Place = Silver, 1st Place = Gold.
  * **Showoff Events:** Surpassing Bronze, Silver, or Gold point thresholds before crossing the finish line.
* **Progression:** Earning at least **Bronze** unlocks the next track; earning **Gold** across a tier unlocks new boards, outfits, and rival challengers.

### 5.2 Race Mode
* **Participants:** Player + 5 AI Rivals (6 riders total).
* **Rules:** Point-to-point downhill sprint through sequential wide checkpoint gates. Missing a checkpoint triggers a $2.0\text{ s}$ fade-reset back to the missed gate. Placement at the finish line determines victory.

### 5.3 Showoff Mode
* **Participants:** Solo run (with ambient crowd cheer meters).
* **Rules:** No opponent racers; instead, the course is populated with floating **Multiplier Rings** ($2\times$, $3\times$, $5\times$ rings positioned off big kickers and high rails) and **Golden Snowflakes** ($+5,000\text{ pts}$). Crossing the finish line after the target timer expires applies a time-decay penalty ($-1,000\text{ pts/sec}$).

### 5.4 Freeride Mode
* **Rules:** Zero timers, zero crowds, zero rivals. Instant **Session Marker** placement (`Set Marker` / `Warp to Marker`) so players can repeatedly practice specific ramps, secret shortcut tunnels, and Uber Trick lines.

---

## 6. Controls Mapping (macOS Gamepad & Keyboard)

| Action | PlayStation / Xbox Controller | macOS Keyboard |
| :--- | :--- | :--- |
| **Carve / Air Spin & Flip** | Left Stick | `W` `A` `S` `D` or Arrow Keys |
| **Tuck (Aerodynamic Crouch)** | Left Stick Down / `L3` | `S` / `Down Arrow` (Grounded) |
| **Jump (Hold to Pre-Wind)** | `Cross` (PS) / `A` (Xbox) | `Spacebar` |
| **Boost / Ignite** | `Square` (PS) / `X` (Xbox) / `R2` | `Left Shift` |
| **Grabs (Left / Right / Dual)** | `L1` / `R1` / `L1 + R1` | `J` / `K` / `L` |
| **Uber Trick Modifier** | `Triangle` (PS) / `Y` (Xbox) + Grab | `U` + Grab Key |
| **Shove Left / Shove Right** | `Circle` (PS) / `B` (Xbox) + Stick L/R | `Q` (Left) / `E` (Right) |
| **Flatland Press / Manual** | Right Stick Up / Down | `I` (Nose) / `M` (Tail) |
| **Freeride Warp to Marker** | `D-Pad Up` | `R` |

---

## 7. HUD Layout & Visual/Audio Feedback Spec

1. **Top-Center (`I-G-N-I-T-E` Bar):** Six angled metallic letters. Unlit letters are dark translucent slate; lit letters pulse with animated orange/cyan fire shaders. When all 6 ignite, flames bridge across the entire word.
2. **Top-Left (Position / Score):**
   * *Race:* `1st / 6` + Split time to rival ahead/behind.
   * *Showoff:* Current Score vs. Gold Medal Target bar.
3. **Top-Right (Speedometer & Minimap):** Digital speed readout (`KM/H`) + vertical mountain elevation radar showing nearby rival icons (red pulse if Nemesis).
4. **Bottom-Center (Boost Gauge & Active Trick Feed):**
   * Curved arc Boost Meter that shifts from Cyan ($0\text{–}99\%$) $\rightarrow$ Blazing Gold ($100\%$ Uber Ready) $\rightarrow$ Plasma White-Blue (IGNITE Mode).
   * Floating trick ticker directly above the Boost Meter showing trick names, freshness badges (`FRESH!`, `STALE`), and live multiplier (`x7`).
5. **Dynamic Audio Ducking (FMOD / Unity AudioMixer):** Launching more than $6\text{ meters}$ above the terrain smoothly applies a low-pass filter to the backing breakbeat/electronic music track, isolating wind rush and board grab foley until the beat drops back in at $100\%$ volume on landing.