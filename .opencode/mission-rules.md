# Mission rules: Phase 9 (arcade feel)

`AGENTS.md` applies in full: headless testing, `scripts/platform.sh`, absolute `-logFile`, RiderTuning, Conventional
Commits, and one player at a time for perf. These rules add to it for this mission.

## Before the first edit

- Read `AGENTS.md`, `DECISIONS.md` (it overrides the GDD and `ROADMAP.md`), `ARCHITECTURE.md` and `PLAYTEST.md`.

## Originality

- Every name, rider, track, trick, art asset, music track and announcer line is original.
- Do not reference, recreate or imitate any existing game's characters, courses, music, announcer lines, UI or
  branding. Aim for the genre's feel, never a specific game's content.

## Work order

- Work through `.opencode/todo.md` top to bottom. Keep that list: tick items off, add sub-items if needed, but don't
  replace or reorder it.
- One Conventional Commit per TODO item, with scopes from `AGENTS.md`. Stay on the current branch. Don't push.

## Decisions

- Record each design call as a new dated "Phase 9" decision (`D9.1`, `D9.2`, ...) in `DECISIONS.md`, including any
  interpretation you had to make.
- New gameplay numbers go in `RiderTuning`, and also update `Assets/Settings/RiderTuning.asset` and
  `Assets/Prefabs/Rider.prefab`.

## Definition of done (every item)

An item is ticked only when all of these hold:

1. The compile check shows no `error CS` in the log.
2. The player build ends with `Build Finished, Result: Success.`
3. `-checks all` prints `RESULT PASS` (exit code 0).
4. The item's new or extended CHECK passes.
5. Per-track and mode checks still pass for whatever the item touched.

Visual items (poses, set pieces) also need a RiderPreview or TrackPreview render that shows the change.

## Human-only checks

- Feel, audio and windowed visuals can't be verified headless. Write them into `PLAYTEST.md` (what to feel-test)
  and `HUMAN_TODO.md` (what to listen to or look at). Don't mark them as verified.

## Saves

- If save data changes, bump the save version, add a migration, and add a fixture to the `migration` check.

## If blocked

- If Unity says the project is open in the Editor, stop and record it in `HUMAN_TODO.md`; don't work around it.
- If an item can't be finished headless, do the part that can be, record the remainder in `HUMAN_TODO.md`, and
  note it on the TODO item.
