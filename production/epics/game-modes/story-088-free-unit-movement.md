# Story 088: Free movement for siege units

> **Epic**: game-modes
> **Status**: Ready
> **Layer**: Core
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-29

## Context

**Brief**: `design/game-brief.md` items 4, 12, 28, 34; decisions log in `EPIC.md` ("Units")
**Builds on**: 005 (spawner), 014 (path preview), 028 (terrain), 029 (moat), 072 and 073 (unit types), 074 (raids), 075 (groups and sides)
**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH (every unit behaviour goes through `Walker.cs`; balance shifts)

**Owner's remark (playtest, 2026-12-29):** "I don't like the pathfinding for the siege units, they should not follow the tile edges:
they should move everywhere they want on the map, like in age of empire."

**Goal:** units cross the ground in any direction, have bodies that never stack, queue at narrow openings and spread along the wall they
attack.

**Today:** `EnemyPathfinder` searches grid points joined by grid edges, `Walker` walks that route point by point, units overlap freely,
and a whole group enters at one border point and strikes one block from one spot.

## Scope

**In**
- **Free routes.** The search still decides where to go and what to break, at today's costs. The walked route is then straightened across
  open ground, clear of blocks, rock, water and cliffs.
- **Bodies.** Each type has a body radius from data. Units push apart, go round each other and never stack.
- **Openings.** Units funnel through a gate, breach or drawbridge and the rest wait behind. No unit re-routes because it waits.
- **Attack spread.** Units line up around the chosen block. Those with no room strike the block on either side of it, one block each side at
  most. At a gate, gatehouse or drawbridge they do not spread: they wait.
- **Entry.** The units of a group enter along a short stretch of their side, centred on the point the preview shows.
- **Trees.** Units step round trees. Trees never change the chosen route and never close a passage.
- **Steps in the ground.** A one-level step is crossed anywhere along it, with a visible climb that slows the unit going up. Cliffs of two
  or more levels stop everyone, as today.
- **Preview.** One smooth dotted line per group along the free route, with today's breach mark, climber line and closed-wall rings.
- A before and after comparison of the same waves.

**Out**
- Armies keeping ranks or marching in step: story 089.
- Any change to unit, tower, block or path cost numbers. A balance pass follows 088 and 089.
- What units decide to break, raid or shoot (stories 072 to 074), apart from the attack spread above.
- Player control of units; physics (rigidbodies, NavMesh colliders on blocks).

## Rules

1. **No new way in.** A free route opens nothing that today's rules keep shut. Two blocks that touch only at the corners of one tile still
   close the gap between them. Water is crossed only on a drawbridge, from one end to the other.
2. **No closed way.** Any opening the search may use lets every unit type through, one at a time at least, the ram included.
3. **Waiting is not being stuck.** A unit queuing behind others does not count toward `idle_give_up_seconds`. Only one that stands in
   front of something it may not strike does, as today.
4. **Spread respects strike rules.** A unit strikes a side block only if its type may strike that kind; otherwise it waits. A sapper with
   no room at the chosen block may blow up a side block. The keep has no side blocks: units ring it.
5. **Raids** follow the same rules: free route there and back, spread at the target.
6. **Climbers** climb the wall block their route chose, side by side as far as its face has room; the others wait below.
7. **Fallen units** do not block anyone.
8. **Repeatable.** The same castle, wave, seed and frame step give the same movement every run.

## Movement interface for story 089

088 owns body size, spacing, avoidance, queuing and attack places. 089 adds formations on top and writes no avoidance of its own. It can
rely on:
- a unit's **free route** as a list of ground positions, and the unit's progress along it;
- a **preferred place** any caller can set and clear on a unit: the unit heads there when it is reachable and falls back to its route when it
  is not;
- a **preferred speed** no higher than the unit's own, so a group can keep pace;
- each unit's **position, heading, body radius and state** (walking, waiting, climbing, striking, raiding);
- the **entry places** of a group, which a caller can replace.

Names and types are the developer's choice, listed under "Interface as built" in this file when the story closes.

## Acceptance Criteria

- [ ] AC-1 On open flat ground a unit walks a straight line to its next corner, whatever the tile edges do. Tested on at least three
  directions and two board seeds.
- [ ] AC-2 No unit's body centre ever enters a standing block, rock, open water, or crosses a cliff. Checked every frame over full waves on a
  walled castle, a moat castle and a terrain board.
- [ ] AC-3 Rule 1 holds: for a set of castles (closed ring, corner-touching blocks, moat with and without a drawbridge), the free route breaks
  the same first block, or crosses the same bridge, as the search does.
