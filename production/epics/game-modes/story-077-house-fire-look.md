# Story 077: House fire look

> **Epic**: game-modes
> **Status**: Ready
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-23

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

- [ ] AC-1 A house struck by any unit type shows flames at Chip and larger flames at Crack, on all three house styles.
- [ ] AC-2 Flames sit on the house's faces (story 050's face finder), not inside it.
- [ ] AC-3 They clear when the house is repaired or the castle is reset, and match a full redraw after load and undo.
- [ ] AC-4 Readable in Test lighting and in Lose; colour-blind check of art bible §4 against the house colours.
- [ ] AC-5 Performance: twenty burning houses during a wave grow the worst frame by no more than 1.25 times.
- [ ] AC-6 Feel: owner sign-off.

## Dependencies

- Depends on: castle-architect story 050 (closed and committed: same `HealthDamageView.cs`). Run after 049, which also edits it.
- Unlocks: the "lose no house" challenge reads clearly (085).

## Files

- Assets/Scripts/Siege/HealthDamageView.cs, SiegeLookSettings.cs, Assets/Data/Siege/SiegeLookData.json and SiegeLookData.md

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Visual/Feel
**Required evidence**: screenshots at Chip, Crack and broken on the three styles, in Test and Lose, and performance figures, in
`production/qa/evidence/story-077-house-fire-look/`; owner sign-off

**Status**: [ ] Not yet created
