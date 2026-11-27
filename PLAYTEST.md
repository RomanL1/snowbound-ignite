# Playtest checklist

> **Note:** This is the general list of things to try in a windowed playtest. Anything can go here, not just phase
> work. If an item comes from a roadmap phase, tag it with that phase (for example *(Phase 5)*). When a playtest settles
> an item, record the outcome in `DECISIONS.md` (as "Playtest, YYYY-MM-DD") and delete the item here.

Agents run headless only (see `AGENTS.md`), so feel, look, sound and gamepad handling can only be checked here.
Wherever you can, note numbers such as scores, finish times and speeds, because they make retuning easier.

## Riding and feel

- *(Phase 1)* Carving, charging, jumping and landing feel consistent on all four surfaces (packed, powder, ice, rail).
- *(Phase 1)* The ice approach into `Kicker_L` is a real bail risk at speed. Is that fair, or just annoying?
- *(Phase 2)* After a landing, speed spikes to about 195 km/h and falls back within about 1 s. Can you notice it?
- *(Phase 2)* Score inflation: one 20 s combo at ×5 banked about 235k. Does the scoring still feel earned?

## Rivals and IGNITE

- *(Phase 3)* The IGNITE aura (4 m, glowing hands, callout and flash) knocks rivals aside visibly. The harness bot
  rarely gets near a rival during IGNITE, so only a playtest can check this.
- *(Phase 3)* AI aggression after D3.15: Neutral riders only retaliate. Is the race too passive now?

## Modes and courses

- *(Phase 4)* Ring heights and placement: only a good jump should reach a ring.
- *(Phase 4)* Gate offsets sit sensibly against the racing line.
- *(Phase 4)* Showoff medal thresholds (Bronze, Silver, Gold).
- *(Phase 4)* Gamepad layout: grab + Square in Uber State always tries the uber once you are 2 m up. Is that what you
  want?

## Progression and roster

- *(Phase 5)* Stats at ±10%: can you feel a fast rider (Kaito, Blaze) against a tough one (Rook, Onyx)? If not, raise
  `StatStep` in RiderTuning (currently 0.02).
- *(Phase 5)* High Trick spins faster and gives a shorter uber. Does it feel overpowered?
- *(Phase 5)* High Toughness gives shorter wipeouts and less shove push. The Tank board should feel sluggish but
  sturdy.
- *(Phase 5)* Each rider shows their own uber names.
- *(Phase 5)* Ridge Run: the gate after Rail_A can be reached coming off the rail. Gate 7 sits far left (Sora missed it
  once). Is that fair?
- *(Phase 5)* Big Air Park Showoff: the bot scored 434k, and Gold is 400k, so Gold is probably too easy. Note your real
  score.
- *(Phase 5)* On a fresh save (your old v1 save is dropped), check that:
  - Bronze unlocks the next track.
  - Bronze on all three tracks opens Tier 2.
  - Gold on all three tracks unlocks the Ice Blade board and the Blaze challenger.
  - Blaze races in Tier 2, and finishing ahead of Blaze makes them playable.
- *(Phase 5)* After you quit and relaunch, medals, grudges and the rider and board you picked are all kept.
- *(Phase 5)* The AI field is five opponents with the right names and colours, never your own rider. Their personalities
  differ.

## Front end and menus

- *(Phase 5)* The game opens on the FrontEnd scene.
- *(Phase 5)* Esc on the main menu opens settings. Esc anywhere else goes back one screen.
- *(Phase 5)* Gamepad navigation: the stick and d-pad move through the menus without skipping or sticking. A confirms
  and B backs out.
- *(Phase 5)* Rider select: up and down pick the rider, left and right cycle the board, and the stat bars update.
- *(Phase 5)* Pause → MAIN MENU works from every mode, LAN included. LAN must shut down cleanly.
- *(Phase 5)* After a World Circuit event, Enter returns to the tier map with the next track focused, and any unlock
  notices show first.

## Presentation and audio

- *(Phase 6)* Air ducking: more than 6 m up, the music gets muffled and the wind gets louder. On landing, the sound
  snaps back.
  - Big Air Park is the best place to hear it. Small Summit Run hops should never trigger it.
  - The music is cut to 650 Hz in the air. Is that too muffled, or not enough? Note what you'd want.
  - The muffling fades in over 0.35 s and comes back in 0.12 s. Does the beat "drop back in" on landing, or does it
    click or feel abrupt?
  - The music stays muffled for the whole jump once it starts, even below 6 m. Does that feel right, or should it lift
    as you come down?
  - Grinding a rail straight off a jump brings the music back too. Check that it's not jarring.
- *(Phase 6)* Volumes after the mixer change: on the AUDIO page, MASTER, MUSIC on/off and MUSIC VOLUME still work, and
  0% is truly silent. YOUR RIDER and OPPONENTS still balance as before.
- *(Phase 6)* Menu music still crossfades into race music, and pausing still silences everything.
- *(Phase 6, D6.10–D6.11)* At the finish line the race music stops, the finish cue plays and the crowd cheers in 2D
  (both ears, no position). On Retry, the music starts again from the top of the current track.
- *(Phase 6, D6.11)* Boost now has a turbine whine and jet hiss over the wind plus an engage whoosh. Can you tell it
  apart from wind/carve at speed? Pressing boost with an empty meter, or running dry while holding it, should give a
  short dry click/puff (player only).
