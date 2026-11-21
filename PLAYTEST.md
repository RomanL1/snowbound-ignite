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
- *(Phase 6)* Surface sounds: powder hush, ice scrape, rail clatter and grab rustle. Landing bursts and grind sparks.
- *(Phase 6)* The HUD reads well at 1080p and on a 14" MacBook Pro. Check the boost arc colours, the FRESH!/STALE
  badges, the position and time gaps, the radar and the Nemesis skull.
- *(Phase 6)* Ignite visuals: the fire trail and embers, the flames on lit letters and the flame bridge in IGNITE.
