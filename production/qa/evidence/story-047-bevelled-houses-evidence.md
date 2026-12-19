# Story 047 — implementation evidence

Updated: 2026-12-19. **In Progress: two final terrain-stack failures remain.** Both owner look gates are approved (walls: "accepted"; complete house: "accepted, continue"). Final paired performance passes; final fit, exact regression confirmation and evidence review remain open. This report does not claim the complete story is implemented. Sign-off is retained in `story-047-bevelled-houses/owner-signoff.md`.

## Baseline

Story 046 is complete and committed as `3476f0f`. The comparison checkout is `C:/Users/Fewnz/.codex/worktrees/story047-baseline/CastleArchitect`, detached at that commit. The same house performance harness is copied to both revisions.

All Unity, Blender and player launches use `tools/run-hidden.ps1`. Retained captures come from the game renderer on a hidden desktop.

## Current checkpoint and pending work

The final cap assets are imported: 20 pieces, largest imported piece 148 triangles, zero importer problems; fitted door 160 triangles. Canonical caps pass 847 checks, closed-shell cap checks pass 120, full coverage/live updates pass 552 and openings pass 400. These targeted results do not override the assembled terrain failures below.

| Latest retained check | Result | Evidence |
|---|---|---|
| House pieces/fitting | 125 PASS | `final-house-validation.log` |
| Inherited wall regression | 2,232 PASS | `final-wall-regression.log` |
| Access | 83 PASS | `final-access-validation.log` |
| Decor with historical timing baseline | 33 PASS | `final-decor-with-baseline.log` |
| Lifecycle | 92 PASS | `final-lifecycle-validation.log` |
| Roof/gable geometry | 92 PASS | `final-roof-gable-validation.log` |
| Legacy roof tests | 46 passed, 0 failed | `final-roof-tests.xml` |
| Assembled terrain stacks | **646 PASS, 2 FAIL** | `final-terrain-stack-validation.log` |

The terrain failures affect five-level houses at terrain unit 0.18, step +1, on both regular and warped grids: the exposed-world-union area/orientation/normal check fails. The earlier 648-check terrain result predates final cap regeneration and is superseded for current acceptance. The initial final decor run failed because its historical baseline argument was missing; the corrected invocation above passes against commit `66a99bd` (12.800 ms versus 12.537 ms, +2.1%). Failed invocations remain retained.

Final paired performance (`performance-before-membership.log` / `performance-after-membership.log`) passes all limits: edit 2.6809/3.2553 ms (1.2143x), stroke100 15.4293/16.8016 ms (1.0890x), draws 286/289 (+3), full rebuild 22.9101/22.8526 ms and triangles 18,420/22,806. Runtime source hashes were unchanged during measurement (`profile-membership-source-before.txt`).

Refreshed native `final-*` captures and matching player logs cover near/far Build/Test, window/door/roof details, front/back colours, narrow/L/T/stepped houses, taller/lower walls, tower and different-height neighbours, damage, broken Review, cutaway and one-level appearance. Four damage-frame vision simulations are also retained. Capture existence is recorded here; complete final visual/log review remains pending.

Remaining work: resolve the two assembled terrain failures; refresh or confirm exact authored-off/non-house fixture parity against `3476f0f` for the final cap snapshot; finish the final screenshot/log matrix review, including authored-off evidence. Rerun affected checks and performance if runtime fixes change the measured source. The sections below retain historical progress and failures; this checkpoint governs current status.

## Verification

Blender generation and Unity import succeeded: 19 pieces, largest 75 triangles, zero importer problems (`house-pieces.log`, `import-slice1.log`). The first compile found a harness-only enumerable API error; it was corrected before the successful import. First-gate approval is recorded; second-gate approval remains pending.

The shared before/after harness uses 16 upper-storey house points inside a four-level 24-point ring with four towers. Medians after warm-up, 10 samples for rebuild/edit and 25 for the warped story-022 100-point stroke. Draw calls count non-empty material submeshes as in previous stories, not GPU-frame instrumentation.

