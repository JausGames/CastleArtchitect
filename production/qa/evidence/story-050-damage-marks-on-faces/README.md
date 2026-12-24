# Story 050 slice 1: face finder and oracle, old placement (no visual change)

Run with `bash run-oracle.sh fixtures seed5 seed7 seed11` (one Unity call per board through tools/run-hidden.ps1; seeds twice, A and B).

- `compile.log`, `compile.exit`: the compile check (`commands.smoke`, with the editor path of this PC). Exit 0, no `error CS`.
- `oracle-fixtures.log`: the oracle on the regular and warped fixtures on today's placement, two runs in one call (count compared).
- `oracle-seed5-old-placement-A.log` / `-B.log` (and seed7, seed11): the oracle on a generated board, two separate calls; the `COUNT` lines of A and B must be equal.
- `*.progress`: time per 20 blocks (draw, finder and oracle seconds).
- `*-unity.log`: the Unity editor log of each call. Its "Destroy may not be called from edit mode" lines come from the existing `DualCastleView.OnDestroy` when the editor check releases a view (`WallSeamValidation.Release`), not from this story.
