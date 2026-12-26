# SandboxAttack.json schema

Lives beside `Resources/SandboxAttack.json` (kept out of Resources so it is not built into the game). Read at runtime by `CastleArchitect.Siege.SandboxAttackSettings.Load` (story 078, brief item 30) from
`Resources/SandboxAttack`. It tunes the Sandbox attack panel: the player chooses a count per unit type and the sides the
attack comes from, then one attack plays. Unit stats come from `Assets/Data/Waves/WaveData.json`, not from here. Keys are
snake_case; a missing key refuses the file with a message naming it.

| Key | Type | Meaning | Value | Why |
|---|---|---|---|---|
| `max_count` | int, 1 or more | Most units of one type in one attack: every counter's maximum (the UX spec's "0–max from data"). | 50 | Over twice the last preset wave (22 walkers), so "what if 20 rams hit the gate?" fits, while seven full counters (350 units) stay a stress case, not the norm. |
| `spawn_rate` | float, units per second | How fast the attack's units appear over the whole attack, split evenly between the chosen sides (story 075: each group spawns at `spawn_rate / sides`). 0 or less spawns every unit at once. | 2.0 | The last preset wave's rate (`WaveData.json` wave 5), so a staged attack arrives like a late wave. |

Counts start at 0 and the side at Any (UX spec `front-end-screens.md`, "Data Requirements"); the last setup is kept for the
next attack while the run lasts. Story 079 saves it in scenarios.