| Measure | Baseline `3476f0f` | Slice 1 | Change |
|---|---:|---:|---:|
| Full rebuild | 25.0472 ms | 25.3568 ms | 1.0124x |
| House one-block edit | 3.1284 ms | 3.3139 ms | 1.0593x; below 1.25x |
| Triangles, including roofs | 18,420 | 22,988 | +4,568 |
| Draw calls | 286 | 287 | +1; below +10 |
| 100-point stroke | 19.7088 ms | 18.7128 ms | 0.9495x; within 10% |

Retained results: `performance-before.log`, `performance-after-slice1.log`. No further runtime changes were made after measurement; subsequent changes were validation and documentation.

| Check | Result | Retained evidence |
|---|---|---|
| Plaster pieces, mixed joins, seams, faults, incremental/full rebuild | 75 PASS | `validation.log` |
| Existing house-roof EditMode suite | 46 passed, 0 failed | `roof-tests.xml` |
| Exact story-046 comparison | Zero differing lines; identical SHA256 | `reference-3476f0f.txt`, `current-reference.txt`, `reference-comparison.log` |
| Inherited wall/tower/detail regression | 2,230 PASS; one older reference failure resolved by focused audit below | `wall-regression.log` |
| Focused historical reference audit | PASS; all 88 changed lines touch house dependencies, 0 outside; unrelated planted hash retained | `historical-reference-audit.log` |
| Compile/import and player build | Exit 0 | `import-slice1.log`, `build-slice1.log` |
| Six final siege-scene captures | Retained and inspected; no player errors found | `01`–`06` PNGs and matching player logs |

The full inherited regression was run before its historical reference oracle was updated; the corrected oracle was then run on its own. The full suite was not rerun after this validation-only correction. Golden files were unchanged. Both older authored-off comparisons still check all 7,735 lines; the updated authored-on comparison preserves every crenel/stair/flare key and removes only actual house-cell dependencies at the same or adjacent level. The strict `3476f0f` comparison independently checks the entire authored-off fixture and authored-on meshes outside house contact influence.

The first roof test invocation used an incorrect namespace filter and executed zero tests. The corrected fully qualified filter executed the 46 tests reported above.

Read-only Unity specialist review found and then rechecked three corrected items: stone courses/end features taper at plaster boundaries, timber uses one merged UInt32 renderer with deterministic order and cutaway filtering, and import always invalidates cached mesh arrays. No remaining source blocker was found by that focused review.

The initial combined cell-solid seam oracle found 6 failures because closed timber boxes have intentional butt contacts. Timber now has its own attachment renderer, like existing wall details. The plaster/stone solid seam oracle remains unchanged. The shared timber piece has isolated closure/winding and planted flipped-face checks; the merged timber hash participates in live/full comparison. The assembled timber is not claimed to be a manifold union. Explicit attachment-contact coverage remains part of slice 4.

Historical native Destroy-in-EditMode warnings remain in editor runs. The 644MB full inherited-run editor log is retained locally at `Logs/story047-wall-regression-editor.log`; `wall-regression-editor-summary.log` preserves its outcome inside evidence. This does not claim a clean editor console.

## First look views

- `01-walls-compact.png`: compact three-storey house, two visible storeys over the wall-walk.
- `02-walls-narrow.png`: narrow footprint.
- `03-walls-l.png`, `04-walls-t.png`: concave footprints and outer corner posts.
- `05-walls-colours.png`: existing colour splits preserved in adjacent house quarters; the complete four-colour evidence matrix remains pending.
- `06-walls-far.png`: gameplay-distance readability.

`draft-compact.png` and `draft-l.png` precede continuous band joins and are retained as development history, not the approval views. First-gate owner sign-off was recorded on 2026-12-18.

## Slice 2 progress

