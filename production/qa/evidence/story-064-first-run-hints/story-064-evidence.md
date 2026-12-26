# Story 064 evidence: first-run hints (2026-12-24)

All runs: Builds/SiegePreview (`SiegePreviewBuild.BuildPreviewPlayer`), 1920x1080 windowed, hidden desktop through
tools/run-hidden.ps1, board `--seed 173`, a scratch `--settings-folder` (the player's settings.json is never touched).
Each capture: `--hint <id> --ui-scale <100|150> --ui-gallery-scale <100|150> --screenshot <png> --after 300`, plus the state
arguments below. `--hint` shows one hint, ignoring its trigger, seen flag and the setting, and writes nothing. Log lines
(`[hints] shown`, `EVIDENCE hint`: tile, target, overlaps with the help panel, stats panel, column, rewards list and between-waves
panel): `check-log.txt`.

## AC-6 Screenshots, each hint that can fire today, 100 % and 150 %

| Hint | State arguments | Target | Files |
|---|---|---|---|
| paint | none (Build) | none | `paint-100.png`, `paint-150.png` |
| erase-view | none | none | `erase-view-100.png`, `erase-view-150.png` |
| credits | `--mode siege --credits-demo price` (price in the hover note) | help panel (credits line) | `credits-100.png`, `credits-150.png` |
| test | none | Test button | `test-100.png`, `test-150.png` |
| watch | `--siege-phase test` | none | `watch-100.png`, `watch-150.png` |
| reward | `--mode siege --rewards-demo picker` | reward picker, tile below it | `reward-100.png`, `reward-150.png` |
| mend | `--mode siege --rewards-demo list` (Review, picker hidden, one damaged block) | between-waves panel | `mend-100.png`, `mend-150.png` |
| after | `--mode sandbox --siege-demo damage-review` | Continue + Restore | `after-100.png`, `after-150.png` |
| unit-ram | none (stands for the seven unit hints: same tile, the unit's letter stamp and legend line) | none | `unit-ram-100.png`, `unit-ram-150.png` |

Not captured: `boss` (needs story 084's preview) and `setup` (needs story 078's attack panel). Their triggers never fire today.

## AC-4 Wedges and on-screen

Every `EVIDENCE hint` line reports `overlaps none`, at 100 % and 150 %. Wedges seen pointing at their targets: credits (up-left
to the help panel), test (up-right to the Test button), reward (up to the picker), mend (up-right to the between-waves panel),
after (up-right to Continue / Restore). Tile at 100 %: 520 wide, bottom edge 96 px above the screen's (spec); at 150 %: 780 wide,
144 px. The reward tile at 150 % sits lower (bottom at 1056) to stay under the picker.

## Blocked hints

`--between-waves-demo repair` ends in Review with the picker up: the mend hint is held back (only `reward` shows over the picker),
logged as `tile none (blocked, or no room)`. The first capture run logged the tile of an earlier Build frame here; fixed in
`HintDirector.OnGUI` before the mend captures were taken again.

## Tests (AC-3)

EditMode, `HintQueueTests` (36): order, one at a time, mode filter, seen flags, trigger no longer true, unit hints after mode
hints, hints off, Hide all, blocked, picker rule, forced `--hint`, launch rule, tile placement at 100 % and 150 %. Full suite
763/763 passed, re-run on the final code (`editmode.xml`).

## Not shown by a still

- AC-5 Reduce motion snap: the tile uses `ClayUi.SlideIn`, which snaps under Reduce motion (story 058); not captured.
- AC-1 "once": seen flags are covered by tests; no natural-flow run (`--hints`) was recorded.
- Builds: 16 of the 18 images come from the build before the stale-evidence fix; that fix changes no drawing.

## Reward hint shortened (owner, 2026-12-26)

The owner chose to shorten the reward hint so it fits under tall reward cards at 150 %: "Pick one reward. Rerolling costs
credits." (was "Pick one reward. Most last the whole run. Rerolling costs credits."). `reward-100.png` and `reward-150.png` were
taken again on the new build: at 150 % the tile is 138 px tall (was 168), bottom at 1026, under the picker, no overlap. The
spec's draft line in `design/ux/front-end-screens.md` is unchanged (wording is the writer's). EditMode 763/763 re-run.
