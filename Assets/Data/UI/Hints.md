# Hints.json schema

The first-run hints (story 064; UX spec `design/ux/front-end-screens.md`, "Strings" → Hints, Hint tile, spec AC 13). The file
sits in `Assets/Data/UI/Resources/` so the game reads it with `Resources.Load`, with no scene reference to hold it. This note
stays outside `Resources/` so it is not built into the game. Parsed by `CastleArchitect.UI.HintTable.Parse`, which throws
`FormatException` on an unknown mode, trigger or target, a repeated or missing id, or a mode hint with no text.

## `tile` (1080p pixels, scaled with the UI)

| Key | Meaning |
|---|---|
| `max_width` | The widest the tile gets. |
| `bottom_offset` | The space under the tile. The reward hint sits lower when it has to, to stay under the picker. |

## `hints` (order is the order they show)

| Key | Meaning |
|---|---|
| `id` | The id saved as seen in the settings file. `unit-<roster id>` for a unit type's first appearance. |
| `mode` | `both`, `siege` or `sandbox`. |
| `trigger` | The condition that must hold for the hint to start and to stay (below). |
| `target` | What the wedge points at: empty, `help_panel`, `test_button`, `reward_picker`, `between_waves`, `next_wave`, `attack_setup`, `continue_restore`. |
| `text` | The hint. Empty for a unit hint: it shows the unit's `description` from `UnitLegend.json`. |
| `blocks` | Threshold of `blocks_built` and `build_ready`: blocks above the number the board started with. |
| `seconds` | Threshold of `build_ready`: time played in this Build. |
| `after_seen` | The id of a hint that must have been seen first. |
| `enter_also_tests` | Enter dismisses the hint and also reaches the phase panel, so the attack starts. |

## Triggers

| Trigger | Holds while |
|---|---|
| `first_build` | Build. |
| `blocks_built` | Build with at least `blocks` more blocks than the board started with. |
| `price_shown` | Siege Build, once a price has shown by the cursor in this Build. |
| `build_ready` | Siege Build with `blocks` placed, or `seconds` played in this Build. |
| `attack` | An attack runs (Test). |
| `reward_picker` | The reward picker is on screen. |
| `build_damaged` | Siege Build with something damaged or left as rubble. |
| `boss_preview` | Siege Build with a boss in the next-wave preview (stories 084, 085: `HintDirector.ShowBossInPreview`). |
| `sandbox_setup` | Sandbox Build with the attack setup panel (story 078). |
| `sandbox_report` | Sandbox Review. |
| `unit_showing` | Build with that unit type showing (stories 084, 078: `HintDirector.ShowUnitTypes`). |

## Launch arguments

A launch with any other game argument (`--…`) than `--mode`, `--seed`, `--hint` or `--hints` is a staged one: no hint shows
and none is marked seen. `--hints` turns them on in a staged launch. `--hint <id>` shows one hint whatever its trigger, the
seen flags and the setting, and writes nothing.