The kit now has 20 pieces. The single canonical window has 148 triangles in frame/shutter/inset subsets; the fitted two-plank door has 160 triangles. `openings-validation.log` now records 334 passing checks for regular and warped 2/3/5-level fixtures, deterministic planning, physical door support, planted unsupported gaps, actual shifted-door-foot rejection, effective linear HDR emission and planted double-conversion detection, unchanged shared torch material, phase flags and place/undo/redo/cut/full-rebuild parity. Restore/load/destruction integration checks remain pending.

`slice2-draft-build.png` and `slice2-draft-test.png` are preliminary views. The compact sample reports 24 facade stretches, seven windows, one door and 16 blank stretches with reasons. Subsequent door-support corrections were made after that draft; the later `slice2-build.png`/`slice2-test.png` capture predates the final support-union and HDR correction and is not final evidence.

The initial brown Test tint was diagnosed as double conversion of already-linear torch emission through `MaterialPropertyBlock.SetColor`. The source now uses `SetVector`, as directed by [Unity 6000.3 HDR documentation](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/materialpropertyblock/setcolor). The corrected native capture `slice2-hdr-test.png` confirms warm glowing panes, with seven windows and one door. A pane-centre pixel changed from RGB (123,50,28) to (205,136,67). This pixel comparison records the observed correction, not a general brightness acceptance test. Final performance remains pending. A closed inset also keeps the canonical piece within its triangle budget.

Grayscale and three deterministic colour-vision simulation views can be reproduced with `simulate-vision.py`; its mathematical transform works in linear sRGB and retains the native source image hash. Draft simulations are provisional, not AC-5 sign-off.

## Slice 2 performance stop

The new harness configures the actual decor look through the runtime API where present, including reservation computation inside timed edits. Fresh true-baseline and slice-two logs are `performance-before-slice2.log` and `performance-after-slice2.log`.

- One-block edit: 2.5084 ms before, 7.9817 ms after (3.182x), exceeding the 1.25x limit.
- Draw calls: 286 before, 289 after (+3), within +10.
- Stroke100: 16.0763 ms before, 17.4921 ms after (1.088x), within 10%.
- Full rebuild: 30.6724 ms before, 27.8584 ms after; triangles: 18,420 before, 23,580 after.

Roof feature work was paused and the owner was notified. The later passing afternoon measurement below clears this stop for the slice-two snapshot. This section retains the failed intermediate measurement; it does not claim that result passed.

Profile `performance-profile-slice2.log` measured edit 7.0401 ms, with opening costs approximately decor 0.26 ms, rule 1.65 ms, roof queries 1.14 ms, geometry 0.35 ms and upload 0.04 ms. The first general optimization caches roof CPU triangles/bounds and removes clipping allocations, uses torch-only reservation computation through the existing decor functions, compacts window subsets once, and avoids scanning empty block levels. `performance-profile-optimized.log` reduced edit time to 5.1622 ms and roof queries to about 0.082 ms, still above the threshold. Additional optimization is in progress; these are intermediate failed checks.

## Afternoon performance verification

The fresh paired control is `performance-baseline-resume.log`: edit 2.6666 ms, stroke100 15.8175 ms, 286 draws. `performance-compact-fit.log` records edit 3.1806 ms (1.193x), stroke100 16.1883 ms (1.023x), 289 draws (+3), 21,492 triangles, and full rebuild 22.4463 ms. All stop thresholds pass for this slice-two snapshot. Runtime source hashes were unchanged throughout the run (`profile-compact-source-before.txt`). Performance must be measured again after roof additions.

Retained improvements include reduced coplanar plaster triangles (largest 25 instead of 75), identical surface/normal/join-boundary preservation, cached roof CPU geometry, shared classification results, actual floor-dependency invalidation, no duplicated timber vertices, skipping unchanged timber inputs, one bounds calculation per upload and a compact immutable upper-storey plaster fit cache. The latter uses the existing fitter at Y=0, keyed by source module and quad/quarter, then translates to each floor; level-zero strokes retain direct fitting.

