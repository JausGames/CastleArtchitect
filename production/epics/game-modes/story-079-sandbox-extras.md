# Story 079: Sandbox extras: rewards and scenarios

> **Epic**: game-modes
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-23

## Context

**Brief**: `design/game-brief.md` item 31; decisions log in `EPIC.md` ("Sandbox")
**Builds on**: story 078 (Sandbox attack), 083 (rewards), 035 (save format)
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW

**Goal:** Sandbox is a workshop for Siege: the player can switch any reward on to test it, and save a castle with its attack to replay.

## Scope

- **In:**
  - A list of every Siege reward, each switchable on or off for the next attack.
  - **Scenario files:** castle, attack setup (counts and sides), rewards switched on, and the board seed. Saved and loaded from the save
    panel (story 035), as a new minor version of the castle file or a new file kind beside it.
- **Out:** sharing online; Siege runs (086).

## Acceptance Criteria

- [ ] AC-1 Each reward switched on changes the next attack as it does in Siege (checked for one reward per category).
- [ ] AC-2 A saved scenario reloads to the same castle, setup and rewards, and the same seed replays the same attack (story 074 AC-2).
- [ ] AC-3 A plain castle file still loads in Sandbox and Siege; a scenario loaded in Siege keeps only the castle, with a note.
- [ ] AC-4 Old castle files load as before (regression of story 035).

## Dependencies

- Depends on: 078, 083. Unlocks: nothing.

## Files

- Assets/Scripts/Building/CastleSaveFile.cs, Assets/Scripts/UI/SaveLoadPanel.cs
- Assets/Scripts/Siege/ (reward switches read by the reward system of 083)

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: EditMode tests for the scenario file; screenshots of the reward list and a reloaded scenario, in
`production/qa/evidence/story-079-sandbox-extras/`

**Status**: [ ] Not yet created
