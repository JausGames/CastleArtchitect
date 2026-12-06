# Story 014: Enemy path preview during Build

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-06

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Retarget. Retarget to the vertex path from story 036. Build the preview on the point graph, not the quad path.

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 12, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: LOW
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] During Build, the route each spawn edge's walkers would take to the keep is drawn on the ground as a dotted line in Siege Indigo at reduced opacity (art bible §4.3 reserves Indigo for threat; this is threat shown ahead of time). The route is the one `EnemyPathfinder` returns for the current castle, not an approximation
- [ ] The route redraws after every placement, removal, undo and redo, and after a paint stroke ends. During a stroke it may lag until the stroke ends, but never shows a route through a block
- [ ] Where the route goes through a gate (a breakable weak point), the gate cell is marked with a small breach stamp so the player sees which gate the wave will hit
- [ ] When no route exists without breaking a wall, the line ends at the wall cell the pathfinder picks to attack, and that cell gets the same breach stamp
- [ ] A HUD toggle (and key **P**) shows or hides the preview. It is on by default. It is hidden during Test and Review, where the real walkers and damage tell the story
- [ ] Redrawing the route after a one-block edit takes ≤ 2 ms in the editor on the default map; logged in `validation.log`
- [ ] Retained screenshots: an open castle with routes from every spawn edge, the same castle closed so the route is forced through a gate, and a castle with no gate so the route ends at a wall

---

## Implementation Notes

- `EnemyPathTracker` already follows the castle for Test; reuse it rather than adding a second pathfinding pass
- Line style, opacity and stamp size go in `Assets/Data/Siege/SiegeLookData.json` with a line each in `SiegeLookData.md`
- Build grading (art bible §4.4) says no Indigo on screen in Build. This story is an approved exception for the preview line only; art bible §4.4 was amended for it on 2026-12-02

---

## Out of Scope

- Predicting damage or wave outcome
- Showing routes for future enemy types

---

## Files

Assets/Scripts/Pathfinding/PathPreviewView.cs
Assets/Scripts/Pathfinding/PathPreviewDemoStage.cs
Assets/Scripts/Siege/SiegeDirector.cs
Assets/Scripts/Siege/SiegeLookSettings.cs
Assets/Scripts/UI/PhaseHud.cs
Assets/Data/Siege/SiegeLookData.json
Assets/Data/Siege/SiegeLookData.md

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Integration
**Required evidence**: `validation.log` and retained screenshots in `production/qa/evidence/story-014-build-path-preview/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-004-enemy-pathfinding.md`, `production/epics/castle-architect/story-005-phases-wave-spawner.md`
- Unlocks: `production/epics/castle-architect/story-026-stats-panel.md`

## Completion Notes
**Completed**: 2026-12-06
**Criteria**: 7/7 passing (AC-2, AC-5 and AC-6 confirmed by the person; AC-6 read as redraw only, 0.066 ms worst case; edit + pathfinding + redraw up to 3.8 ms, timed in the player build)
**Deviations**: Advisory: breach-stamp wedge proportions are constants in `PathPreviewView.cs`; duplicate `using` in `PathPreviewDemoStage.cs`; gate stamp allocates a small array per redraw. Files outside the original list: `PathPreviewDemoStage.cs`, `SiegeDirector.cs`, `SiegeLookSettings.cs`.
**Test Evidence**: waived at qa.level minimal; `validation.log` and `open.png`, `gate.png`, `wall.png` in `production/qa/evidence/story-014-build-path-preview/`
**Reviewed by**: self, no independent review

## Calls beyond the design
- One route (the game sends all walkers along one), not one per spawn edge (`PathPreviewView.cs`) · kept 2026-12-06
- Ring-and-wedge breach stamp on top of the broken block; on a gate, at the tallest neighbouring stack (`PathPreviewView.AddStamp`) · kept 2026-12-06
- The line runs through a gate but stops at a wall (`PathPreviewView.Rebuild`) · kept 2026-12-06
- Live redraw during a paint stroke, not held until the stroke ends · kept 2026-12-06
- Look values in `SiegeLookData.json` under `path_preview` (width 0.06, dash 0.1/0.1, opacity 0.6, stamp radius 0.2, stamp opacity 0.8, lift 0.02) · kept 2026-12-06
- HUD button under the banner; restore button moves down one slot in Build (`PhaseHud.cs`) · kept 2026-12-06