`wall-regression-current.log` passed all 2,232 checks. `openings-compact-validation.log` passed 400 checks after compact-fit caching; `roof-tests-current.xml` passed all 46 legacy roof tests. The new direct compact-fit oracle first found 16 exact vertex-parity failures (normals and triangles matched), caused by changing floor arithmetic order. The cache now retains the original Y expression while caching fitted XZ and normals. `compact-fit-corrected.log` passes all 107 checks, including original-fitter parity on regular/warped grids, all quarters, every source code and three positive floors, plus planted wrong-floor faults. Roof integration is proceeding. Earlier failed attempts remain in the evidence directory; later passing results do not relabel them.

## Roof slice in progress

The first roof-slice player build succeeds. `roof3-build.png` and `roof3-test.png` were captured and inspected: the existing rim has bevelled edges, the chimney has a small cap, and windows remain dark in Build and warm in Test. `openings-roof3.log` passes all 400 checks. These are intermediate captures, not second-gate approval.

`performance-roof3.log` fails the stop limits: edit 4.0325 ms versus the paired baseline 2.6666 ms (1.512x), stroke100 19.0297 ms versus 15.8175 ms (1.203x). Draw calls remain 289 (+3); triangles are 22,112 and full rebuild is 24.2631 ms. The owner was notified. Roof fitting is being optimized before the complete-house look gate; the earlier slice-two pass does not cover this roof snapshot.

`roof-bevel-validation.log` passes 32 checks across regular and warped compact, L, T and narrow shapes: roof/gable/valley triangle positions remain exact, chimney count/centres/burial/tops are preserved, and generated decoration is nondegenerate with outward faces. A planted roof-surface change is rejected. `roof-tests-roof3.xml` passes all 46 legacy roof tests. A read-only Unity specialist review found no cache lifetime, API, normal-transform or authored-off branch blocker; broader generated seam checks remain for final fit.

Caching exact fitted rim cages and chimney sections reduces edit cost to 3.3505 ms (`performance-roof-cache.log`), but still fails the previous control by a small margin; stroke100 18.2104 ms also fails. Runtime source hashes remained unchanged during that measurement. The refreshed roof control (`performance-baseline-roof3.log`) is edit 2.6696 ms, stroke100 15.4449 ms, rebuild 18.4494 ms, 18,420 triangles and 286 draws. Further optimization is in progress; failed runs are retained.

Exact position/normal indexing of the canonical box and fitted rim removes duplicate and unused vertices without changing triangle order. The follow-up `roof-compact-validation.log` still passes all 32 roof checks, but `performance-roof-compact.log` remains above limits (edit 3.5690 ms, stroke100 18.8515 ms). Source hashes remained unchanged. Cold roof fitting/allocation needs further measurement; no acceptance pass is claimed.

The diagnostic harness now records cold stroke stages outside the timed interval. `performance-roof-stages.log` versus `performance-baseline-stages.log` attributes median stage costs to cells (7.4756 vs 6.7498 ms), access (2.9967 vs 3.0105 ms), roofs (3.2627 vs 2.0518 ms), plus opening decor/rule (0.1673/0.5011 ms). The initial OFF dump used case-sensitive roof-name matching and therefore omitted lowercase `House roof` meshes; the harness now includes them case-insensitively. Both exact dumps must be regenerated before final regression approval.

Removing unused joined-end vertices before rim fitting preserves the 32-check roof oracle (`roof-sections-validation.log`), but `performance-roof-sections.log` still fails (edit 3.7795 ms, stroke100 18.1065 ms, source hashes unchanged). No second look gate has been requested yet.

`indexed-house-validation.log` passes 125 checks, including exact raw-FBX expanded triangle/normal streams. The plaster FBXs were already indexed, so the redundant runtime indexing attempt was removed. Actual-pose opening reuse passes 400 checks (`openings-pose-validation.log`). The first stronger chimney planted-fault run caught an inadequate validator; `roof-strong-corrected.log` now passes 64 checks and rejects shifted/missing chimneys, missing rim geometry and a reversed rim triangle.

