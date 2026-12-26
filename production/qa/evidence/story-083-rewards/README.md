# Story 083 evidence: Rewards, pick 1 of 3

Captured 2026-12-24 from the Siege preview player (`SiegePreviewBuild.BuildPreviewPlayer`), launched through
`tools/run-hidden.ps1` on a hidden desktop: `--mode siege --seed 173 --rewards-demo <mode> --screenshot <png> --after 90`.
The log lines of each run are in `run-log.txt`. `stamp.txt` hashes the files this story changed.

| Image | What it shows | Criterion |
|---|---|---|
| `01-picker.png` | 1600×900, 100 %. Wave 1 survived: three cards (Mud on the road · 1 WAVE, Splash · ATTACK, Tax collectors · ECONOMY), Reroll at 10 credits, "Look at the castle"; the phase panel reads "Pick a reward first" (disabled) | AC-6, AC-3 |
| `02-reroll.png` | The same offer after two rerolls: credits 238 → 228 → 208, the button now asks 30 (10, then +10 each); none of the cards shown before | AC-3, AC-2 |
| `03-active-list.png` | Picker hidden: "Rewards (4)" bottom-left with stacks and durations (Sharper arrows ×3 run … Royal masons 1 wave left); the phase panel's primary is "Choose reward"; Repair all costs 5 instead of 9 (Master masons, half-price repairs) | AC-6, AC-1 |
| `04-`, `05-offers-seed173-*.png` | Two separate runs on seed 173 logging offers 1–4 and their rerolls: the lines are identical (run-log.txt) | AC-4 |
| `07-picker-1080p-scale150.png` | 1920×1080 at UI scale 150 % (UX AC 7): the cards shrink to fit between the Build panel and the right column | AC-6 |
| `07-list-1080p-scale150.png` | The rewards list at 1080p, 150 % | AC-6 |
| `08-gap-picker-1600x900-scale150.png` | **Known gap**: a window narrower than 1920 at 150 % leaves ~470 px; the cards squeeze to ~120 px, words break and the two buttons overlap | — |
| `editmode.xml` | First round: the whole EditMode suite; `RewardTests` had 76 cases (each reward × apply/stack, each reward × duration, offers, rerolls, seed, Sandbox switch, hooks). Replaced by the fix round's run below | AC-1 … AC-5 |

## Fix round, 2026-12-24 (after `/story-done` BLOCKED)

Same player, same launch, rebuilt on main `b86c881` with the fixes. Log lines in `run-log.txt` under "fix round".

| Image | What it shows | Criterion |
|---|---|---|
| `09-keys.png` | `--rewards-demo keys`: the picker's keys pressed on a staged keyboard. Building is paused while the picker shows; Esc hides it and Pause stays shut (front end `Playing`); with Save/Load open (Ctrl+S) and the picker brought back, 1 and R do nothing (credits 238, nothing picked); Esc closes the picker first, then the panel; 3 picks the third card (Tax collectors, in the list bottom-left) and the build tool stays **1 Building**, not 3 Moat | AC-6, advisory items |
| `10-fight-plain.png`, `11-fight-rewards.png` | `--rewards-demo fight`: four lone towers fight a staged wave (10 walkers, 6 brutes, armour 2) at 3× speed, plain and then holding Sharper arrows ×3, Quick hands ×3, Fire arrows, Splash, Piercing heads and Volley. Plain: 124 tower hits, 29.1 s, keep 150 → 90 (102 in an earlier build: frame timing). Rewards: 42 hits, 20.8 s, keep not hit (stats: 16 killed, "not hit"). A staged wave moves neither the wave number nor timed rewards, so Volley still reads 1 wave left | AC-1 |
| `editmode.xml` | The whole suite after the fixes, all pass. `RewardTests` now 90 cases: the 15 new "in play" cases run each combat and health reward where the game uses it (below) | AC-1 … AC-5 |

**The 13 rewards in play (AC-1).** The tower rules moved into `RewardCombat` and `BurnTicker`, which `TowerFireController` calls on
every shot; the wave pay into `WaveRewardPay`, which `SiegeDirector` runs after each survived wave; the climb rule into
`SiegeDirector.ClimbRuleFor`. The tests run that code on real walkers spawned by a `WaveSpawner` (sharper arrows, volley, piercing on
an armoured brute, splash, fire arrows through armour, double shot's two targets, quick hands, gatehouse fire), on built castles
through `HealthModel` (a gate between walls, a gatehouse between towers, a battered wall foot, a keep of three storeys; the old
one-storey keep test is gone), through the pathfinder (Smooth stone stops a climber crossing a 2-level ring, so it breaks in) and
through `WaveRewardPay` (Royal masons mend chipped and cracked pieces, rubble stays rubble). **Watched failing:** one run with every
one of those rules broken on purpose (each reward ignored where it applies, 16 one-line changes): all 15 cases failed, the other 75
passed; restored, all pass.

**Picker keys.** `RewardPickerSlot` registers Esc in the front end's Esc order (`EscTier.Picker`), so one Esc no longer also opens
Pause, and its keys wait while Save/Load holds the keyboard. Building pauses while the picker shows (owner, 2026-12-24) and stays
paused for the frame the picker closes in: one fixed build picked the card *and* the Moat on one press of 3, depending on which
`Update` ran first (run-log). The keys check reads the lock in the frame of the pick, after the director's own handler: "on" in a
build with the one-frame hold switched off (watched failing), "paused" with it.

Still open: the narrow-window picker (`08-gap-…`), unchanged by this round.

## Seen, not this story's

- At 1080p, 150 %, the Between Waves panel (082's temporary `BetweenWavesPanel`) covers the top of the castle stats: the stats panel
  only folds for HUD slots, and that panel is not one yet. 100 % is fine. Story 082 / the UI lane, when the panel moves into
  `BetweenWavesSlot`.

## Fixed during the run

- `HudFrame.ColumnBottom` counted every visible slot, so with the picker or the rewards list up the Between Waves panel dropped to
  the bottom of the screen over the stats. It now counts the top-right column only (first build vs `01-picker.png`).
