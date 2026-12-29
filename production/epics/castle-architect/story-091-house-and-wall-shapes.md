# Story 091: Houses by shape, walls one block wide

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Core
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-29

## Context

**Brief**: `design/game-brief.md` items 3, 4 and 20, and "Out of scope" (thick ramparts)
**Builds on**: 033 (classification), 020 (access), 022, 047 and 048 (houses), 072 (ram), 077 (house fire), 080 (credits), 081 (closed wall), 087 (balance)
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH (every system reads the role of a block)

**Goal:** a small group or a filled square of blocks is a house wherever it stands, and a wall is never more than one block wide.

**Today:** a house needs every neighbour filled, so it only exists inside a ring of wall, and almost everything else is wall.

### Owner decisions (2026-12-29)

| Question | Decision |
|---|---|
| Line length | 4 or more blocks in a one-wide line are wall. 2 or 3, straight or bent, are a house |
| House built against a wall | The wall line stays wall; only the added blocks become house |
| One block stuck to a wall | Wall |
| Thick rampart | All house |
| 2 or 3 blocks on top of a wall | Wall. A filled square up there is a house |
| Raised block on a piece of 2 or 3 | One level above its neighbours: house. Two or more: tower, and the piece beside it is wall |
| During a siege | Roles freeze at the start of the wave, until the next edit after it |
| Rams | May strike houses. Climbers still cannot climb them |
| Gate | Needs wall on both sides. No gate next to a house |
| Price and health | Unchanged: price follows the shape, a house keeps 100 health |
| Front door | One at ground level when the house has no wall-walk door |

These change three earlier decisions: "a house is a fully surrounded point" (brief item 3, kept by story 047), "rams never strike houses"
(story 072), and "one door per house, only onto a wall-walk" (story 047).

## The rule

Roles are worked out per level, from the ground up. "Touching" means joined by a grid edge.

1. **Tower:** a block with no neighbour on its level. The blocks under it are tower too, unless rule 2 or 6 says house.
2. **On a house:** a block above a house is a house. It takes no part in rules 3 to 5.
3. **Filled square:** the blocks on all four corners of a grid cell are house, except those that carry a wall line. The keep never
   completes a square.
4. **Carrying a wall line:** where one-wide lines meet a clump of filled squares at two places, the wall runs on between them along the
   clump's edge.
   - The route never uses a block whose neighbours are all filled.
   - It is at most one block longer than the shortest way through the clump.
   - Among such routes, the one nearest the map border wins; ties go to the lowest point index.
   - With no such route, the clump stays house and the wall stops on each side of it.
5. **One-wide pieces:** the remaining blocks and the carrying blocks form connected pieces. A piece is wall when it has 4 or more blocks,
   contains a tower, or is above ground with at least one block standing on a wall. Otherwise it is house.
6. **Raised block on a ground piece of 2 or 3:** it makes a tower only when it stands two or more levels above every neighbour.

The keep counts as a neighbour but is never part of a house or wall, so one to three blocks against the keep are a house. The same castle
always gives the same roles, whatever order it was built in.

## Scope

- **In:**
  - The rule, computed once per change and shared by everything that reads a role
  - Redrawing every block whose role changes, however far away it is
  - Frozen roles during a siege and its Review
  - Rams striking houses, in both their route and their attack
  - Free-standing houses: ground-floor walls, corners, windows, front door, roofs, damage marks and fire
  - Demo stages and tests that relied on the old rule
- **Out:**
  - Mouse input in `BlockPlacementController.cs` (story 090)
  - Prices, health and break costs
  - Climbers crossing roofs
  - New house styles, and new Blender pieces: if one proves necessary, stop and ask the owner
  - Converting saved castles: they load with the new roles
  - Saving the frozen roles: they are worked out again after a load

## Approach

1. **Rule.** The rule, its tests, the redraw and the siege freeze. A piece can change role far from the edit, so the fixed three-point
   reach of `VertexCastleState.CollectAffected` is no longer enough.
2. **Siege.** Rams, then a check of every reader of `CellShape.House` and `CellShape.Wall`.
3. **Look.** Free-standing houses and the front door. **Look gate:** the owner approves screenshots before slice 4.
4. **Checks, balance figures and evidence.**

## Acceptance Criteria

