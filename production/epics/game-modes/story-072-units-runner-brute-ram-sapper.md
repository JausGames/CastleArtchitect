# Story 072: Units I: runner, brute, ram, sapper

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Core
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-24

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

- [x] AC-1 Each type alone on a staged castle shows its behaviour: the runner reaches the keep first, the brute survives several times the
  walker's shots, the ram ignores houses and towers and hits the gate, the sapper destroys one block and disappears.
- [x] AC-2 A ram with no gate on any route strikes the nearest wall; it never strikes a house, tower or the keep.
- [x] AC-3 A sapper's blast counts as a breach in the Review report.
- [x] AC-4 Walkers behave exactly as before (regression replay of story 071).
- [x] AC-5 Placeholder looks tell the four types apart from the default camera in a grey screenshot.

## Dependencies

- Depends on: 071. Unlocks: 073 (same files, run after), 074, 083 (piercing reward).

## Files

- `Assets/Scripts/Pathfinding/EnemyPathfinder.cs` — modified (route with a break rule; `IsGateOrWall`)
- `Assets/Scripts/Pathfinding/EnemyPathTracker.cs` — modified (`GatesAndWalls`, the ram's route)
- `Assets/Scripts/Siege/WaveSet.cs` — modified (`gate_multiplier`, `blast_keep_damage`, `idle_give_up_seconds`; `CanStrike`, `StrikeDamageAt`, `GivesUpAfter`, `Blasts`)
- `Assets/Scripts/Siege/Walker.cs` — modified (strike rules, ram gate damage, sapper blast, idle give-up, `HitsTaken`)
- `Assets/Scripts/Siege/WaveSpawner.cs` — modified (route per strike rule, per-type look and tinted material)
- `Assets/Scripts/Siege/SiegeDirector.cs` — modified (`PathFor`, re-routes per type, `StartWaveForDemo`, `Waves`, unit stage hook)
- `Assets/Scripts/Siege/SiegeLookSettings.cs` — modified (`unit_looks`, `body_length_ratio`, `WalkerLookOf`, `TryGetTint`)
- `Assets/Scripts/Siege/WalkerVisual.cs` — modified (body length, no helmet at spike 0)
- `Assets/Scripts/Siege/WaveReplayStage.cs` — modified (`StageCastle` shared, castle unchanged)
- `Assets/Scripts/Siege/UnitDemoStage.cs` — created (`--unit-demo lineup|lineup-near|mixed`, `--unit-check <log>`)
- `Assets/Scripts/DualGrid/Editor/WallSeamValidation.DamageEvents.cs` — modified (new spawner signature)
- `Assets/Data/Waves/WaveData.json`, `Assets/Data/Waves/WaveData.md` — modified (ram and sapper keys)
- `Assets/Data/Siege/SiegeLookData.json`, `Assets/Data/Siege/SiegeLookData.md` — modified (`unit_looks`, `body_length_ratio`)
- `Assets/Tests/EditMode/Siege/Editor/UnitBehaviourTests.cs` — created (17 tests)
- `Assets/Tests/EditMode/Siege/Editor/UnitRosterTests.cs` — modified (fixtures carry the new keys; spawner signature)

## Test Evidence

**Story Type**: Integration
**Required evidence**: screenshots of each type on a staged castle and in a mixed wave, in
`production/qa/evidence/story-072-units-runner-brute-ram-sapper/`; regression replay log

**Status**: [x] Created: screenshots, unit-check log, regression replay log, EditMode results and stamp are in `production/qa/evidence/story-072-units-runner-brute-ram-sapper/`

## Completion Notes
**Completed**: 2026-12-24
**Criteria**: 5/5 passing (none deferred)
**Deviations**: AC-5 asks for the default camera; the line-up and mixed-wave shots use a staged camera (6 units, pitch 38 and 50 degrees). Passed by the owner on those images.
**Test Evidence**: `production/qa/evidence/story-072-units-runner-brute-ram-sapper/` (screenshots, `unit-check.log`, `replay-after-072.log` identical to story 071's, `editmode.xml` 154/154, `stamp.txt`)
**Reviewed by**: self, no independent review

## Calls beyond the design
- The ram idles in front of what it may not strike and gives up after 15 s (`units.ram.idle_give_up_seconds`, `WaveData.json`); a sapper with no block on its route blasts the keep for 40 (`units.sapper.blast_keep_damage`) · kept 2026-12-24
- Placeholder looks: runner `#5266D9` narrow with lean 22, brute `#1B2260` wide, ram `#4A4E7C` 2.6 times as long as wide, sapper `#6A3FA0` with no spike (`unit_looks` in `SiegeLookData.json`) · kept 2026-12-24
- Waves started by `--unit-demo` and `--unit-check` move neither the wave number nor the win (`SiegeDirector.StartWaveForDemo`) · kept 2026-12-24
- The line-up leaves out climber and archer until story 073 (`UnitDemoStage.cs`) · kept 2026-12-24
