# Story 046 — implementation evidence

Updated: 2026-12-17. Both owner look gates approved; see `story-046-bevelled-gates/owner-signoff.md`. This is implementation evidence; story closure remains the separate `/story-done` step.

## Result

Authored gatehouses and plain gates use five Blender-generated pieces, a round feature-preserving fit, matching wall courses and reused bevelled crenels. Gatehouses have a half-raised portcullis in Build and a lowered portcullis in Test/Review. Test freezes gateway eligibility; Review edits and loading remain live. Gates under upper blocks omit their own crenels. Narrow gateway damage is drawn on clipped actual stone/ring facets when no flat pier surface remains.

## Verification

| Check | Retained evidence | Result |
|---|---|---|
| Gate matrix, topology/faults, phase/live updates, generated extrema, save parsing, real breach, bridge clearance, surface scars | `story-046-bevelled-gates/validation.log` | 690 PASS |
| Full wall/tower regression | `wall-regression.log` | 2,231 PASS |
| Inherited door/plinth/notch/band/soot/firing fit fault proofs | `fit-fault-validation.log` | 223 PASS |
| Access regression | `access-validation.log` | PASS |
| Decor regression | `decor-validation.log` | PASS; historical 12.537 ms baseline |
| Exact commit 19f4e26 comparison | `reference-19f4e26.txt`, `current-reference.txt` | Zero differences: entire authored-off fixture and authored-on fixture away from gateways |
| Pipeline and parameter changes | `gate-pieces.log`, `import-look2.log`, `parameter-proof.log` | Five pieces; largest 236 triangles; zero import problems |
| Player compile/build and native screenshots | `build-final.log`, PNGs below | Exit 0; inspected retained captures |
| Unity specialist review | Runtime, bridge/cache and surface-scar review reports in chat | No remaining blocking finding |

The actual generated SiegePreview board (seed 173, radius 5) was scanned over 2,416 candidate topology chords. The narrowest and widest rule-valid tested openings are 0.345930 and 0.635441 units. Synthetic regular/warped stress boards additionally cover straight and angled plain gates, immediate/setback towers, one/three-high walls, upper blocks, terrain steps and border cases.

The save test uses production WriteCastleJson/ReadCastleJson, validates the board and round trip, then restores it. It does not test disk-store I/O. Real HealthModel damage drives gatehouse breach and its destruction event; live geometry is compared with a full rebuild preserving the original wave-start gateway eligibility.

Planted faults cover malformed/missing pieces, detached contacts, missing caps/above-cut geometry, stale signatures, misplaced damage, detached surface scars, invalid save data and embedded bridge hinges. Existing attachment/contact predicates are shared with their inherited fit fault proofs. Exhaustive neighbour-side ordering and all possible maps are not claimed.

The legacy EditMode regression emits pre-existing native Destroy warnings during teardown. Retained PASS/FAIL logs and thrown failures determine the check result; these warnings are not presented as clean console output.

## Pipeline

One command:

```text
blender -b -P tools/asset-pipeline/blender/gate_pieces.py -- --out Assets/Art/Buildings/Gate
```

Block 236 triangles, ring 232, door 156, bands 88 and repeated bar 44. Plain gate 712/800; maximum complete gatehouse 1,020/1,200, excluding crenels. Five pieces is below the limit of fifteen.

Repeat generation preserves canonical geometry hashes. Stone bevel changes the block; feature bevel changes door, bands and bar; ring settings change the ring. FBX timestamp metadata is excluded from deterministic geometry comparisons.

## Performance

True baseline: detached commit `19f4e26` in `C:/Users/Fewnz/.codex/worktrees/story046-baseline/CastleArchitect`. Identical cross-compatible harness on both revisions: a 24-position, four-level ring with four towers, one gatehouse and one plain gate. Ten measured runs after warm-up; medians. Draw calls count non-empty submeshes, an upper bound rather than GPU-frame instrumentation.

See `performance-before.log`, `performance-after.log` and `performance.md` for final figures. The edit ratio is below 1.25x and draw calls decrease from 228 to 224, meeting both stop thresholds.

## Acceptance evidence

| Criterion | Evidence |
|---|---|
| AC-1 coverage | Every matrix sample reports zero procedural leftovers; missing gateway fault is detected |
| AC-2 seams/fit | Canonical closed topology and malformed-face faults; actual neighbour contact and octagon intersection checks, regular/warped and actual width extremes |
| AC-3 crenels | Adjacent wall crenels suppressed; gate cap and no gate crenels beneath upper block/cut |
| AC-4 portcullis | Raised/lowered bounds and roof limits; Review/Build transitions, production JSON load and restored state |
| AC-5 siege | Frozen Test eligibility; real gatehouse destruction event and no floating gateway geometry; shot 19 |
| AC-6 attachments | Inherited fit proofs, rotated damage checks, actual surface scars, bridge both-side/skew clearance; retained siege-scene views |
| AC-7 pipeline | One generator, parameter proofs, importer and budgets above |
| AC-8 live updates | Place/undo/redo/restore/load, Test/Review, real breach and cutaway compared with full rebuild |
| AC-9 regression | Exact baseline hashes, full wall/access/decor/gatehouse suites and fault proofs |
| AC-10 feel | Both owner look gates approved in chat on 2026-12-16 |
| AC-11 performance | Identical before/after harness and retained timing/geometry counts |
| AC-12 screenshots | SiegePreview player captures below, launched on hidden desktop |

## Retained views

All paths below are under `production/qa/evidence/story-046-bevelled-gates/`.

- `03-gatehouse-build.png`, `04-gatehouse-test.png`: front, raised/lowered portcullis.
- `07-gatehouse-build-close.png`, `08-gatehouse-test-close.png`: ring/bar detail.
- `05-plain-gate-straight.png`, `06-plain-gate-angle.png`: plain gates.
- `09-paint-1.png` through `11-paint-3.png`: the disclosed appearance of arches while building.
- `12-inside.png`, `13-far.png`: interior and distance.
- `14-wall-over.png`: upper wall over the passage.
- `15-bridge-down.png`, `16-bridge-up.png`: bridge poses; raised attachment clears the projecting block/ring.
- `17-damaged.png`, `18-angle-damaged.png`, `22-damaged-close.png`: damage, including visible surface-fitted narrow-ring scars.
- `19-broken-review.png`: real Review breach and rubble; no floating arch, ring, door or bars.
- `20-cutaway.png`: flat cap and suppressed crenels.
- `21-authored-off.png`: legacy rendering.

## Implementation choices

- Closed stone block plus separate ring rather than the proposed half-front/vault/top split. Five total pieces meet the budgets with feature-plane/radial fitting.
- Existing wall crenels reused; even counts leave the banner centre clear.
- Instantaneous portcullis motion; 3–5 uprights and two crossbars, 0.05-square section; Build leaves the lower 55% clear.
- Authored timber moved forward behind the portcullis for gameplay-camera visibility; legacy depth unchanged.
- Authored immediate-tower piers reach the actual chord/octagon entry with 0.05 penetration.
- Only a raised authored bridge's attachment translates outward to clear the projecting stone/ring and deck bands; cache tracks attachment changes during Review edits. Deck appearance and lowered/fallback placement are preserved.
- Gateway surface damage uses fitted pier patches, or actual-facet ring scars where a flat pier is too narrow. Damaged gateways omit generic cardinal shards/chunks; breached gateways retain rubble.
- Tower damage uses actual authored gateway containment to select an exposed free side.

No commit was made. Owner edits outside this story were preserved.