- [ ] AC-1 **Shapes:** unit tests cover every decision above, plus: long L, 2 by N, one-wide ring, ring with a house inside a corner,
  T junction, short wall to a tower, thick ring, house at the end of a wall, blocks against the keep. Each runs on a regular grid and on
  at least three seeds of the real board.
- [ ] AC-2 **One block wide:** on 1,000 random castles with fixed seeds, no grid cell has four wall blocks at its corners on one level,
  except where rule 4 carries a line round a bend. Each exception is logged and explained.
- [ ] AC-3 **Order:** building the same castle in shuffled orders, and by undo, redo and load, gives the same roles.
- [ ] AC-4 **Live updates:** after each edit of a painted line, square and ring, the picture equals a full rebuild, including blocks far
  from the edit.
- [ ] AC-5 **Siege freeze:** no standing block changes role between the start of a wave and the first edit after it. Health, repair
  prices, paths, access, roofs and challenges all read the frozen role.
- [ ] AC-6 **Gates:** a gap with wall on both sides is a gate; a gap beside a house is not. A closed ring of houses still needs an opening
  before Test, and opening it by removing blocks always works.
- [ ] AC-7 **Rams:** a ram breaks through a ring made only of houses. Climbers never climb a house.
- [ ] AC-8 **Credits:** the shown price equals the credits taken through every role change, and the 1,000-sequence test of story 080 still
  passes.
- [ ] AC-9 **Look:** free-standing houses of 2, 3, L, 2x2 and 2x4, at 1 to 3 levels, have no gap, no missing wall and no doubled face, on
  flat ground, on a terrain step and at the board edge.
- [ ] AC-10 **Door:** each house has at most one door. It opens onto a wall-walk where it does today, otherwise on a free ground-floor
  face. A house with neither has none, and the log says why.
- [ ] AC-11 **Performance:** measured before and after on this machine. If a one-block edit or a hover price takes more than 1.25 times as
  long, stop and tell the owner.
- [ ] AC-12 **Balance figures:** story 087's balance stage runs before and after on the same castles, plus one ringed by houses only.
  Report the results; change no value.
- [ ] AC-13 **Regression:** all EditMode tests and the wall, access and decor validations pass. Every test changed because of the new rule
  is listed with the reason.
- [ ] AC-14 **Feel:** the owner approves the look gate and then the finished story in play.

## Risks

- **The wall line on irregular ground:** rule 4 was tried on square-grid sketches only. If it picks an odd route on the real board, show the
  owner before changing it.
- **Flicker while painting:** the first three blocks show as a house. The owner accepted this, and the credits jump that comes with it.
- **Ground-floor house walls** have never been in full view, so faults may appear that stories 047 and 048 could not show.
- **House rings:** 100 health for 8 credits may prove too strong. AC-12 gives the figures.

## Dependencies

- Depends on: 077 and 087 (merged 2026-12-29). Shares no planned file with 090.
- Unlocks: nothing.

## Files

- `Assets/Scripts/Building/`: `VertexClassifier.cs`, `VertexCastleState.cs`, `AccessRule.cs`, `CostRule.cs`, `HouseStyleRule.cs`, a new
  role-map file
- `Assets/Scripts/DualGrid/`: `DualCastleView.cs`, `DualHouseOpeningRule.cs`, `DualHouseOpeningView.cs`, `DualHouseRoofView.cs`, and their
  validations
- `Assets/Scripts/Pathfinding/EnemyPathfinder.cs`
- `Assets/Scripts/Siege/`: health model, director, demo stages
- `Assets/Data/Waves/WaveData.md` (ram)
- `Assets/Tests/EditMode/`

Launch the game, Unity and Blender only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived, but the screenshots are not. AC-1 to AC-8 ask for tests anyway.*

**Story Type**: Integration
**Required evidence**, in `production/qa/evidence/story-091-house-and-wall-shapes/`: test results, validation and performance logs, balance
figures, and screenshots of:

- each free-standing house shape, near and far
- a line painted from 1 to 5 blocks, in steps
- a house against a wall, and a house in a ring's corner
- a thick rampart, and two cottages with an alley
- a front door close up
- a broken wall stub during a wave, in Review and after an edit
- a ram breaking a house

**Status**: [ ] Not yet created
