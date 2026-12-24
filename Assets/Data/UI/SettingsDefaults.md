# SettingsDefaults.json schema

The player's settings before they change anything, and the values each setting allows (story 059; UX spec
`design/ux/front-end-screens.md`, Settings). The file sits in `Assets/Data/UI/Resources/` because the settings apply before
the first scene loads, with no scene reference to hold it: `SettingsBoot` reads it with `Resources.Load`. This note stays
outside `Resources/` so it is not built into the game. Read by `CastleArchitect.UI.Settings.SettingsDefaults.Parse`; bad
data throws `FormatException` naming the key. Keys are snake_case.

| Key | Unit | Meaning |
|---|---|---|
| `ui_scale` | percent | UI scale the game starts with: `ClayUi.UserScale` = value / 100. Must be one of `ui_scale_choices`. |
| `ui_scale_choices` | percent list | The UI scales the Settings screen offers (spec: 100 / 125 / 150). `ClayUi` itself holds the scale inside 1.0 to 1.5. |
| `ambient_occlusion` | `full` / `soft` / `off` | Ambient occlusion strength (spec Open Question 1: Full, owner 2026-12-23). Full is the SSAO renderer feature as configured; Soft uses `ssao_soft_intensity` from `Assets/Data/Lighting/LightingProfiles.json`; Off turns the feature off. Under Constrained lighting quality AO is Off and locked whatever this says. |
| `orbit_speed` | percent | Orbit (middle-drag) speed: multiplies `OrbitCamera`'s serialized orbit sensitivity (0.16). |
| `zoom_speed` | percent | Scroll zoom speed: multiplies `OrbitCamera`'s serialized zoom sensitivity (0.2). |
| `camera_speed_min` | percent | Lowest orbit or zoom speed (spec: 50). |
| `camera_speed_max` | percent | Highest orbit or zoom speed (spec: 200). |
| `reduce_motion` | bool | `ClayUi.ReduceMotion`: every slide, press squash and count-up snaps. |
| `hints` | bool | First-run hints on or off (story 064 reads it). |

## The player's file

`settings.json` in `Application.persistentDataPath`, read at launch and written on every change, with the same keys as
above except the allowed values, plus `format` (1) and `seen_hints` (a list of hint ids, one per unit type as `unit-<id>`).
A missing file gives these defaults. A file that cannot be read or is not JSON gives these defaults and logs why. A missing
key or a value outside the allowed values takes the default and logs why; an unknown key is ignored and logged. Restore
defaults returns every value here and keeps `seen_hints`; Show again clears `seen_hints`.

## Launch arguments

For captures, without touching the player's file: `--ui-scale 100|125|150`, `--reduce-motion`, `--ao full|soft|off`.
