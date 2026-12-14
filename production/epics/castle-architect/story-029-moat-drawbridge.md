# Story 029: Moat and drawbridge

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-14

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Re-plan. Re-plan moat and drawbridge for the point model. Rewrite acceptance criteria before building.

**Resolved (2026-12-14)**: acceptance criteria rewritten for the point grid, approved by the owner. The drawbridge is raised during a wave and falls when broken (the earlier "destroyed leaves the water impassable" would let enemies cut off their own way in). A moat that leaves no way in blocks Test. The water is shallower than one level, because the board is thinner than a level (art bible §3.4 amended). A drawbridge spans one point of water.

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 27, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] **AC-1 Digging:** Key `3` selects the Moat tool. Right-click or right-drag digs bare ground points; left-click or left-drag fills them in. Brush, Line, Box and Mirror work. Each stroke is one undo step
- [ ] **AC-2 Where water can go:** A point can be dug only when it has no block or column at any level; is not rock, the keep or on the map border; and all the cells around it are at the same terrain level. Each refusal shows its reason on hover
- [ ] **AC-3 Nothing is built on water:** No block or keep can be placed on or above a water point; the reason shown is *water*. A water point is never a gate and never holds a stair. Neighbouring blocks treat it as empty
- [ ] **AC-4 Drawbridge rule:** A gate or gatehouse gets one drawbridge when a water point next to it, on its outer side, has open dry ground beyond it. If several qualify, the one nearest the map edge wins, then the lowest index. It spans exactly one water point. The bridge is derived, never placed or saved
- [ ] **AC-5 Siege:** The drawbridge is down in Build and raised when a wave starts. Enemies attack it from the far bank; when its health (`drawbridge_health`) runs out it falls across the water, and they cross it and attack the gate. It stays down for the rest of the wave, even if its gate falls. It is derived again when Build returns
- [ ] **AC-6 Paths:** Enemies never enter water except over a broken drawbridge. The path preview in Build shows the drawbridge as something to break
- [ ] **AC-7 Way in:** When water leaves no route to the keep, Test does not start and the HUD says why. A route that breaks through walls still counts. Castles without a moat behave as before
- [ ] **AC-8 Gatehouse bonus:** The gatehouse fire bonus (story 017) also applies to enemies attacking its drawbridge
- [ ] **AC-9 Saving:** Water is kept by undo, redo, save, load and "restore castle". Saves from before this story load with no water. Invalid water points are skipped and counted
- [ ] **AC-10 Look:** Water and drawbridge match art bible §3.4, with no gaps at banks, terraces or wall bases. Trees (story 030) stay off cells that touch water
- [ ] **AC-11 Performance:** Digging 100 points in one stroke takes no longer than painting 100 blocks, on the same scene and hardware. Both times are logged in `validation.log`
- [ ] **AC-12 Evidence:** `validation.log` and retained screenshots in `production/qa/evidence/story-029-moat-drawbridge/`: a ringed moat with a drawbridge in Build, enemies at the raised bridge in Test, the fallen bridge in Review, and a moat on a terrace. Owner sign-off

---

## Implementation Notes

- Store water as its own set of grid points in `VertexCastleState`, not as a block type, so `Blocks`, the stats and the shape rules are unaffected. Undo commands, strokes and `VertexCastleSnapshot` carry it too
- Put the drawbridge rule in a new pure `MoatRule`, next to `AccessRule` and `SupportRule`. Freeze bridges in a wave the way stairs are (`BeginSiege`, `EndSiege`, `BreakStair`)
- Append `Drawbridge` to `CellShape` and `PathCellKind`, and new refusals to `PlacementRefusal` with their lines in `PlacementReasons.json` (40 characters at most)
- The outer side of a gate is the side nearer the map border (`VertexCastleState.BorderDistances`), as for the gatehouse banner
- Water costs `EnemyPathfinder.ImpassableCost`. A path that crosses water is therefore the sign that there is no way in (AC-7)
- Moat points share cells with their neighbours, so the same-terrain-level rule in AC-2 keeps every connected moat flat
- Save: an added `water` list of point indices; `CastleSaveFile.FormatMinor` becomes 1
- `GridRenderer` builds the ground mesh once today; digging has to update it during a stroke (AC-11). Check the battered-base flare (story 019) where a wall meets water
- The plinth is 0.3 deep and a level is 0.36: `water_depth` must stay above the plinth's base
- Tunable values, documented in `WaveData.md` and `SiegeLookData.md`:

  | Data name | Starting value | File | Use |
  |---|---:|---|---|
  | `drawbridge_health` | 30 | `WaveData.json` | Health of a raised drawbridge (a gate has 25) |
  | `water_depth` | 0.18 | `SiegeLookData.json` | How far the water lies below the ground, in world units |
  | `water_colour` | `#57706F` | `SiegeLookData.json` | Water; must stay clearly different from the keep's Verdigris `#5F9488` |

- Balance risk to watch in play: building is free and water cannot be broken, so a moat with one gate may become the best answer every time. No cap on moat size in this story

---

## Out of Scope

- Flowing water, rivers
- Raising and lowering the drawbridge by the player
- Drawbridges longer than one point of water
- Water in blueprints and copy/paste
- The Fill tool for water

---

## Files

