# Story 050 slice 1: face finder and oracle, old placement (no visual change)

Run with `bash run-oracle.sh fixtures seed5 seed7 seed11` (one Unity call per board through tools/run-hidden.ps1; seeds twice, A and B).

- `compile.log`, `compile.exit`: the compile check (`commands.smoke`, with the editor path of this PC). Exit 0, no `error CS`.
- `oracle-fixtures.log`: the oracle on the regular and warped fixtures on today's placement, two runs in one call (count compared).
- `oracle-seed5-old-placement-A.log` / `-B.log` (and seed7, seed11): the oracle on a generated board, two separate calls; the `COUNT` lines of A and B must be equal.
- `*.progress`: time per 20 blocks (draw, finder and oracle seconds).
- `*-unity.log`: the Unity editor log of each call. Its "Destroy may not be called from edit mode" lines come from the existing `DualCastleView.OnDestroy` when the editor check releases a view (`WallSeamValidation.Release`), not from this story.
- `*.axis`: one line per patch on an axis attack that fails Shows, with what hides it ("hidden by [...]": the ray start inside a mesh, or the mesh hit before the patch and how far in front of the face).
- `*.disagree`: faces where the finder (the block's own triangles) and the oracle's rays (the whole castle) disagree.
- `before-ac2/`, `before-stairs/`, `before-raystart/`: the logs of the earlier runs, kept for comparison.

## Results, 2026-12-24 (rays start 0.10 in front of the face, the free-face clearance)

AC-2, the Shows check on axis attacks only, on today's placement:

| Board | Axis patches | Fail Shows | Verdict |
|---|---|---|---|
| seed 5 | 3,986 | 3,340 (83.8%) | FAIL, as AC-2 requires |
| seed 7 | 5,010 | 4,294 (85.7%) | FAIL, as AC-2 requires |
| seed 11 | 4,306 | 3,598 (83.6%) | FAIL, as AC-2 requires |
| regular fixtures | 2,274 | 132 (5.8%) | straight, step, keepbeside, towerhouse and mixed pass; the other eight fail on the blocks below |
| warped fixtures | 2,064 | 1,394 (67.5%) | FAIL |

Seed counts: A and B identical for seeds 5, 7 and 11. Fixtures: "COUNT OF MARKS TESTED IDENTICAL ACROSS 2 RUNS". Every exit code 0, no `error CS`.

The 132 regular-fixture failures (146 with the old ray start; the move cleared 14 stair cases at T, ring and ring2):

- 90 under window and door frames, 0.00–0.05 in front of the face: plain-house 48, 59, 61, 71; style-beside 48, 49, 59, 71; style-onwalls 59; style-tower 48, 49, 60.
- 24 at point 37 next to the stairs at 48 (L, T, ring, ring2): the ray start lies inside the stairs, so the stairs reach within 0.10 of the face where the patch sits. The finder still calls that face free because its free check casts one ray from the face centre only. Slice 2 should test the clearance over the patch area.
- 12 under the battered bases at style-beside 51, 62, 73.
- 6 at style-tower point 81, whose face lies inside neighbouring cells and the batter.

## Engine check (unity-specialist, read only) — fixes for slice 2

Nothing breaks a criterion today. Before the finder places marks:

- `BlockFaceFinder.IsFree` reuses `_hits` while `Find` loops over it: give it its own `_freeHits` list. Test the clearance over the patch area, not one ray from the face centre.
- The finder works in the view's local space: place marks through `view.transform.TransformPoint`, and have the oracle assert the view transform is identity.
- `DualCastleView.CollectBlockTriangles` / `CollectCastleTriangles` allocate a new list per call: reuse fields. Guard `Array.IndexOf` returning -1. Note the bucket-order dependence in a comment.
- `patch_stand_out` has no range check in `SiegeLookSettings`.
- `RunDamageFaceOnly` needs `-quit` on its command line (run-oracle.sh passes it).
