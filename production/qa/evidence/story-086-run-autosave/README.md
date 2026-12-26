# Story 086 evidence: Run autosave

Captured 2026-12-24, and again 2026-12-26 after merging main (061 title screen, 083 fix round), from the Siege preview player (`SiegePreviewBuild.BuildPreviewPlayer`), each launch through
`tools/run-hidden.ps1` on a hidden desktop at 1600×900: `--run-save-file <scratch>/siege-run.json --best-score-file
<scratch>/siege-best.json --screenshot <png> --after 150`, so the player's own save and best score were never touched.
Every launch is one step of one run on board 173; the screenshot quits the player, which is the "quit" being tested.
`run-log.txt` has each launch's autosave, continue and `EVIDENCE autosave` state lines, and the save's key fields after it.
`stamp.txt` hashes the files this story changed. `sample-review-save.json` is the save written after step 1.

| Step | Launch | What it shows | Criterion |
|---|---|---|---|
| `01-review-before-quit.png` | `--mode siege --seed 173 --rewards-demo reroll` | Wave 1 survived (one tower damaged), offer 1 rerolled twice: Sharper arrows · Strong gatehouses · Tax collectors, Reroll 30, credits 208, "Wave 2 is next". Log: saves at wave start, wave end, each reroll, and on quit | AC-1 |
| `02-continue-review.png` | `--continue` | The same screen: same cards, Reroll 30, credits 208, 1 damaged, Repair all 9. Survived 1, wave 2 next: the wave is not played again | AC-1 (Review, before the pick) |
| `03-review-after-pick.png` | `--continue --autosave-demo pick` | Resumed with the same offer, then Sharper arrows picked: saved at once ("reward picked") | AC-1 |
| `04-build-after-continue.png` | `--continue --autosave-demo build` | Resumed in Review with the reward held and no picker (picked offers do not lock Continue again); Continue, a tower bought for 18 (credits 190, 1 unfaced block); quit saves Build | AC-1 (Review after the pick, then Build) |
| `05-mid-wave.png` | `--continue --autosave-demo wave` | Resumed in Build with the bought tower; wave 2 started (saved at its start) and running when quit. No save on a mid-wave quit | AC-2 |
| `06-continue-after-midwave-quit.png` | `--continue` | Build, wave 2 next, credits 190, 6 towers, the bought tower still unfaced (refundable: the wave never happened), Sharper arrows held | AC-2 |
| `07-run-over.png` | `--continue --autosave-demo lose` | Wave 2 started and the keep broken: "The keep has fallen", 1 wave survived, New best. Log: "Run save deleted", save exists False, best file `{"best_waves":1}` | AC-3 |
| `08-continue-no-save.png` | `--continue` | No save left: "Continue: there is no saved run.", a fresh run (credits 250, wave 1), best still 1 | AC-3 |
| `09-continue-older-format.png` | `--continue` with step 1's save at `format_version` 0 | Refused: "This run was saved by an older version of the game and cannot be continued." A fresh run; the old file is left as it was (not overwritten, nothing loaded) | AC-4 |
| `10-title-shows-continue.png` | `--front-end title` with step 1's save | The title (story 061) reads the run save: "Continue run · wave 2" is the primary, Enter | AC-1 |
| `11-title-continue-resumes.png` | `--front-end title --title-press Continue` | Continue on the title reloads the board and puts the run back: Review, wave 2 next, the same three cards after 2 rerolls, Reroll 30, 1 damaged | AC-1 |
| `12-title-new-run-asks.png` | `--front-end title --title-press NewSiege` with the save | New Siege run over the save asks first: "Start a new run? Your run at wave 2 will be lost." Start deletes the save (`DiscardSavedRun`) | AC-1 |
| `run-log.txt`, 13-title-check-no-save | `--front-end-check title` with no save (the check quits before a screenshot) | 061's own Title check still passes with the real save query: no Continue without a save | — |
| `editmode.xml` | — | The whole EditMode suite after the merge, 884 passed (842 from main plus these); `RunAutosaveTests` has 42 cases: every field round-trips, offers replay their rerolls, refunds, waves left, undo, wave-start saves, and refusals of other formats, other boards and out-of-range values | AC-5, AC-1 to AC-4 |

## Not saved, on purpose or for later

- The Review report of the last wave (walkers killed, keep hit from): a run resumed in Build shows no "Last wave" block (06);
  one resumed in Review shows "No breach · 0 pieces lost" whatever the wave did. Not in the story's field list.
- A fallen drawbridge saved in Review comes back raised (it is raised on Continue anyway).
- The undo history: a resumed run starts with none, so the load itself cannot be undone.
- The generator's random state: story 084 does not exist yet; the preset wave is fully decided by the wave number.
- Not run live: pressing Start on the New Siege run confirm (no launch argument accepts it). `DiscardSavedRun` is the same store delete the run-over path uses, seen working in step 07.