`performance-roof-pose.log` remains above limits (edit 3.6614 ms, stroke100 18.5252 ms, runtime source hashes unchanged). Cold median roof stages are rim 0.8292 ms, chimney 0.4968 ms and upload 0.5146 ms; complete roof stage is 3.0530 ms. Further measured optimization is required; geometry validation passes do not override the performance stop.

Dense component scratch, bounded physical opening-pose reuse, two-hit rim cache retention and cheaper cached appends pass all 400 opening checks (`openings-dense-validation.log`). `performance-roof-dense.log` improves stroke100 to 17.3354 ms (1.0966x against the latest stage control, but over the earlier faster control); edit 3.5290 ms still fails. Roof cold stage falls to 2.6207 ms. Source hashes were unchanged. This is progress toward a complete-house pass, not final AC-12 sign-off.

Removing Unity mesh readbacks from roof occlusion and hoisting exact fitting constants retains all 64 roof checks (`roof-upload-validation.log`). The fresh paired logs `performance-baseline-upload.log` / `performance-roof-upload.log` record edit 2.7024 / 3.9292 ms and stroke100 15.5540 / 17.1807 ms, still failing both limits. Runtime hashes were unchanged; unchanged opening-batch reuse is the next optimization.

The corrected exact regression dump now includes roofs: `reference-roofs-3476f0f.txt` and `current-roofs-reference.txt` have zero differing lines and identical SHA-256 `25623EE6339434D260E39435CD74EAEC334B6AF9952F78B97976C5E96D0D74EA`. This proves authored-off fixture geometry (including both roof meshes) and authored-on geometry away from houses still match story 046 for this snapshot.

## Second visual gate presented

The opening batch snapshot passes edit 3.1616 / 2.5816 ms (1.225x), but stroke100 17.1814 / 15.4173 ms (1.114x) fails (`performance-roof-batch.log`, `performance-baseline-batch.log`). The later exact physical coverage guard passes all 400 opening checks (`openings-covered-validation.log`), but `performance-roof-covered.log` still fails edit 3.2734 ms and stroke100 17.2528 ms. Runtime hashes were unchanged. Performance stays open; neither the look gate nor a passing geometry check waives it.

The saved siege player was rebuilt successfully from the coverage-guard snapshot and the key captures refreshed. `stamp-complete-look.txt` records the source/assets. Inspected native captures: `complete-build-near.png`, `complete-test-near.png`, `complete-build-far.png`, `complete-test-far.png`, `complete-door-stairs.png`, `complete-door-close.png` and `complete-one-level.png`. The refreshed door/stair, Test-near and one-level images were presented to the owner, who approved the complete-house look with "accepted, continue". No player errors were found in their logs. Slice 4 is authorized; performance and fit are not waived.

The one-level house deliberately shows only the roof within its wall ring. The complete kit remains 20 pieces, window 148 triangles and fitted door 160 triangles. Chimney cap tuning is 0.05 units high and 1.25 times shaft width within the original total chimney top. Final border/terrain/tower-return coverage, sharp plaster caps, generated concave seams, damage/lifecycle checks and the exhaustive screenshot matrix remain open.

## Final fit progress

Both look gates are approved. The first coverage milestone replaces House border and terrain-step sheets with a rotated side-only canonical plaster piece through the original `AppendModule` fitter. `fit-border-step-validation.log` passes 501 assertions across regular/warped cells, terrain offsets -2 through +2 and 2/3/5-level stacks. The oracle checks physical sheet area/endpoints/heights/winding, actual emitted authored/procedural provenance and planted procedural, missing and degenerate faults. The first compile found a missing namespace import in the new validator, corrected before the passing run. Tower-neck/cap dispatches are now visible to the audit and remain open.