- *(Phase 7, D7.19)* Crowd stands: four per track, alternating sides, sitting on snow shelves cut into the banks.
  Check they read as stands from the racing line, don't float or clip into the bank, and aren't so close that the 2D
  fans look flat. Do the orange rails/flags make them visible early enough?
- *(Phase 6)* Surface sounds: powder hush, ice scrape, rail clatter and grab rustle. Landing bursts and grind sparks.
  - On Summit Run, powder runs from 450 to 600 m and ice from 690 to 768 m. Each should sound clearly different from
    packed snow, and the switch shouldn't pop.
  - Landings: powder adds a deep whump and ice a sharp crack. Big landings throw bigger bursts, and powder bursts are
    double size.
  - The rail clatter loops every 1 s. Can you hear it repeat?
  - The grab rustle plays once per grab. Is it audible under the wind?
  - Rivals make the same surface sounds in 3D. Check they don't drown out your own.
- *(Phase 6)* The HUD reads well at 1080p and on a 14" MacBook Pro. Check the boost arc colours, the FRESH!/STALE
  badges, the position and time gaps, the radar and the Nemesis skull.
  - *(Phase 7)* The custom `Snowbound Display` font: are the I-G-N-I-T-E letters, speed digits, ticker and menu text
    legible at 1080p and on the 14" screen? Lowercase renders as capitals; does any label look cramped or misaligned?
  - Boost arc colours: cyan, then gold with a flickering amber-white border when SUPERCHARGED, then plasma white-blue
    in IGNITE. Can you tell the three states apart at speed?
  - The arc fills from the left, over the top, to the right.
  - The ticker shows at most two trick names (the live trick plus the previous landed trick, or the last two landed
    tricks between tricks), then score and ×multiplier. Check it doesn't run into the centre callouts during a long
    combo, and that it clears when the combo banks or is lost.
  - Badges: FRESH! on a trick's first use, nothing on the second (60%), STALE from the third (30%) on. Is a STALE
    warning on the third use too early?
  - Race panel: `1ST / 6` plus ahead and behind gaps in seconds (`--` when nobody is there). Compare the gaps with how
    far rivals look. They're estimated from your current speed, so they jump while you brake or stop.
  - Radar strip on the right edge: start at the top, finish at the bottom, white dot for you and coloured dots for the
    rivals. Is it readable at a glance? Does it work in Showoff and Freeride, where you ride alone?
  - Nemesis skull: it pulses red over the rider and shrinks with distance. The name shows within 40 m. It also replaces
    the rider's dot on the radar.
  - The ESC hint moved to top-centre. Check it doesn't clash with anything.
  - Layout at other window sizes and aspect ratios: the arc, the letter arc and the radar overlap nothing.

## Shortcuts

- *(Phase 7, D7.5)* **Berm Cut** (Summit Run, 905–960 m, inside of the left berm) and **Tree Line** (Ridge Run,
  220–300 m, inside of the left sweep). The glowing rock arch and blue ice lane should read as an optional line in
  time to set up for it at speed.
- *(Phase 7, D7.5)* The ice is faster but low-grip; the rock walls and narrow entrance are the risk. Does the reward
  feel worth it, or is the tunnel too punishing/easy?
- *(Phase 7, D7.5)* High-skill AI (Mira, Blaze, Frost, Onyx, Sora on Summit; Nova and up on Ridge) should take the
  tunnel; low-skill AI should stay on the main line. Watch for AI clipping the entrance wall or getting stuck.
- *(Phase 7, D7.5)* Camera inside the tunnel: does the rock shell clip the camera, and can you see the exit? Is the
  lane wide enough to line up a landing/next trick?
- *(Phase 7, D7.5)* Race gates still pass on both lines and the merge is smooth — no missed-checkpoint reset, no ice
  lip or wall at the merge.

## Glacier Cavern (Phase 7, D7.18)

- *(Phase 7)* The three Glacier tracks are in the builder. Rebuild the scenes (`Snowbound ▸ Build Greybox Scene`) and
  check that Tier 2 opens from the front end and loads Ice Shelf, not a Summit placeholder.
- *(Phase 7)* Ice Shelf: do the long blue-ice patches feel fast and edgy without being unfair? Can you read the entry
  into the cave at 660 m and the exit at 800 m at speed, and does the camera stay inside the cave?
- *(Phase 7)* Crevasse Dash: the cave at 990–1070 m sits on the 24° headwall. Is the transition from the narrow chute
  into the dark cave readable? The Narrows (600–660 m) should be the committed line; is it worth it?
- *(Phase 7)* Frozen Falls Park: is the cave at 670–750 m a good showoff feature, and are the rings clear of the roof
  and icicles? The wide park should read as an amphitheatre, not an empty field.
- *(Phase 7)* Seracs: do the ice shards on the banks read as glacier, and do any clip the racing line or the camera?
- *(Phase 7)* Ice at 45%: the handling target is the ice mountain. If it is too punishing, reduce the ice patches
  before changing the global `SurfaceProfile`. If it is not distinct enough, add more ice on the straights, not on
  the berms.
- *(Phase 7)* Meltwater Line and The Narrows: check the AI skill gate (Frost and the higher-skill riders should take
  them), the merge, and the gate resets on both lines.
