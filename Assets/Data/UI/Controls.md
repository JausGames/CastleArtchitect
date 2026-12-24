# Controls.json schema

The key rows of the Controls overlay (story 063; UX spec `design/ux/front-end-screens.md`, Controls wireframe, "Interaction
Map", spec AC 14). The file sits in `Assets/Data/UI/Resources/` so `ControlsTable.Load` reads it with `Resources.Load`, with
no scene reference to hold it. This note stays outside `Resources/` so it is not built into the game. Parsed by
`CastleArchitect.UI.ControlsTable.Parse`; a row naming a group that does not exist throws `FormatException`.

## `groups` (in display order)

| Key | Meaning |
|---|---|
| `id` | The id rows name in `group`. |
| `title` | The heading over the group's rows. |
| `mode` | `siege` or `sandbox`: a mode group, shown only in that mode and before every other group. Empty: every mode. |

## `rows` (in display order within their group)

| Key | Meaning |
|---|---|
| `group` | A group `id`. |
| `keys` | The keycaps, left to right (`"Ctrl+Z"`, `"Left drag"`). Short: a row shares half the 760 px modal with its description. |
| `text` | What the keys do. Short enough for one line beside the keycaps. |
| `reads` | The input reads the row describes, as `File:token` (below). One read may appear in several rows (Enter in both modes). |
| `pending` | A story number (`"083"`) while the feature does not exist: the row is hidden and must name no `reads`. Empty once it lands. |

## `not_bindings`

Reads the game code makes that are not player bindings, each list with its `reason` (today: the DualGrid development scene).

## Reads and the completeness check

`ControlsTableTests` (EditMode, `Assets/Tests/EditMode/UI/Editor/`) scans every `.cs` file under `Assets/Scripts` outside
`Editor` folders for input reads and compares them with `reads` plus `not_bindings`:

- a read in the code that no row or `not_bindings` entry names fails: **a new binding needs a row**;
- a read named here that the code no longer makes fails: the row is stale;
- a `pending` row with `reads`, or a shown row without any, fails.

A read is `<file name without .cs>:<token>`. Tokens are lowercase:

| Code | Token |
|---|---|
| `keyboard.zKey`, `digit1Key`, `escapeKey`, `f1Key`, `pageUpKey` … (`wasPressedThisFrame`, `wasReleasedThisFrame`, `isPressed`) | `z`, `1`, `escape`, `f1`, `pageup` |
| `leftCtrlKey` / `rightCtrlKey`, `leftShiftKey` / `rightShiftKey`, `leftAltKey` / `rightAltKey` | `ctrl`, `shift`, `alt` |
| `enterKey`, `numpadEnterKey`, IMGUI `KeyCode.Return`, `KeyCode.KeypadEnter` | `enter` |
| `upArrowKey` … and IMGUI `KeyCode.UpArrow` … | `up`, `down`, `left`, `right` |
| `mouse.leftButton`, `rightButton`, `middleButton` | `mouseleft`, `mouseright`, `mousemiddle` |
| `mouse.scroll.ReadValue()` | `scroll` |
| `keyboard[SomeType.SomeKey]` (a `const Key`) | the key it holds (`PathPreviewView.ToggleKey` → `p`) |

## When a story lands

A story that adds a key (083 reward picker, 078 Stop, 066 Unit legend) makes the check fail until its row names the new
reads and its `pending` is emptied: that is what shows the row in the overlay.