`lifecycle-validation.log` passes 92 checks: recolour, removal, undo/redo, snapshot and production JSON load, cutaway, actual director phase callbacks, Test/Review/Build emission, upper-house destruction, torn-edge preservation and independent pre-damage replay/full cut rebuild. Its explicit limits are retained: the inactive editor fixture does not run scene initialisation, StartWave/spawning or DecorView registration. Native scene evidence must cover those paths. Ruined roofs depend on pre-damage history by story 022; their oracle replays real HealthModel damage independently rather than treating a newly bound ruined castle as a valid reference.

The audit also identified plaster gables generated in the roof view; those are visible House walls and require authored provenance. Tower returns, gables, horizontal cap bevels and complete native damage/contrast evidence remain in progress.

Authored gables now use the side piece through the shared fitter. `roof-gable-validation.log` passes 92 checks: roof/valley triangle streams stay exact, plaster gables preserve physical coverage/area/winding, and actual gable provenance plus planted fallback/missing-face faults are checked. `fit-neck-validation.log` passes 1,080 checks across 216 regular/warped neck cases, all tower rotations, 2/3/5-level positions and fractional ground shifts; it verifies surface coverage, area, outward winding/normals, zero procedural dispatches and planted faults. `fit-border-step-current.log` remains 501 PASS after neck/gable integration. Full assembled terrain occupancy and cap bevels remain open.

The saved siege player builds successfully (`Logs/story047-fit-native-build.log`). Native captures inspected: `fit-damage-test.png` (real Chip/Crack health tiers with warm windows), `fit-broken-review.png` (real upper-house HealthModel destruction, torn roof and dark panes after the actual end-wave path), `fit-stepped.png`, `fit-taller-wall.png`, `fit-lower-wall.png`, `fit-tower.png`, `fit-neighbour-height.png`, `fit-cutaway.png`, `fit-colours.png` and `fit-narrow.png`. Fixture logs confirm intended Wall/Tower classifications and actual Review state. Destruction is directly staged health damage, not a simulated walker strike; the report counter consequently is not evidence of walker-reported losses. No player errors were found.

Grayscale and protan/deutan/tritan simulations of `fit-damage-test.png` were inspected. The keep remains separated in light value and silhouette, roof damage clusters remain readable in relief, and the distant enemies retain dark/blue silhouettes against the terrain. This is a fixed native-frame review, not a general accessibility certification. Source SHA-256: `b12b00293e7e0f2353955a0e602119dd7b56d55d020d1dc0c62879518e8d986d`; regenerate with the retained `simulate-vision.py`. Final captures will be refreshed if remaining fit changes affect these views.

`wall-fit-regression.log` passes all 2,232 inherited checks after authored neck/gable and physical terrain integration. `lifecycle-terrain-validation.log` remains 92 PASS. `fit-terrain-stack-validation.log` passes 648 checks across 108 assembled stacks: regular/warped, 2/3/5 levels, terrain units 0.18/0.36/0.5 and ±1/2/3 steps. The independent oracle subtracts actual world-column intervals and checks exposed area, containment, outward normals/winding, zero procedural dispatches and missing/doubled/fallback faults. This closes the earlier per-level oracle gap for those fixtures.

The cap-generator source proof is retained in `cap-generator-source-proof.log`: the opt-in wall-core sampling change preserves all 220 existing wall outputs when disabled; all 18 proposed house sources pass canonical closure, maximum 106 raw triangles. Assets are not yet regenerated. Runtime selector variants and matching border/terrain cap profiles remain in progress and unverified.

On 2026-12-19, `full-coverage-initial.log` passed all 552 checks against the pre-regeneration cap snapshot. Actual complete-view emitted provenance reports zero procedural House surfaces outside the cut-cap exception for regular/warped 2/3/5-level narrow/compact/L/T houses, borders, courtyards, overhangs, mixed heights, wall/tower neighbours and fractional terrain. Live place/remove/undo/redo/cut/uncut on terrain matches fresh views physically and in facade planning. Planted procedural, missing-range and zero-audit faults are rejected. This proves provenance and update behavior; the new cap bevel assets still require their own physical seam validation.

