# Story 079 evidence: Sandbox rewards and scenarios

Captured 2026-12-27 from the SiegePreview player (seed 42, 1920x1080, empty save root), launched hidden through
`tools/run-hidden.ps1` with `--mode sandbox|siege --scenario-demo <stage> <log> --sandbox-shot <png>`.
`checks.log` holds each stage's lines; `stamp.txt` the hashes of the changed files.

| File | Stage | Shows |
|---|---|---|
| `rewards.png` | `rewards` | Rewards list, one reward on per category (Sharper arrows, Thick walls, Mud on the road); Economy greyed, "Needs credits: not in Sandbox"; the Economy switch is refused (log) |
| `save.png` | `save` | Scenarios tab after Save scenario: 8 walker, 4 runner, 2 ram from N+SE, 3 rewards, tagged "scenario" |
| `load.png` | `load` | After removing 9 blocks and changing setup and rewards, the reload gives back the same castle digest, setup and rewards (AC-2) |
| (log only) | `replay` x2 | Same scenario, two attacks per process, two processes: 1483 frames, 14 killed, 2 pieces lost, same trace each time (AC-2, at a fixed 1/50 s step) |
| `siege.png` | `siege` | The scenario loaded in Siege keeps only the castle (0 rewards, no setup) with the note (AC-3) |

AC-1 per category and AC-4 (older minor versions) are covered by `Assets/Tests/EditMode/Siege/Editor/ScenarioTests.cs`
(903/903 EditMode tests pass).

Not exercised with real input: Esc, Tab, Ctrl+S, mouse clicks on switches; 150 % UI scale; loading a scenario from the title screen.
