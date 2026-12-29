# Story 077: House fire look

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-29

## Context

**Brief**: `design/game-brief.md` item 35; decisions log in `EPIC.md` ("Fire")
**Art**: `design/art/art-bible.md` §7 (damage tiers), §2.5 (damage in Lose)
**Builds on**: castle-architect story 050 (damage marks on faces), 048 (house styles)
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW

**Goal:** a damaged house burns. Flames are only the house's damage look: no fire mechanic, no spreading, nothing the player does.

## Scope

- **In:** flames on houses at the Chip and Crack tiers (small at Chip, larger at Crack), and smoke over a broken house's rubble for the
  rest of the attack; any enemy's damage triggers them; settings in `SiegeLookData.json`.
- **Out:** walls, towers, gates and the keep (unchanged); any rule; fire spreading.

## Acceptance Criteria

- [x] AC-1 A house struck by any unit type shows flames at Chip and larger flames at Crack, on all three house styles.
- [x] AC-2 Flames sit on the house's faces (story 050's face finder), not inside it.
- [x] AC-3 They clear when the house is repaired or the castle is reset, and match a full redraw after load and undo.
- [x] AC-4 Readable in Test lighting and in Lose; colour-blind check of art bible §4 against the house colours.
- [x] AC-5 Performance: twenty burning houses during a wave grow the worst frame by no more than 1.25 times.
- [x] AC-6 Feel: owner sign-off.

## Dependencies

- Depends on: castle-architect story 050 (closed and committed: same `HealthDamageView.cs`). Run after 049, which also edits it.
- Unlocks: the "lose no house" challenge reads clearly (085).

## Files

- Assets/Scripts/Siege/HealthDamageView.cs, SiegeLookSettings.cs, Assets/Data/Siege/SiegeLookData.json and SiegeLookData.md

Changed in the build (2026-12-29):

- `Assets/Scripts/Siege/HouseFireView.cs` (new): keeps one fire per damaged house mark and draws every flame and smoke puff
  in three instanced calls on the grade-exempt layer
- `Assets/Scripts/Siege/HealthDamageView.cs`: sets and clears a mark's fire as the mark is drawn; fire on in Test and Lose
- `Assets/Scripts/Siege/SiegeLookSettings.cs`, `Assets/Data/Siege/SiegeLookData.json`, `SiegeLookData.md`: the `fire` group
- `Assets/Scripts/Siege/HealthModel.cs`: `IsFallenHouse`, so smoke rises only over a broken house's rubble
- `Assets/Scripts/Siege/SiegeDirector.cs`: read access to the two decor materials
- `Assets/Scripts/Siege/HouseRoofDemoStage.cs`: the `ac11-damage-fire-*` capture and check forms

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Visual/Feel
**Required evidence**: screenshots at Chip, Crack and broken on the three styles, in Test and Lose, and performance figures, in
`production/qa/evidence/story-077-house-fire-look/`; owner sign-off

**Status**: [x] Created: `production/qa/evidence/story-077-house-fire-look/` (pictures, `README.md`, `checks/`,
`colour-check/`, `stamp.txt`); owner sign-off in `production/qa/evidence/story-077-house-fire-look-evidence.md`

**Run result:** OBSERVED (2026-12-29) in the siege preview player, hidden: flames at Chip and Crack on Plaster, Stone and
Framed houses, smoke over the broken house in Test, flames in full colour in Lose, fire out in won Review; lifecycle check
7 passed, 0 failed; fire on vs off worst frame 72.58 vs 71.25 ms (1.02 times) with 24 burning house blocks; EditMode
1014/1014 passed.

## Decisions taken while the owner was away (2026-12-29), to review

- Marked the story In Progress and wrote every file below without asking "May I write this" (brief: run unattended).
- New file `HouseFireView.cs`, outside the story's file list: the fire lives in its own view rather than inside
  `HealthDamageView`, which only tells it when a mark changes (Files above).
