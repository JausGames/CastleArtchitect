# Story 084: Wave generator, bosses and next-wave preview

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Feature
> **Type**: Logic
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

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

- Assets/Scripts/Siege/WaveGenerator.cs (new: EndlessSettings, GeneratedWave, WaveGenerator)
- Assets/Scripts/Siege/WaveGeneratorDemoStage.cs (new: --wave-generator-demo evidence stage)
- Assets/Scripts/Siege/SiegeDirector.cs
- Assets/Scripts/Siege/WaveSet.cs
- Assets/Scripts/Siege/WaveSpawner.cs
- Assets/Scripts/Siege/WaveReplayStage.cs (doc comment; main's replay-castle gate fix 342fba9 applied uncommitted)
- Assets/Scripts/UI/Hud/NextWaveSlot.cs
- Assets/Scripts/UI/Hud/HudDemoStage.cs
- Assets/Scripts/UI/FrontEnd/UnitLegend.cs (TryGetGlyph)
- Assets/Data/Waves/WaveData.json (endless block)
- Assets/Data/Waves/WaveData.md
- Assets/Tests/EditMode/Siege/Editor/WaveGeneratorTests.cs (28 tests)

## Test Evidence

**Story Type**: Logic
**Required evidence**: EditMode tests and the logged waves 1–30; screenshots of the preview and a boss wave, in
`production/qa/evidence/story-084-wave-generator/`

**Status**: [x] Created (EditMode 861/861 in `editmode.xml`; `waves.txt`; three screenshots)

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 5/5 passing (AC-2 as the owner accepted it: brutes are introduced at wave 4 but round to 0 there, so the first brute comes at wave 5; no type ever comes before its first wave)
**Deviations**: ADVISORY: dependency story 065 was still In Progress (owner chose to proceed). ADVISORY: AC-2 brutes as above. ADVISORY: the panel's "NEXT WAVE" and "BOSS" are fixed English in `NextWaveSlot.cs` (no localization yet). The branch carries main's replay-castle gate fix 342fba9 as an uncommitted copy in `WaveReplayStage.cs`; it was cut before stories 064, 078, 083 and 086 reached main
**Test Evidence**: `production/qa/evidence/story-084-wave-generator/` (test evidence waived at qa.level minimal; 28 tests written anyway in `Assets/Tests/EditMode/Siege/Editor/WaveGeneratorTests.cs`). `WaveGenerator.cs` changed after capture by a comment only
**Reviewed by**: self, no independent review

## Calls beyond the design
- Brutes keep the balance table: introduced at wave 4, first unit at wave 5 (`WaveGenerator.Generate`) · kept 2026-12-27
- Rounding: a wave may go half a walker over budget, the largest remainders take the spare units, equal remainders by first wave with walkers last; a code constant, not data (`WaveGenerator.cs`, `Overshoot`) · kept 2026-12-27
- Data shape: threat, first wave and share cap per type live in `endless.units`; walker is the filler (`WaveData.json`, `WaveData.md`) · kept 2026-12-27
- Spawn order walker, runner, brute, ram, archer, climber, sapper (`WaveGenerator.Generate`) · kept 2026-12-27
- Sides: order shuffled from the run seed and wave number; unreachable sides skipped, so fewer groups; recomputed on any castle change (`GeneratedWave.Arriving`, `SiegeDirector.UpcomingWave`) · kept 2026-12-27
- Over `max_units` (120) each count shrinks in proportion by largest remainder and health takes the excess (`WaveGenerator.Generate`) · kept 2026-12-27
- Damage growth also scales the sapper's blast; armour never scales (`UnitStats.WithFactors`) · kept 2026-12-27
- Distraction seed for generated waves is `StreamSeed(run seed, wave)`, so `--wave-replay` logs differ from older ones (`SiegeDirector.cs`) · kept 2026-12-27
- Next-wave panel: "NEXT WAVE", wedge plus "BOSS" on boss waves, letter icons with bare counts (28 px icons, 60 px entries, 5 per row), icon click opens the unit legend, no collapse, the preset mix shows without an `endless` block (`NextWaveSlot.cs`) · kept 2026-12-27
- Evidence demo previews waves 7 and 10 and shoots the boss wave 6 game seconds in (`WaveGeneratorDemoStage.cs`) · kept 2026-12-27
