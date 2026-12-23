# Story 074: Distraction score: an organic siege

> **Epic**: game-modes
> **Status**: Ready
> **Layer**: Core
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-23

## Context

**Brief**: `design/game-brief.md` item 33; decisions log in `EPIC.md` ("Units", organic siege)
**Builds on**: stories 072 and 073 (types and what each may strike), 036 (pathfinding)
**Balance**: starting values in `production/qa/balance-2026-12-23.md` (the balance review, written once the owner approves it)
**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH (new AI; must stay readable, fair and deterministic)

**Goal:** the siege looks organic. Units do not march in a line to the keep; they raid buildings along the way, small groups split off,
and they come back to their route.

Today every unit follows the cheapest path to the keep and strikes only what blocks it.

## The rule

- **Score.** Each unit has a distraction score toward each building near it. It grows each second the unit is within a radius of a
  building it may strike, and grows more with every hit a building lands on it (towers, and later archer-like defences). Weights by
  building type are settings.
- **Fade.** Every score fades over time, so a building passed long ago is forgotten.
- **Threshold.** Each type has a threshold in `WaveData.json`; each unit draws a small variation around it from a random stream seeded
  per wave. Runners raid easily, brutes rarely; a ram only counts gates and walls.
- **Divert.** When a score passes the threshold, the unit turns on the building that tipped it.
- **Pull.** Units of a compatible type within a radius whose own score toward that building is above a fraction of their threshold join
  it, up to a group size per type.
- **Return.** When the target breaks, or the unit gives up, its scores reset, a cooldown starts, and it rejoins its route to the keep.
- **Give up.** A unit drops a target it cannot reach within a path cost limit (for example a house deep inside the walls).
- **Cue.** A small mark above the unit shows the moment it changes course.

## Scope

- **In:** the rule above; the pathfinder finds a path to any target block, not only the keep; settings for radius, weights, fade,
  thresholds, pull radius and group size, cooldown and give-up cost; a debug overlay of scores for tuning.
- **Out:** formations (075), balance of the final numbers (087).

## Acceptance Criteria

- [ ] AC-1 Rule frozen: the definitions above are in the code's doc comments.
- [ ] AC-2 Deterministic: the same castle, wave and seed give the same raids, kills and blocks lost on two runs.
- [ ] AC-3 On a staged castle with houses beside the route, some runners raid them and return; brutes mostly stay on course; a tower that
  keeps shooting a group draws an attack on itself.
- [ ] AC-4 No unit bounces between targets: after a raid, it does not divert again during its cooldown.
- [ ] AC-5 No unit freezes on an unreachable target: it gives up and moves on.
- [ ] AC-6 A cluster of lone towers draws attacks onto those towers (logged against the balance review's tower-spam castle).
- [ ] AC-7 Performance: with 60 units on screen the score update costs under a budget set at the start of the story on this machine; the
  worst frame of a wave grows by no more than 1.25 times.
- [ ] AC-8 Feel: the owner judges a wave on a real board as organic and readable.

## Dependencies

- Depends on: 072 (and 073 for climbers and archers). Unlocks: 084, 087.

## Files

- Assets/Scripts/Siege/ (new distraction model, no `MonoBehaviour`, beside `Walker.cs`), Walker.cs, WaveSpawner.cs
- Assets/Scripts/Pathfinding/EnemyPathfinder.cs (path to any target)
- Assets/Data/Waves/WaveData.json, WaveData.md
- Assets/Tests/EditMode/Siege/Editor/ (score, fade, threshold, determinism)

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: EditMode tests for the score rules and determinism; screenshots of raids and the cue, and performance figures, in
`production/qa/evidence/story-074-distraction-score/`; owner sign-off

**Status**: [ ] Not yet created
