# Story 030: Automatic decor: banners, torches, trees

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-14

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Re-plan. Re-plan automatic decor for the dual mesh. Rewrite acceptance criteria before building.

**Resolved (2026-12-14)**: acceptance criteria rewritten for the point grid, approved by the owner. Trees may grow in courtyards (art bible §6 amended), unreachable walkways get no torches, and decor freezes while a wave runs.

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 28, from the building-tool review with the owner, 2026-12-02

**Decision (owner, 2026-12-02)**: decor is automatic and never decided by the player

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] **AC-1 Rule:** Decor is computed from the castle and the grid only. There is no decor tool, player control, undo entry or save data. The same castle always gets the same decor, and an edit only changes decor near it or on the walkway run it changes
- [ ] **AC-2 Tower pennants:** A point whose exposed top block is classified Tower and that is at least `banner_min_height` blocks tall flies a pennant on its cap. It stays lower than the keep's pennant, which is unchanged
- [ ] **AC-3 Gatehouse banners:** Each gatehouse (story 017) hangs one banner above its passage, on the side nearer the map edge, without covering the arch or portcullis. Plain gates get none
- [ ] **AC-4 Banner colour:** Pennants and banners use the house-variant roof colour paired with the block's façade colour (art bible §4.3, §6). A gatehouse uses the colour of its lower-index wall point
- [ ] **AC-5 Torches:** Each gate and gatehouse has one torch on each of its two wall points, on the same outer side. Each reachable walkway run (story 020) has torches at least `torch_every_points` grid steps apart along the run, and always at least one. An unreachable run gets none. Torches stay clear of tower doors and stair landings
- [ ] **AC-6 Trees:** Trees stand inside cells, never on grid points, so they stay off the edges walkers follow. A cell qualifies when it has no rock and every corner is at least `tree_clearance` grid steps from any block, column, stair, gate or gatehouse. In a courtyard (ground cut off from the map edge by the castle) the clearance is `tree_courtyard_clearance`. Trees grow in clumps of toy trees (art bible §1.3), shrink to fit warped cells, stand at their cell's terrain height, and disappear or return with place, remove, undo, redo and load
- [ ] **AC-7 States:** Torches are lit (small Ember Gold flicker, emissive only) and banners sway only while a wave runs. In Build, Review, Win and Lose torches are unlit and banners still (art bible §2.1, §4.4, §6)
- [ ] **AC-8 Siege:** Decor freezes when a wave starts: nothing new appears until Build returns, when it is computed again. A pennant falls with its tower's top block. A gatehouse banner falls when the gatehouse is breached or loses a framing tower. Torches go out at a breached gate, and fall with the block that carries them
- [ ] **AC-9 No interference:** Decor has no colliders and does not change clicks, placement, enemy paths, health or tower fire. The cutaway (story 025) hides decor above the cut
- [ ] **AC-10 Performance:** Solve and redraw time for a 100-point painted stroke is at most 10% above commit `66a99bd`, on the same scene, hardware and procedure as story 022. Decor adds at most `decor_max_draw_calls` draw calls. Both are logged in `validation.log`
- [ ] **AC-11 Evidence:** Retained screenshots in `production/qa/evidence/story-030-automatic-decor/`: one castle in Build, in Test with torches lit, and in Review after a breach; a courtyard with trees; a cutaway; near and far camera views. Owner sign-off

---

## Implementation Notes

- Decor is derived state like columns and stairs; it is never stored or saved. Keep the rule pure (`DecorRule`), next to `AccessRule` and `SupportRule`, and read walkway runs from `AccessRule`, gatehouses from `VertexClassifier.TryGetGatehouse`
- The wave freeze is needed because a wall that loses its neighbours is classified Tower and would otherwise sprout a pennant mid-siege
- Use GPU instancing for trees and torches. Torches add no real lights
- Trees and spacing use a hash of the cell or point index, never a runtime random
- Store tunable values in a `decor` section of `SiegeLookData.json`, documented in `SiegeLookData.md`:

  | Data name | Starting value | Allowed limits | Use |
  |---|---:|---:|---|
  | `banner_min_height` | 3 blocks | 2–6 | Shortest tower that flies a pennant |
  | `pennant_height` | 0.6 level heights | 0.3–0.9 | Pole height; below the keep's `pole_margin` so the keep's pennant stays highest |
  | `torch_every_points` | 4 grid steps | 2–8 | Minimum spacing of torches along a run |
  | `tree_clearance` | 2 grid steps | 1–4 | Distance from the castle outside courtyards |
  | `tree_courtyard_clearance` | 1 grid step | 1–3 | Distance from the castle inside courtyards |
  | `tree_clump_chance` | 0.15 | 0–0.5 | Share of qualifying cells that start a clump |
  | `tree_max_height` | 0.9 level heights | 0.4–1.5 | Tallest tree |
  | `decor_max_draw_calls` | 16 | 8–40 | Draw-call budget in AC-10 |

