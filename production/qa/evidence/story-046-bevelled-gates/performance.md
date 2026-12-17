# Story 046 final performance

Identical cross-compatible `WallSeamValidation.MeasureGatesOnly` harness runs at commit `19f4e26` and in the completed implementation. Fixture: 24-position, four-level ring, four towers, one gatehouse and one plain gate. Ten measured runs after warm-up; medians. Original raw logs are `performance-before.log` and `performance-after.log`.

| Metric | Story 045 | Story 046 |
|---|---:|---:|
| Full rebuild | 18.6758 ms | 19.7875 ms |
| One-block edit, state and view | 3.8742 ms | 4.1058 ms |
| View portion of edit | 3.5036 ms | 3.7263 ms |
| Triangles | 20,798 | 22,372 |
| Counted draw calls | 228 | 224 |

Edit ratio: 1.060x, below the 1.25x stop threshold. Counted draw calls decrease by four across two gates, below the allowed increase of five per gate. Full rebuild rises by 6.0%; the story specifies recording it without a separate stop limit.

Draw calls count non-empty mesh submeshes and are an upper bound, not a GPU-frame capture. Both revisions use the same definition and include gateway meshes. The old plain gate is a ground strip in the cell mesh; the new plain gate has its own authored mesh.

The baseline checkout remains at `C:/Users/Fewnz/.codex/worktrees/story046-baseline/CastleArchitect`, detached at `19f4e26`. Current and reference geometry dumps match exactly for the full authored-off fixture and authored-on geometry away from gates.
