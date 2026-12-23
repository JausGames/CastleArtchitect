# Story 085: Challenges every 5 waves

> **Epic**: game-modes
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-23

## Context

**Brief**: `design/game-brief.md` item 41; decisions log in `EPIC.md` ("Siege")
**Builds on**: story 082 (income), 084 (boss waves), 077 (burning houses read clearly)
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW

**Goal:** every boss wave carries an optional challenge that pays bonus credits.

## The rule

- On each boss wave (every 5 waves) one challenge is drawn, seeded per run, and shown with the next-wave preview.
- Starting list: kill every enemy within N seconds; lose no tower; lose no house. Values are settings.
- Met: `challenge_bonus` credits paid with the wave's income, and the Review report says so. Missed: nothing lost.

## Acceptance Criteria

- [ ] AC-1 Each challenge is unit-tested for met and missed on staged waves.
- [ ] AC-2 The challenge shows during the Build before the boss wave and in the Review after it.
- [ ] AC-3 Bonus credits are paid exactly once.
- [ ] AC-4 Deterministic for a run seed.

## Dependencies

- Depends on: 082, 084, UX story 065 (HUD split). Unlocks: 087.

## Files

- Assets/Scripts/Siege/ (new challenge model), SiegeDirector.cs, Assets/Scripts/UI/: its section of the HUD from UX story 065 (which splits `PhaseHud.cs` per screen)
- Assets/Data/ (challenge settings in the economy data file), Assets/Tests/EditMode/Siege/Editor/

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: EditMode tests; screenshots of a challenge in the preview and in Review, in
`production/qa/evidence/story-085-challenges/`

**Status**: [ ] Not yet created
