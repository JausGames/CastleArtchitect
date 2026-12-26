# TitleTuning.json schema

The Title screen's motion and timing (story 061; UX spec `design/ux/front-end-screens.md`, Title wireframe, "Transitions &
Animations", "States & Variants"). The file sits in `Assets/Data/UI/Resources/` because the Title draws from the play scene's
front end with no scene reference to hold it: `TitleTuning.Load` reads it with `Resources.Load`. This note stays outside
`Resources/` so it is not built into the game. Read by `CastleArchitect.UI.TitleTuning.Parse`; bad data throws
`FormatException` naming the key. Keys are snake_case.

| Key | Unit | Meaning |
|---|---|---|
| `turntable_degrees_per_second` | degrees / s | How fast the camera turns around the board while Title is up (art bible §2.6, "slow turntable"). 4 is a full turn in 90 s. Reduce motion stops it. Above 0. |
| `transition_seconds` | seconds | Title → play: the column slides off left and the camera eases from the turntable to the play view over this time (spec "~0.8 s, data"). Also the camera's ease back on Resume. Reduce motion cuts. Above 0. |
| `loading_threshold_seconds` | seconds | "Building the board…" shows under the pressed button only when a board takes longer than this to build (spec rev 4: 0.3 s). Not below 0. |
| `column_width` | px at 1080p | Width of the Title column (scaled by `ClayUi.S`). 300 to 600. |

## Launch arguments

- `--front-end title` opens Title at launch even with other launch arguments (captures).
- `--skip-title` starts play at launch (tests and other stories' captures). A launch with any game argument that stages
  something (`--siege-demo`, `--mode`, `--seed`, `--front-end paused`…) also starts play; only capture and display
  arguments (`--screenshot`, `--after`, `--scene`, `--hide-hud`, `--ui-scale`, `--reduce-motion`, `--ao`,
  `--lighting-quality`, `--ui-gallery-scale`, `--save-root` and the `--title-*` capture aids) keep Title.
- `--board-delay <seconds>` holds a board started from Title for that long, so the loading state can be captured.