- `Assets/Data/Building/PlacementReasons.json`
- `Assets/Data/Building/PlacementReasons.md`
- `Assets/Data/Siege/SiegeLookData.json`
- `Assets/Data/Siege/SiegeLookData.md`
- `Assets/Data/Waves/WaveData.json`
- `Assets/Data/Waves/WaveData.md`
- `Assets/Scripts/Building/AccessRule.cs`
- `Assets/Scripts/Building/BatterRule.cs`
- `Assets/Scripts/Building/BlockPlacementController.cs`
- `Assets/Scripts/Building/BuildTools.cs`
- `Assets/Scripts/Building/CastleSaveFile.cs`
- `Assets/Scripts/Building/DecorRule.cs`
- `Assets/Scripts/Building/Editor/AccessValidation.cs`
- `Assets/Scripts/Building/PlacementHoverPreview.cs`
- `Assets/Scripts/Building/PlacementRefusal.cs`
- `Assets/Scripts/Building/QuadTopology.cs`
- `Assets/Scripts/Building/VertexCastleSnapshot.cs`
- `Assets/Scripts/Building/VertexCastleState.cs`
- `Assets/Scripts/Building/VertexClassifier.cs`
- `Assets/Scripts/Grid/GridRenderer.cs`
- `Assets/Scripts/Pathfinding/EnemyPath.cs`
- `Assets/Scripts/Pathfinding/EnemyPathfinder.cs`
- `Assets/Scripts/Pathfinding/PathPreviewView.cs`
- `Assets/Scripts/Siege/HealthDamageView.cs`
- `Assets/Scripts/Siege/HealthModel.cs`
- `Assets/Scripts/Siege/HealthSettings.cs`
- `Assets/Scripts/Siege/SiegeDirector.cs`
- `Assets/Scripts/Siege/SiegeLookSettings.cs`
- `Assets/Scripts/Siege/SiegePreview.unity`
- `Assets/Scripts/Siege/TowerFireController.cs`
- `Assets/Scripts/Siege/Walker.cs`
- `Assets/Scripts/Siege/WaveSet.cs`
- `Assets/Scripts/Siege/WaveSpawner.cs`
- `Assets/Scripts/UI/ClayUi.cs`
- `Assets/Scripts/UI/PhaseHud.cs`
- `Assets/Scripts/UI/StatsPanel.cs`
- `Assets/Scripts/View/CastleVisualStyle.cs`
- `Assets/Scripts/Building/MoatRule.cs`
- `Assets/Scripts/Building/MoatRule.cs.meta`
- `Assets/Scripts/Siege/Editor/MoatValidation.cs`
- `Assets/Scripts/Siege/Editor/MoatValidation.cs.meta`
- `Assets/Scripts/Siege/MoatDemoStage.cs`
- `Assets/Scripts/Siege/MoatDemoStage.cs.meta`
- `Assets/Scripts/Siege/MoatView.cs`
- `Assets/Scripts/Siege/MoatView.cs.meta`

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Integration
**Required evidence**: `validation.log` and retained screenshots in `production/qa/evidence/story-029-moat-drawbridge/`

**Status**: [x] validation.log PASS + screenshots retained

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-017-gatehouses.md`, `production/epics/castle-architect/story-020-wall-walk-access.md`, `production/epics/castle-architect/story-028-terrain-elevation.md`, `production/epics/castle-architect/story-035-vertex-save-format.md`, `production/epics/castle-architect/story-030-automatic-decor.md`
- Unlocks: none

## Completion Notes
**Completed**: 2026-12-14
**Criteria**: 12/12 passing (AC-10 look confirmed and AC-12 owner sign-off given by the owner, 2026-12-14)
**Deviations**: None. Open notes: BlockPlacementPreview scene digs with key 3 but draws no water (read, not run); the gatehouse pier stands on the gate end of the lowered deck (near.png); no raise/fall animation on the bridge
**Test Evidence**: `production/qa/evidence/story-029-moat-drawbridge/` (validation.log PASS, EditMode 119 of 119, build/test/review/terrace/blocked/tool/near screenshots); automated tests waived at qa.level minimal
**Reviewed by**: self, no independent review

## Calls beyond the design
- One bridge per water point · kept 2026-12-14
- Breaking a bridge costs the path the same as a gate · kept 2026-12-14
- Fallen bridge crossed end to end only, stays down through Review · kept 2026-12-14
- A gate that fell has no bridge in Build · kept 2026-12-14
- Redo skips water under a block · kept 2026-12-14
- Terrain levels of gate, water and far bank not compared · kept 2026-12-14
- Fill refused for water · kept 2026-12-14
- Line tool applies the line it previews, for blocks too (`BuildTools.cs`) · kept 2026-12-14
- `water_depth` clamped 0.1-0.28, smoothness 0.6 (`SiegeLookData.json`) · kept 2026-12-14
- Three planks with two iron bands, 80 degrees raised, no raise/fall animation (`MoatView.cs`) · kept 2026-12-14
- Kiln Core damage patches · kept 2026-12-14
- Route line stops at the bank when cut off and runs at deck height over a bridge; stats route "none" when cut off · kept 2026-12-14
- New on-screen words: tool chip, hints, 8 refusals, "Water leaves no way to the keep", "N water points could not be loaded.", "No breach, bridge down · 1 piece lost" · kept 2026-12-14
- Extra triangles close holes at terrace edges (`GridRenderer.cs`) · kept 2026-12-14
