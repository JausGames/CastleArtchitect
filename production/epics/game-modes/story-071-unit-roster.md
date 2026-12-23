# Story 071: Unit roster as data

> **Epic**: game-modes
> **Status**: In Progress
> **Layer**: Core
> **Type**: Logic
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-24

## Context

**Brief**: `design/game-brief.md` item 32; decisions log in `EPIC.md` ("Units")
**Builds on**: story 005 (waves), 007 (walker health), 010 (walker look)
**Balance**: starting values in `production/qa/balance-2026-12-23.md` (the balance review, written once the owner approves it)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM (touches every wave)

**Goal:** every enemy is one of seven named types read from data, and a wave is a mix of types, without changing how the game plays.

Today `WaveData.json` holds one `walker` block and `waves[]` of `enemy_count` and `spawn_rate`. `WaveSet`, `WaveSpawner` and `Walker`
assume a single type.

## Scope

- **In:**
  - A `units` table in `WaveData.json`, one entry per type: walker, runner, brute, ram, climber, sapper, archer. Per type: speed, body
    scale, health, armour (flat reduction per hit), damage, attack interval, attack range, what it may strike (any block, or gates and
    walls only), distraction threshold and its per-unit variation. Values for the six new types are first guesses for 072–074 to tune.
  - A wave is a list of (type, count) plus a spawn rate. The old `enemy_count` form still loads, as walkers.
  - `WaveSet`, `WaveSpawner` and `Walker` carry the type; each unit reads its stats from its type.
  - `WaveData.md` documents every key, as today.
- **Out:** any new behaviour (072–074), formations (075), models (076). New types may spawn, but behave as walkers with their own numbers.

## Acceptance Criteria

- [ ] AC-1 The five preset waves load from the new format and play identically: same counts, timings and walker stats (a replay of a
  fixed castle gives the same blocks lost and kills as before).
- [ ] AC-2 An old-format file still loads, as walkers, with a log line.
- [ ] AC-3 A wave of mixed types spawns each type with its own speed, health and scale; armour reduces each hit by its value, never below
  a minimum damage of 1.
- [ ] AC-4 Parsing is unit-tested: every key, missing keys, an unknown type name (refused with a reason).
- [ ] AC-5 No gameplay number is hard-coded in C#; all come from `WaveData.json`.

## Dependencies

- Depends on: nothing. Unlocks: 072, 073, 074, 075, 076 (type names), 078, 084.

## Files

- Assets/Data/Waves/WaveData.json, WaveData.md — units table, armour_min_damage, wave mixes
- Assets/Scripts/Siege/WaveSet.cs — UnitStats, UnitRoster, WaveGroup, mix parsing, refusals, old format
- Assets/Scripts/Siege/WaveSpawner.cs, Walker.cs — per-type stats, armour in TakeDamage
- Assets/Scripts/Siege/SiegeDirector.cs — roster to the spawner; --wave-replay hook
- Assets/Scripts/Siege/WaveReplayStage.cs — new, AC-1 replay harness (--wave-replay <log>)
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.DamageEvents.cs — spawner constructor
- Assets/Tests/EditMode/Siege/Editor/UnitRosterTests.cs — new, 19 tests
- production/qa/evidence/story-071-unit-roster/ — replay-before.log, replay-before-2.log, replay-after.log (identical), editmode.xml (138/138), stamp.txt

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Logic
**Required evidence**: EditMode tests; a replay log showing the five preset waves unchanged

**Status**: [x] Created — UnitRosterTests (19), replay logs in production/qa/evidence/story-071-unit-roster/
