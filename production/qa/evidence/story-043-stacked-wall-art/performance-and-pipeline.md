# Story 043: performance and pipeline figures (2026-12-14)

## AC-10: 24-point ring, 3 blocks high

Medians of 10 runs, Unity editor in batch mode, regular 11x11 grid. Source: `validation.log` and the run before it.

| | Authored walls off | Authored walls on |
|---|---|---|
| Full rebuild | 7.36 ms (later run 6.46) | 15.96 ms (later run 14.99) |
| One block placed | 1.57 ms (later run 1.46) | 4.02 ms (later run 3.86) |
| Triangles | 972 | 8,788 |
| Draw calls (sub-meshes, upper bound) | 145 | 145 |

The one-block edit is 2.56 times slower (later run 2.64), over the story's limit of 2. **Accepted by the owner, 2026-12-14.**
Not measured: the built player, larger castles, frame time.

## AC-4: pieces

- 220 pieces (110 top, 110 bottom), limit 224. Import: 220 of 220 filled, 0 missing or invalid, at most 102 triangles each.
- Regenerated outside the project with `--bevel 0.06`: 216 pieces changed, including all 120 that have a bevel.
- Regenerated with `--course-depth 0.02`: 216 pieces changed, including every piece that has a groove.