---

## Out of Scope

- Player-placed decor or a decor toggle per object
- Animals, people or NPCs (art bible §5: any moving figure is a threat)

---

## Files

- `Assets/Data/Siege/SiegeLookData.json`
- `Assets/Data/Siege/SiegeLookData.md`
- `Assets/Scripts/Building/VertexClassifier.cs`
- `Assets/Scripts/Siege/Editor/SiegePreviewBuild.cs`
- `Assets/Scripts/Siege/SiegeDirector.cs`
- `Assets/Scripts/Siege/SiegeLookSettings.cs`
- `Assets/Scripts/Siege/SiegePreview.unity`
- `Assets/Scripts/Siege/WallWalkDemoStage.cs`
- `Assets/Scripts/View/CastleVisualStyle.cs`
- `Assets/Scripts/Building/DecorRule.cs`
- `Assets/Scripts/Building/DecorRule.cs.meta`
- `Assets/Scripts/Siege/DecorDemoStage.cs`
- `Assets/Scripts/Siege/DecorDemoStage.cs.meta`
- `Assets/Scripts/Siege/DecorGlow.mat`
- `Assets/Scripts/Siege/DecorGlow.mat.meta`
- `Assets/Scripts/Siege/DecorMatte.mat`
- `Assets/Scripts/Siege/DecorMatte.mat.meta`
- `Assets/Scripts/Siege/DecorView.cs`
- `Assets/Scripts/Siege/DecorView.cs.meta`
- `Assets/Scripts/Siege/Editor/DecorValidation.cs`
- `Assets/Scripts/Siege/Editor/DecorValidation.cs.meta`

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Visual/Feel
**Required evidence**: Retained screenshots and `validation.log` in `production/qa/evidence/story-030-automatic-decor/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-003c-context-driven-buildings.md`, `production/epics/castle-architect/story-010-art-siege-visuals.md`, `production/epics/castle-architect/story-017-gatehouses.md`, `production/epics/castle-architect/story-020-wall-walk-access.md`, `production/epics/castle-architect/story-022-house-roof-variety.md`, `production/epics/castle-architect/story-025-cutaway-view.md`, `production/epics/castle-architect/story-028-terrain-elevation.md`, `production/epics/castle-architect/story-040-overhangs-on-points.md`
- Unlocks: `production/epics/castle-architect/story-029-moat-drawbridge.md`

## Completion Notes
**Completed**: 2026-12-14
**Criteria**: 11/11 passing (AC-7 motion and the Win and Lose states, and AC-9's clicks, paths and fire, on the owner's yes)
**Deviations**: ADVISORY — decor sizes, sway and flicker speeds and the tree green are constants in `DecorView.cs` and `DecorRule.cs`, not in `SiegeLookData.json`. ADVISORY — the captures use one wall colour; the other three colour pairings (AC-4) have not been seen on screen.
**Test Evidence**: captures, `draw-calls.txt` and `editmode.xml` (119 of 119) in `production/qa/evidence/story-030-automatic-decor/`; sign-off in `production/qa/evidence/story-030-automatic-decor-evidence.md`
**Reviewed by**: self, no independent review

## Calls beyond the design
- Pennants are tapered and each tower's has its own fixed direction (`DecorView.cs`) · kept 2026-12-14
- The gatehouse banner hangs from a two-post timber frame on top of the gatehouse (`DecorView.cs`) · kept 2026-12-14
- Tree green `#7E8A62` (`DecorView.cs`) · kept 2026-12-14
- Torch, flame and tree sizes; the second tree in a clump is 70% size (`DecorView.cs`, `DecorRule.cs`) · kept 2026-12-14
- Sway of 14° (pennants) and 6° (banners) at 0.45 Hz; flicker at 2.1 Hz (`DecorView.cs`) · kept 2026-12-14
- 55% chance a clump spreads to a neighbouring cell (`DecorRule.cs`) · kept 2026-12-14
- A walkway made only of door or stair points still gets one torch there (`DecorRule.cs`) · kept 2026-12-14
- A closed gate counts as shutting off a courtyard (`DecorRule.cs`) · kept 2026-12-14