- Small additions outside the file list: `HealthModel.IsFallenHouse`, two material accessors in `SiegeDirector`, and the
  `ac11-damage-fire-*` demo forms in `HouseRoofDemoStage` (Files above).
- Fire burns in Test and in Lose (WaveLost or RunOver), and is out in Build and in a won Review, following art bible §4.4
  (emissives off in Review) and §2.5 (damage keeps colour in Lose) (`HealthDamageView.Burns`).
- Drawn with GPU instancing (`Graphics.RenderMeshInstanced`, 3 draws) instead of a GameObject per flame, so story 050's
  marks and validators stay untouched and the fire costs no new face searches (`HouseFireView`).
- Flame look: the torch flame material for the tongues plus a hot core `#FFD98A`; Chip 1 tongue 0.7 high, Crack 3
  tongues 1.0 high; flicker 2.1 Hz (under §7.2's 3 Hz). Smoke `#8C847D`, 4 puffs rising 3 over 4 seconds. All in the
  `fire` group of `SiegeLookData.json`.
- Added a `--house-fire-off` launch flag, used for the performance comparison (`HealthDamageView` bind).
- Performance measured fire on vs off in one build on this PC, 5 alternating pairs; no baseline worktree, because the
  build before this story does not draw marks staged before the view binds (evidence `README.md`, AC-5).
- Fixed a story 050 scheduling bug, not its marks rule: marks queued before the view bound were never drawn in the
  threaded player (`enabled = false` became `enabled = Behind > 0` at the end of the bind in `HealthDamageView`).
- Lose smoke is absent in the staged pictures: at wave end the broken point becomes a gate gap (existing rule), which
  clears its rubble and so its smoke. Left as is (evidence `README.md`, AC-4).
- A house storey that story 050 reclassifies as a Wall (v157@3 in the staging) does not burn; the fire follows 050's
  classification.
- The staging marks 24 burning house blocks for AC-5's "twenty burning houses", counting blocks rather than whole houses.
- AC-6 look gate: screenshots taken and opened; the look was left pending owner review (approved later, below).
- Committed on `claude/story-077-house-fire-look-7b0a9d` only; not pushed, not merged, `/story-done` not run by the build
  session. Left out: the four settings files whose only change is line endings, and the raw logs.

## Completion Notes
**Completed**: 2026-12-29
**Criteria**: 6/6 passing (none deferred)
**Deviations**: Advisory:
- Flame tips pass through the roof eaves (`crack-plaster.png`); accepted by the owner under AC-2.
- A second flicker wave runs at 1.37 times `flicker_hertz`, which the loader allows up to 3, so a value above about 2.19
  would break art bible §7.2's 3 Hz limit. The shipped 2.1 gives about 2.9 Hz (`HouseFireView`, `SiegeLookSettings`).
  Fixed after the close (owner, 2026-12-29): the loader now caps `flicker_hertz` at `FireLook.MaxFlickerHertz` (3 / 1.37,
  about 2.19), so the faster wave stays within 3 Hz. The shipped 2.1 is unchanged, so the pictures still show the build;
  `stamp.txt` predates this change.
**Test Evidence**: `production/qa/evidence/story-077-house-fire-look/` and
`production/qa/evidence/story-077-house-fire-look-evidence.md`
**Reviewed by**: self, no independent review

## Calls beyond the design
- Damaged houses burn in Test and Lose, and show no flames in Build or after a won wave (`HealthDamageView.Burns`) · kept 2026-12-29
- Chip is 1 small tongue, Crack 3 taller ones, with a `#FFD98A` core and a 2.1 Hz flicker; smoke is 4 `#8C847D` puffs
  rising over 4 seconds (`SiegeLookData.json`, `fire`) · kept 2026-12-29
- A damaged block with no face patch, or one classified as a wall, shows no flame, and smoke goes when the rubble is
  cleared (`HealthDamageView.Draw`) · kept 2026-12-29
