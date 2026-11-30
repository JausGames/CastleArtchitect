# LightingProfiles.json schema

Read at runtime by `CastleArchitect.View.LightingProfileSet.Parse` and applied by `StateLightingController` (Story 009, Brief MVP feature 9; art bible 2, 4.4, 8.3). Keys are snake_case. A new state (Win, Lose) is a new entry in `states`; the controller needs no code change, only a caller that passes the id to `SetState`. Colours are `#RRGGBB`. Bad data throws `FormatException` naming the state and key.

## File level

| Key | Unit | Meaning |
|---|---|---|
| `quality` | `per_state` / `full` / `constrained` | Global override (art bible 8.3). `per_state` uses each state's `constrained_fallback`; `full` and `constrained` force every state. The launch argument `--lighting-quality` overrides it at run time. |
| `blend_rate` | 1 / second | Exponential ease between states: each frame moves `1 - exp(-rate * dt)` of the way. 4 settles in about a second. |
| `ssao_intensity` | multiplier | SSAO strength. URP keeps these settings internal, so `Castle Architect > Lighting > Configure Renderer` writes them to the renderer feature once. |
| `ssao_radius` | world-scaled | SSAO radius, applied the same way. |
| `ssao_direct_lighting_strength` | 0..1 | How much SSAO darkens directly lit areas, applied the same way. |

## Per state (`states[]`)

| Key | Unit | Meaning |
|---|---|---|
| `id` | lower-case text | State id. The siege binding uses the lower-case phase name (`build`, `test`, `review`). |
| `constrained_fallback` | bool | Drop this state to the constrained stack under `per_state`: no SSAO, no vignette; sun, temperature, grade and bloom stay. |
| `key_kelvin` | Kelvin | Colour temperature of the key (sun) light, converted with `Mathf.CorrelatedColorTemperatureToRGB`. |
| `key_intensity` | Light.intensity | Key light intensity. |
| `sun_elevation` | degrees above horizon | Key light elevation. 90 is straight down. |
| `sun_azimuth` | degrees | Yaw the key light travels along. World yaw, or an offset from the camera yaw when `lights_follow_camera` is true. |
| `shadow_strength` | 0..1 | Key light shadow strength. |
| `shadow_softness` | 0..1 | Below 0.5 the key uses hard shadows, from 0.5 up soft shadows (URP offers no per-light softness; soft quality is the pipeline's). |
| `fill_kelvin`, `fill_intensity`, `fill_elevation`, `fill_azimuth` | Kelvin, intensity, degrees | Fill light: a shadowless directional light. Intensity 0 turns it off. |
| `rim_kelvin`, `rim_intensity`, `rim_elevation`, `rim_azimuth` | Kelvin, intensity, degrees | Rim light, same meaning as the fill. |
| `lights_follow_camera` | bool | When true, the three light azimuths are offsets from the camera yaw (studio rig that turns with the orbit camera). |
| `ambient_sky`, `ambient_equator`, `ambient_ground` | colour | Trilight ambient colours. |
| `background` | colour | Camera background colour. For Menu this is the dark backdrop falloff `#2A2420`. |
| `saturation` | percent, -100..100 | Colour-adjustments saturation of the whole frame, relative to the unchanged picture. -15 is the Test world value. |
| `contrast` | -100..100 | Colour-adjustments contrast. |
| `post_exposure` | stops | Colour-adjustments post exposure. |
| `vignette_intensity`, `vignette_smoothness`, `vignette_color` | 0..1, 0.01..1, colour | Vignette. Dropped to 0 in the constrained stack. |
| `bloom_intensity`, `bloom_threshold` | multiplier, HDR luminance | Bloom. |
| `emissives_on` | bool | Exposed as `StateLightingController.EmissivesEnabled`. Nothing in the built world is emissive yet; story 010's effects read it. No material is edited. |
| `ao_mode` | `ssao` / `baked` / `none` | `ssao` switches the URP SSAO renderer feature on for the state. `baked` and `none` leave it off. No baked or vertex AO exists in the built world yet. |
| `grid_lines` | bool | Whether the ground grid grooves show in this state (Menu: false). |

## Launch arguments (player)

`--lighting-state <id>` locks a state. `--hide-hud` hides all IMGUI panels. `--lighting-quality <word>` overrides `quality`. `--lighting-castle` stages a demo castle. `--lighting-bench <seconds> --lighting-bench-out <path>` holds every state and appends average frame ms to a CSV.
