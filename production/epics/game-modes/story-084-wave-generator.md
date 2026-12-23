# Story 084: Wave generator, bosses and next-wave preview

> **Epic**: game-modes
> **Status**: Ready
> **Layer**: Feature
> **Type**: Logic
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-23

## Context

**Brief**: `design/game-brief.md` item 40; decisions log in `EPIC.md` ("Siege")
**Balance**: the endless formula, unit introduction waves and boss mix in `production/qa/balance-2026-12-23.md` (the balance review, written once the owner approves it)
**Builds on**: story 071 (unit mixes), 075 (formations)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** Siege waves never run out, grow steadily, bring in new unit types one at a time, end every fifth wave with a boss, and the
player sees what is coming.

## Formulas (starting point from the balance review; tuned in 087)

For wave `N` and `k = N - preset_waves` when `N` is past the preset:
- `unit_count = round(last_preset_count × count_growth^k)`
- `spawn_rate = min(last_preset_rate + rate_step × k, rate_cap)`
- `unit_health = base_health × (1 + health_step × k)`
- `unit_damage = base_damage × (1 + damage_step × k)`

## The rule

- **Introduction:** each type has a first wave (setting); from then on it takes a share of the mix that grows to a cap.
- **Boss wave every 5 waves:** a larger, heavier mix (brutes and rams), in several groups (075).
- **Preview:** during Build the HUD shows the next wave's types and counts.
- The preset waves can stay as the opening; the generator takes over after them.
- Deterministic for a run seed.

## Acceptance Criteria

- [ ] AC-1 Formulas frozen in doc comments and unit-tested; waves 1–30 for a fixed seed are logged and identical on two runs.
- [ ] AC-2 Each type first appears on its first wave and never before.
- [ ] AC-3 Waves 5, 10, 15... are boss waves; the preview marks them.
- [ ] AC-4 The preview equals the wave that then spawns.
- [ ] AC-5 All values are settings in `WaveData.json` (new `endless` object); without it, the preset repeats as in 082.

## Dependencies

- Depends on: 071, 075, UX story 065 (HUD split). Unlocks: 085, 087.

## Files

- Assets/Scripts/Siege/WaveSet.cs (or a new generator beside it), WaveSpawner.cs, SiegeDirector.cs
- Assets/Data/Waves/WaveData.json, WaveData.md
- Assets/Scripts/UI/: the next-wave preview, its section of the HUD from UX story 065 (which splits `PhaseHud.cs` per screen), Assets/Tests/EditMode/Siege/Editor/

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Logic
**Required evidence**: EditMode tests and the logged waves 1–30; screenshots of the preview and a boss wave, in
`production/qa/evidence/story-084-wave-generator/`

**Status**: [ ] Not yet created
