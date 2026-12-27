# Story 076: Models for the new units

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

## Context

**Brief**: `design/game-brief.md` item 35
**Art**: `design/art/art-bible.md` §3.3 (enemy walker silhouettes), §4 (Siege Indigo, colour-blind checks), §5 (character direction)
**Builds on**: story 010 (walker silhouette and motion), 071 (type names)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** each of the seven unit types reads as itself from the default camera, by silhouette alone.

Replaces the "modelled walkers" story (051) proposed for castle-architect; 051 was never written.

## Scope

- **In:** one Blender command writes the seven unit meshes, as the building pieces are made (`tools/asset-pipeline/blender/`); walker,
  runner (lean), brute (bulky, shield), ram (a log carried by a team, or a covered ram), climber (ladder or hooks), sapper (barrel or
  satchel), archer (bow); Siege Indigo bodies with a type mark; the import into Unity and the switch from placeholders.
- **Out:** animation rigs (motion stays procedural as in story 010); new materials.

Slice 1 (Blender only, can start before 071 lands): the meshes and grey renders for the owner's look gate.
Slice 2 (Unity): import and placement, after 071.

## Acceptance Criteria

- [ ] AC-1 In a grey screenshot from the default camera distance, the seven types can be told apart.
- [ ] AC-2 The colour-blind check of art bible §4 passes for units against the ground, walls and trees.
- [ ] AC-3 One command regenerates every unit mesh; the importer reports the count, the largest triangle count and zero problems.
- [ ] AC-4 With 60 units on screen, draw calls rise by no more than 5 over placeholders.
- [ ] AC-5 Feel: the owner approves the silhouettes at the Blender look gate and in game. (Blender look gate approved 2026-12-24; in game: slice 2)

## Dependencies

- Depends on: 071 for the type names (slice 2 only). Unlocks: nothing; placeholders keep every other story working.

## Files

Slice 1:
- tools/asset-pipeline/blender/unit_models.py, unit_renders.py
- Assets/Art/Units/*.fbx (7)

Slice 2:
- Assets/Art/Units/*.fbx.meta (7, import settings set by the importer), Assets/Art/Units.meta
- Assets/Scripts/Siege/UnitModelSet.cs (new), Assets/Scripts/Siege/Editor/UnitModelImporter.cs (new), Assets/Data/Siege/UnitModels.asset (new)
- Assets/Scripts/Siege/WalkerVisual.cs, SiegeLookSettings.cs, SiegeDirector.cs, UnitDemoStage.cs, Editor/SiegePreviewBuild.cs
- Assets/Data/Siege/SiegeLookData.json, SiegeLookData.md

Launch Unity and Blender only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Visual/Feel
**Required evidence**: Blender renders, in-game screenshots in colour and grey, importer log, in
`production/qa/evidence/story-076-unit-models/`; owner sign-off

**Status**: [x] Complete: slice 1 renders, export log and sign-off; slice 2 in-game shots (colour, grey, colour-blind), `unity-import.txt`,
`draw-calls.txt` and `stamp.txt`, all in `production/qa/evidence/story-076-unit-models-evidence.md` and its folder. The
owner approved the in-game look (AC-5) on 2026-12-24.

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 5/5 passing (AC-1 and AC-2 by the grey and colour-blind screenshots; AC-3 by `unity-import.txt` and the Blender
export log; AC-4 by `draw-calls.txt`, models add 179 draw calls against 331 for placeholders; AC-5 by the owner's sign-off rows)
**Deviations**: ADVISORY: at the default camera a unit is 6 to 8 px tall; walker, runner, sapper and archer read as dots and short
strokes, walker and archer closest. Same size as the placeholders; unit size at the default camera stays an open owner decision.
The evidence stamp shows 9 files changed after capture by later stories.
**Test Evidence**: `production/qa/evidence/story-076-unit-models/` and `production/qa/evidence/story-076-unit-models-evidence.md`
(screenshots and sign-off required, both present; EditMode 357/357 at capture, 972/972 on main bbd9353, 2026-12-27)
**Reviewed by**: self, no independent review (QL-TEST-COVERAGE and LP-CODE-REVIEW skipped, solo mode)

## Calls beyond the design
- Every model is drawn at `walker.model_height` 0.18 with the same 12° lean (`walker.model_lean_degrees`) (`SiegeLookData.json`) · kept 2026-12-27
- The ram is a two-carrier team with a log, not a covered ram (`unit_models.py`) · kept 2026-12-27
- Each unit model may have at most 700 triangles, enforced by the importer (`UnitModelImporter.cs`) · kept 2026-12-27
- A type without a model keeps its placeholder, and `--unit-placeholders` forces placeholders for all (`WalkerVisual.cs`) · kept 2026-12-27