- [ ] AC-4 Two living units on the ground never overlap by more than the allowed squeeze (a data value), away from entry and climbs.
- [ ] AC-5 60 mixed units pass a one-point gate and a drawbridge. All get through, none is stuck, and the queue is visible behind.
- [ ] AC-6 A crowd breaking a wall strikes the chosen block and at most one block each side; at a gate only the gate is struck. A ram never
  strikes a house or tower through the spread.
- [ ] AC-7 When a block breaks, waiting units move into the opening without walking back to a grid point first. Same after a raid ends.
- [ ] AC-8 A group enters over a stretch of its own side, never on water or rock, and no two units appear on the same spot.
- [ ] AC-9 Units walk round trees. With and without trees the first block broken is the same.
- [ ] AC-10 A unit going up a one-level step visibly climbs and loses time by the data value; going down costs none.
- [ ] AC-11 Climbers, archers, sappers, rams, raids and the give-up rules behave as in stories 072 to 074; their existing tests pass, and any
  test changed because it assumed grid points is listed with the reason.
- [ ] AC-12 The preview draws the free route, one per group. In a real wave the group's first struck block is the one marked.
- [ ] AC-13 Two runs with the same seed and fixed frame step give identical unit positions at the end of the wave.
- [ ] AC-14 With 120 mixed units, a steady 60 fps on this machine outside frames where a block breaks; break frames are no slower than the
  baseline measured here before the change. With 350 units, 30 fps or better, same exception. Movement's own time per frame is reported.
- [ ] AC-15 The interface for story 089 is public, documented and covered by tests: a unit given a preferred place goes to it, keeps clear of
  others, and returns to its route when it is cleared.
- [ ] AC-16 Before and after comparison with story 087's harness (`SiegeBalanceStage`, `--siege-balance`): the walled castle over its 8 maps,
  same settings. Reports the wave it falls at (19.9 on average after 087), blocks broken per unit type and wave length. Reported to the
  owner, no number changed.

## Dependencies

- Depends on: 071 to 075 and 087 (complete).
- Unlocks: 089 army formations, then a balance pass.
- Overlaps: 091 (houses and one-block walls) may change what counts as a wall or house: read kinds only through
  `EnemyPathfinder.KindOf`.

## Files

Expected; the developer confirms the list before coding.
- Assets/Data/Siege/MovementData.json and MovementData.md (new: body radii, allowed squeeze, wall clearance, entry stretch, step climb time)
- Assets/Scripts/Pathfinding/ (new: free route building and walkable-ground checks; `EnemyPath.cs`, `PathGraph.cs`, `PathField.cs`)
- Assets/Scripts/Pathfinding/PathPreviewView.cs
- Assets/Scripts/Siege/ (new: crowd movement and attack places)
- Assets/Scripts/Siege/Walker.cs
- Assets/Scripts/Siege/WaveSpawner.cs
- Assets/Scripts/Siege/SiegeDirector.cs
- Assets/Scripts/Siege/DistractionField.cs
- Assets/Scripts/Siege/FreeMovementDemoStage.cs (new: scripted stages for the evidence)
- Assets/Tests/EditMode/Pathfinding/Editor/ and Assets/Tests/EditMode/Siege/Editor/

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**, in `production/qa/evidence/story-088-free-unit-movement/`:
- EditMode results, full suite
- Screenshots: open-ground march with unit trails drawn over the tiles (before and after), queue at a gate, queue at a drawbridge, crowd
  spread on a wall, breach being entered, group entering at the edge, units among trees, units on a terrace step, climbers on a wall, Build
  preview with one and three groups
- Logs of the every-frame checks (AC-2, AC-4, AC-13)
- Performance logs, before and after, both measured on this machine (AC-14)
- The harness tables, before and after (AC-16)

**Status**: [ ] Not yet created

## Owner decisions (2026-12-29)

- Movement is free in every direction and units have bodies that do not stack.
- At narrow openings units queue and squeeze; they do not look for another way.
- Units with no room strike the blocks beside the chosen one, one block each side at most. Not at gates: there they wait.
- A group enters along part of its edge, around the previewed point.
- The preview stays one line per group, smoothed.
- Units walk round trees.
- One-level steps are crossed anywhere, slower going up.
- 120 units at 60 fps; the Sandbox maximum of 350 must stay playable, 30 fps or better.
- Balance: compare and report here, retune in a later pass.

**Earlier decisions this changes**
- Brief item 4, "enemy pathfinding on the point graph": the graph still chooses the route, units no longer walk along it.
- Story 029, units on the field re-route "by grid edges only": they now re-route from where they stand. Never crossing water still holds.
- Story 075, a group spawns at one border point: it now enters along a stretch of its side.
- Story 030, trees are decoration only: units now step round them.

## Calls beyond the owner's answers

Confirmed with this draft: rules 1 to 8, and AC-14's exception for frames where a block breaks. Those frames are already slow today (up to
77 ms in story 074's logs, recorded on the earlier, faster machine), and movement is not the cause.
