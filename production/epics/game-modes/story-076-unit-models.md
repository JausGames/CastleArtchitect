# Story 076: Models for the new units

> **Epic**: game-modes
> **Status**: In Progress (slice 1 done 2026-12-24; slice 2 waits for 071)
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-24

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

- tools/asset-pipeline/blender/ (new unit script, beside `tower_pieces.py`)
- Assets/Art/Units/ (new), Assets/Scripts/Siege/WalkerVisual.cs, SiegeLookSettings.cs, Assets/Data/Siege/SiegeLookData.json

Launch Unity and Blender only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Visual/Feel
**Required evidence**: Blender renders, in-game screenshots in colour and grey, importer log, in
`production/qa/evidence/story-076-unit-models/`; owner sign-off

**Status**: [ ] Partial: slice 1 renders, export log and sign-off in `production/qa/evidence/story-076-unit-models-evidence.md`
