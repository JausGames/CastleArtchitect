# Story 014: Enemy path preview during Build

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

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

- Assets/Scripts/Pathfinding/EnemyPathTracker.cs
- Assets/Scripts/Pathfinding/PathPreviewView.cs (new)
- Assets/Scripts/UI/PhaseHud.cs
- Assets/Data/Siege/SiegeLookData.json
- Assets/Data/Siege/SiegeLookData.md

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
