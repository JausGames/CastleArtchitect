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
| `editmode.xml` | The whole EditMode suite; `RewardTests` has 76 cases (each reward × apply/stack, each reward × duration, offers, rerolls, seed, Sandbox switch, hooks) | AC-1 … AC-5 |

## Seen, not this story's

- At 1080p, 150 %, the Between Waves panel (082's temporary `BetweenWavesPanel`) covers the top of the castle stats: the stats panel
  only folds for HUD slots, and that panel is not one yet. 100 % is fine. Story 082 / the UI lane, when the panel moves into
  `BetweenWavesSlot`.

## Fixed during the run

- `HudFrame.ColumnBottom` counted every visible slot, so with the picker or the rewards list up the Between Waves panel dropped to
  the bottom of the screen over the stats. It now counts the top-right column only (first build vs `01-picker.png`).
