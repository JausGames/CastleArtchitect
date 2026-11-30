# Story 007: Auto-firing towers

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Feature
> **Type**: Visual/Feel
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-11-30

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 7

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] Tower blocks fire automatically at the nearest enemy in range during the Test phase
- [ ] A tower's range grows with its height; range, rate and damage come from data
- [ ] A shot is visible (projectile or line) and damages the enemy it hits
- [ ] Towers do nothing outside the Test phase
- [ ] A destroyed tower stops firing
- [ ] A retained screenshot shows a tower firing, with sign-off in `production/qa/evidence/`

---

## Implementation Notes

- Targeting uses distance on the grid or world positions; no player control (watch only)
- Enemy health and death come from the enemy defined in Story 005

---

## Out of Scope

- Repairs, upgrades, resources
- Player-controlled archers; ranged enemy types

---

## Files

- Assets/Scripts/Siege/TowerFireController.cs
- Assets/Scripts/Siege/TowerFireSettings.cs
- Assets/Scripts/Siege/Walker.cs
- Assets/Scripts/Siege/WaveSet.cs
- Assets/Scripts/Siege/SiegeDirector.cs
- Assets/Scripts/Siege/Editor/SiegePreviewBuild.cs
- Assets/Scripts/Siege/TowerShotPreview.mat
- Assets/Scripts/Siege/SiegePreview.unity
- Assets/Data/Towers/TowerData.json
- Assets/Data/Towers/TowerData.md
- Assets/Data/Waves/WaveData.json
- Assets/Data/Waves/WaveData.md

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the retained screenshot is not.*

**Story Type**: Visual/Feel
**Required evidence**: retained screenshot in `production/qa/evidence/` + sign-off in `production/qa/evidence/auto-firing-towers-evidence.md`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-003-tile-solver.md`, `production/epics/castle-architect/story-005-phases-wave-spawner.md`
- Unlocks: None

## Completion Notes
**Completed**: 2026-11-30
**Criteria**: 6/6 passing (feel of shot size and fire rate deferred to a playtest)
**Deviations**: None. Advisory from the engine check, not fixed: no shot pooling, no data-file validation, a second shot can be spent on a walker already killed that frame.
**Test Evidence**: waived at qa.level minimal; screenshots in `production/qa/evidence/story-007-auto-firing-towers/`, sign-off in `production/qa/evidence/story-007-auto-firing-towers-evidence.md`
**Reviewed by**: self, no independent review

## Calls beyond the design
- Tower range 1.5 plus 0.5 per height step, 2 shots/s, damage 8, shot speed 6, shot size 0.09 (`Assets/Data/Towers/TowerData.json`) · kept 2026-11-30
- Walker health 30, so 4 shots per walker (`Assets/Data/Waves/WaveData.json`) · kept 2026-11-30
- Tower height is the top block level + 1; shots leave from the top of the column (`TowerFireController.RefreshTowers`, `MuzzleOf`) · kept 2026-11-30
- Shot colour is orange (1, 0.55, 0.1) with emission x4, hardcoded (`SiegePreviewBuild.EnsureShotMaterial`); no walker hit flash · kept 2026-11-30
- `--siege-demo fire` tower placement and camera framing (`SiegeDirector.StageFiringTower`, `FrameDemoTower`) · kept 2026-11-30
