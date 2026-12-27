# Story 086 evidence: Run autosave

Captured 2026-12-24, again 2026-12-26 after merging main (061 title screen, 083 fix round), and steps 14 to 19 (AC-6) on 2026-12-27, from the Siege preview player (`SiegePreviewBuild.BuildPreviewPlayer`), each launch through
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
| `14-title-broken-save.png` | `--front-end title` with a truncated save (the step 1 save cut at half its length) | The title shows its error state: the Refused X and "Your saved run could not be read.", New Siege run the primary. Log: "Run save set aside (The saved run is damaged and cannot be read.): …/ac6/siege-run.unreadable-20261227-231347.json"; the folder then holds only that file, byte for byte the truncated save | AC-6 |
| `15-title-after-set-aside.png` | `--front-end title` again | No error line and no Continue: the broken save is set aside, so the title reads "no autosave". The set-aside file is still there | AC-6 |
| `16-title-new-run-over-broken.png` | `--front-end title --title-press NewSiege` with a corrupted save (6 bytes in the middle overwritten, some not text) | Set aside as the title read it, then New Siege run starts at once with no "run lost" confirm: a fresh run, credits 250, wave 1 next. Two dated files in the folder, each byte for byte its broken save | AC-6 |
| `17-continue-broken.png` | `--continue` with the corrupted save | Set aside, then "Continue: The saved run is damaged and cannot be read." and a fresh run (credits 250, wave 1, resumed False) | AC-6 |
| `18-seed-run-over-broken.png` | `--mode siege --seed 173 --siege-phase test` with the truncated save (a run started without the title) | The run's first autosave, at wave 1's start, sets the broken save aside, then writes a clean save (Build, wave 1, credits 250) | AC-6 |
| `19-continue-clean-save.png` | `--continue` | Step 18's new save continues: "Run continued: Build, wave 1 … credits 250", resumed True | AC-6 |
| `run-log.txt`, 13-title-check-no-save | `--front-end-check title` with no save (the check quits before a screenshot) | 061's own Title check still passes with the real save query: no Continue without a save | — |
| `editmode.xml` | — | The whole EditMode suite, 894 passed (842 from main plus these); `RunAutosaveTests` has 52 cases: every field round-trips, offers replay their rerolls, refunds, waves left, undo, wave-start saves, refusals of other formats, other boards and out-of-range values, and (AC-6) truncated and corrupted saves set aside unchanged in memory and on disk (a second in the same second gets `-2`), an older-format save left untouched, the title told Unreadable once then None, and a new run's first save clean beside the kept broken one. With the set-aside switched off, the 7 broken-save cases failed (filtered run, 45 of 52 passed) | AC-5, AC-1 to AC-4, AC-6 |

## Not saved, on purpose or for later

- The Review report of the last wave (walkers killed, keep hit from): a run resumed in Build shows no "Last wave" block (06);
  one resumed in Review shows "No breach · 0 pieces lost" whatever the wave did. Not in the story's field list.
- A fallen drawbridge saved in Review comes back raised (it is raised on Continue anyway).
- The undo history: a resumed run starts with none, so the load itself cannot be undone.
- The generator's random state: story 084 does not exist yet; the preset wave is fully decided by the wave number.
- AC-6 scope: a save is set aside when it cannot be parsed, is empty, too large, not a Siege run save, or cannot be read from disk, wherever it is first met (the title, Continue or `--continue`, New Siege run, a run's first autosave). A save that parses but fails its checks on load (a field out of range, another board) is set aside when Continue refuses it. An older- or newer-format save is refused and left where it is (owner's choice, AC-4), so the title keeps showing it as unreadable. If the rename itself fails, the save stays in place: a run's first autosave then skips writing rather than replace it, except after a load refusal, where the next autosave would write over it (logged).
- Not run live: pressing Start on the New Siege run confirm (no launch argument accepts it). `DiscardSavedRun` is the same store delete the run-over path uses, seen working in step 07.
