# Story 090: One click builds one block

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-29

## Context

**GDD**: `design/game-brief.md` (MVP item 2, click to add or remove one block)
**Requirement**: Owner playtest, 2026-12-29: "if you click on a wall at level 1 (to create a tower) it detect 'multiple
build' and start doing weird wall and stuff. Probably that the first click should create the first block, then we should
wait for the player to move enough the mouse to start building a second block."
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

In the owner's recording (Siege, after wave 12), about seven clicks meant to raise one tower took the castle from 105 to
118 blocks and the credits from 395 to 177, and left a wide wall mass at the height limit.

**Cause** (read in the code, not yet reproduced by a test): while the button is held,
`BlockPlacementController.PaintStrokeSegment` picks again under the pointer every frame, even when the pointer has not
moved. The block just placed now stands under the pointer, so the pick hits its side and returns the empty neighbour on
the same level, which the stroke builds. Erase has the mirror flaw: removing a block uncovers the one behind it. A
movement threshold alone would only delay this, so the drag must also stop reading the blocks it changes.

## User story

**As a** player, **I want** one click to build exactly one block and a drag to continue only when I really move, **so
that** I can raise a tower by clicking on it without stray walls that cost credits.

## Owner decisions (2026-12-29)

1. The second edit of a stroke needs both: the pointer has reached another grid point, and it has moved a minimum distance
   from the press. The distance starts at 12 pixels and is data. Holding still never adds anything.
2. A brush drag at level 2 or higher (as the hover note counts levels) builds only on top of existing blocks. A single
   click on a block's side still builds into the air. Bridges are built click by click, or with Line (L) or Box (B).
   **This changes earlier behaviour**: since story 040 a brush drag could also run out into empty air.
3. Erase strokes and the Moat tool (dig and fill in) follow the rule of decision 1.
4. A drag still builds and is paid for as it goes, with no preview of the run. One stroke stays one undo step.

## Scope

**In**: the brush stroke of the left and right buttons, for blocks, erase and the Moat tool, with and without Mirror, in
Siege and Sandbox.

**Out**
- Line, Box, Fill, select, copy/paste, eyedropper and the mend tool: unchanged
- Single-click placement rules, overhangs and support columns (story 040): unchanged
- Shape rules (`VertexClassifier.cs`, story 091), prices, and the look of the hover preview
- A preview of a brush run before it is paid for

## Acceptance Criteria

"Level 1" is the ground level, as the hover note shows it.

- [ ] **AC-1 One click, one block**: a press on any buildable point places exactly one block (plus its mirrored block with
  Mirror on). Holding the button for 120 frames without moving places nothing more, at every level up to the height limit,
  whether the press was on the ground, on a block's top or on a block's side
- [ ] **AC-2 A tower by clicking**: six presses on the same spot, each with up to 8 pixels of hand shake while held, on an
  empty point of a flat board, give one point with 6 blocks and no other new block. In Siege the credits fall by exactly
  the sum of the six prices the hover showed
- [ ] **AC-3 Both conditions**: the second edit happens only once the pointer is over another grid point than at the press
  **and** has been at least the minimum distance away from the press position. Either one alone does nothing. Once the
  distance has been reached it stays reached until release, so the rest of the drag has no further delay
- [ ] **AC-4 Tunable**: the minimum distance is `stroke_start_distance` in `BuildTools.json`, documented in
  `BuildTools.md`: 12, in pixels at 1080p, scaled with the screen like the HUD. A missing or non-positive value falls back
  to 12
- [ ] **AC-5 The drag ignores its own blocks**: after the first edit, the stroke reads the pointer on the surface of the
  stroke's own level, not on the blocks. The same pointer path gives the same points whether or not the blocks it placed
  are there, and at any frame rate
- [ ] **AC-6 Ground drags still work**: on the ground, sloped terrain included, a drag builds every point the pointer
  passes over, with no gap in a fast drag, and leaves existing blocks alone
- [ ] **AC-7 Upper levels stay on blocks**: after the first block, a drag at level 2 or higher builds only on points that
  have a block directly underneath. A drag along a wall raises that wall and stops at its edge, adding no overhang and no
  support column. A support column is not a block. With Mirror on, each side is checked on its own
- [ ] **AC-8 Side click**: one click on the side of an upper block still builds one block into the air, with its column when
  the reach rule asks for one. Line and Box still build through the air
- [ ] **AC-9 Erase**: AC-1, AC-3 and AC-5 hold for a right press on blocks: one block goes, holding still removes nothing
  more, and a drag removes only blocks of the starting level
- [ ] **AC-10 Moat**: AC-1 and AC-3 hold for digging and filling in: one press changes one ground point, and a drag
  continues along the ground
- [ ] **AC-11 Undo and credits**: one stroke is one undo step, and undoing it gives back exactly what it cost. A point
  refused for credits can still be tried again in the same stroke once the pointer comes back to it
- [ ] **AC-12 Evidence**: the retained screenshots listed below

## Technical approach

A starting point; the dev session may do better as long as the criteria hold.

- Move the decision "may this stroke edit another point yet" into a small plain class (press position, press point, distance
  reached), so EditMode tests can drive it with pointer positions and no mouse. The controller keeps the input reading
- After the press, find the point on the stroke's surface instead of with `TryPick`. `TryPickVertexAtHeight` already does
  this for Line and Box, on one flat plane at the start point's height. Levels count from each point's own ground, so on
  sloped terrain a flat plane drifts: level 1 can use the ground raycast without blocks, and upper levels need each
  point's own level height
- A press on a block's side starts on a point that is not the one the surface gives under the pointer. Remember the point
  the surface gives at the press, and continue only when the reading differs from it
- The surface ignores blocks that stand in front of it, so a drag can build behind a tall tower, as Line and Box do today

## Dependencies

- Depends on: 029, 034, 038, 040, 080 (all in the code on `main`)
- Parallel with 088, 089 and 091. Story 091 changes `VertexClassifier.cs`; this story must not

## Files

- `Assets/Scripts/Building/BlockPlacementController.cs`
- `Assets/Scripts/Building/` one new file for the stroke rule
- `Assets/Scripts/Building/BuildTools.cs` (`BuildToolSettings`)
- `Assets/Data/Building/BuildTools.json`, `BuildTools.md`
- `Assets/Tests/EditMode/Building/Editor/` one new test file
- A scripted demo stage for the evidence, following `Assets/Scripts/Siege/CreditsDemoStage.cs`

## Verification plan

**Story Type**: Integration

- EditMode tests for AC-1 to AC-11. The held-still and tower tests must be shown to fail on the old stroke code first
- Full EditMode suite, compared with the same run on `main` before the change
- A scripted stage that plays pointer positions through the real stroke code in the built game, launched only through
  `tools/run-hidden.ps1`. No control of the real mouse, no screen capture
- Retained in `production/qa/evidence/story-090-click-drag-threshold/`:
  1. A tower raised by six shaky clicks, with the block total and the credits visible, before and after the change
  2. A drag along a wall top that stops at the wall's edge
  3. A ground drag over sloped terrain
  4. A block after one held right click, and an erase drag
  5. A moat point after one held click, and a dug run
  6. One side click building into the air
  7. `editmode-results.xml` and the log of the stage

Not covered by the scripted stage: how 12 pixels feels in the hand. The owner judges that in the final review and can change
the value in `BuildTools.json`.

## Test Evidence

**Status**: [ ] Not created