Cap assets are now regenerated (`house-caps-generation-hashes.log`): 20 pieces, largest plaster 106 triangles, window 148. Unity import reports 20 pieces, largest 148 and zero problems (`import-caps-editor.log`). `caps-canonical-validation.log` passes 847 checks, including all 220 selected variants, endpoint/feature/corner profiles, closure, normals, exact position/normal indexing, source cache invalidation and planted faults. The first validator launches were not verified because a new `.meta` GUID had 33 characters; it was corrected to a unique valid GUID before the passing run.

`bevel-setting-proof.log` compares deterministic postmodifier geometry hashes for --bevel 0.05 and 0.04: 18 pieces change; only the two flat cap-only pieces stay unchanged. Both generator runs exit 0. The comparison output is isolated in `.scratch/story047-bevel-004`; the production assets retain 0.05.

The first new closed-border-prism world oracle fails 12 of 80 checks (`caps-border-validation.log`), while missing/doubled/reversed fault proofs pass. These are real cap/side seam failures on overhang and warped cases, and are being corrected; canonical closure alone does not close AC-2. No final performance pass is claimed yet.

## Final cap and performance snapshot

The cap seam failures above were corrected by matching canonical subdivisions on both half-pieces and side/cap owners, snapping clipping intersections to the same planes and removing precision slivers at the generator's 1e-6 canonical welding scale. `caps-border-precision-validation.log` passes all 120 closed-shell checks, including regular/warped ground/overhang, full-cell cap-only sources and exposed fractional terrain, with missing/doubled/reversed face faults. `full-coverage-caps.log` passes all 552 complete-view provenance/live-update checks. `final-house-validation.log` passes all 125 piece, source, fitter and sample-seam checks. Fractional virtual slabs retain the existing fitter's proportional Y scaling; a 0.18 slab uses a 0.025 vertical bevel from the canonical 0.05 source. Topology is verified; no second fitting system was added.

After replacing redundant solid-set construction with existing castle membership queries and reusing invalidation scratch sets, `openings-membership-validation.log` passes all 400 checks. Fresh paired `performance-before-membership.log` / `performance-after-membership.log` passes every stop threshold: edit 2.6809 / 3.2553 ms (1.2143x), stroke100 15.4293 / 16.8016 ms (1.0890x), draws 286 / 289 (+3). Rebuild 22.9101 / 22.8526 ms; triangles 18,420 / 22,806. Runtime source hashes were unchanged during measurement (`profile-membership-source-before.txt`). Earlier failures remain retained; the current pass does not relabel them. Final inherited regressions and refreshed captures are in progress.

## Approved wall choices

- Eighteen plaster half variants and one shared timber box keep the kit at 19 pieces. One slot remains below the owner's 20-piece cap for a combined opening piece.
- Posts use 0.07 width and 0.02 rise; bands use 0.05 height and 0.02 rise. Timber bevel distances clamp to a quarter of the narrowest footprint when the full authored bevel cannot fit.
- Bands flatten their end bevel rings onto their caps so consecutive segments meet continuously; no epsilon gaps or offsets were introduced to bypass seam checks.
- Plaster selection and fitting reuse the existing wall code. Stone and plaster select feature continuations separately against the same solid occupancy.

Current shape caveat: plaster has a 0.05 corner bevel that tapers at storey ends; horizontal cap edges remain sharp. Border and terrain-step closures still use procedural faces. These are unfinished story requirements, not accepted deviations.

Diagonal shadow artefacts were visible just below the legacy roof rim at the first gate and are not claimed fixed by the wall approval. Openings and roof geometry have since been implemented; roof performance, siege damage and the remaining fit/evidence matrix are pending. The art bible house sheet records the approved walls. No commit was made; unrelated owner changes were preserved.
