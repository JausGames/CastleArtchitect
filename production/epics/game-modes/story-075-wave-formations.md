# Story 075: Wave formations and attack sides

> **Epic**: game-modes
> **Status**: Ready
> **Layer**: Core
> **Type**: Integration
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-23

## Context

**Brief**: `design/game-brief.md` item 34; decisions log in `EPIC.md` ("Units", waves)
**Builds on**: story 071 (waves as unit mixes), 005 (wave spawner)
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW

**Goal:** a wave arrives as one big column or as several groups at once, from chosen sides, never as groups one after another.

## Scope

- **In:** a wave's formation in data: one column, or N groups; each group's side of the board (or "any"); all groups start within a short
  window of each other; the spawn points on a side come from the board edge; an API to set the sides from outside (Sandbox, story 078).
- **Out:** which units each group holds beyond the wave's mix (split evenly by type unless the data says otherwise); the wave generator
  (084).

## Acceptance Criteria

- [ ] AC-1 A one-column wave spawns from one side as today.
- [ ] AC-2 A three-group wave spawns its groups from three sides within the start window; no group waits for another to finish.
- [ ] AC-3 Sides set from outside override the data; a side with no reachable spawn point is refused with a reason.
- [ ] AC-4 The path preview (story 014) shows one route per group.
- [ ] AC-5 The five preset waves play as before when their data says one column (regression replay).

## Dependencies

- Depends on: 071. Unlocks: 078, 084.

## Files

- Assets/Scripts/Siege/WaveSpawner.cs, WaveSet.cs
- Assets/Scripts/Pathfinding/PathPreviewView.cs
- Assets/Data/Waves/WaveData.json, WaveData.md

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: screenshots of a one-column and a three-group wave with their path previews, in
`production/qa/evidence/story-075-wave-formations/`

**Status**: [ ] Not yet created
