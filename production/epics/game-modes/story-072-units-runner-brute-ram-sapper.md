# Story 072: Units I: runner, brute, ram, sapper

> **Epic**: game-modes
> **Status**: Ready
> **Layer**: Core
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-23

## Context

**Brief**: `design/game-brief.md` item 32; decisions log in `EPIC.md` ("Units")
**Builds on**: story 071 (types as data), 036 (pathfinding on points), 037 (siege on points)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** four new enemies behave differently enough to ask different things of the castle.

| Type | Behaviour |
|---|---|
| Runner | Much faster and weaker than the walker. Tests coverage and fire rate |
| Brute | Slow, armoured, many hit points. Tests raw damage |
| Ram | Strikes only gates and walls, with heavy damage to gates. Its path treats houses and towers as blocks it cannot break |
| Sapper | Walks to a block on its route, blows it up (destroyed whatever its health) and dies |

## Scope

- **In:** the four behaviours; per-type break rules in the pathfinder (which blocks a type may strike, and at what cost); the sapper's
  target is the first breakable block on its route; their numbers in `WaveData.json`.
- **Out:** climber and archer (073); distraction and raids (074); models (076). Placeholder looks are tinted, rescaled walkers.

## Acceptance Criteria

- [ ] AC-1 Each type alone on a staged castle shows its behaviour: the runner reaches the keep first, the brute survives several times the
  walker's shots, the ram ignores houses and towers and hits the gate, the sapper destroys one block and disappears.
- [ ] AC-2 A ram with no gate on any route strikes the nearest wall; it never strikes a house, tower or the keep.
- [ ] AC-3 A sapper's blast counts as a breach in the Review report.
- [ ] AC-4 Walkers behave exactly as before (regression replay of story 071).
- [ ] AC-5 Placeholder looks tell the four types apart from the default camera in a grey screenshot.

## Dependencies

- Depends on: 071. Unlocks: 073 (same files, run after), 074, 083 (piercing reward).

## Files

- Assets/Scripts/Siege/Walker.cs, WaveSpawner.cs, SiegeDirector.cs (strikes), HealthModel.cs
- Assets/Scripts/Pathfinding/EnemyPathfinder.cs, PathfindingSettings.cs
- Assets/Data/Waves/WaveData.json, WaveData.md
- A demo stage per type for the screenshots, beside the existing `*DemoStage.cs`

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: screenshots of each type on a staged castle and in a mixed wave, in
`production/qa/evidence/story-072-units-runner-brute-ram-sapper/`; regression replay log

**Status**: [ ] Not yet created
