# UnitLegend.json schema

The player-facing text of each enemy type for the unit legend (story 066; UX spec `design/ux/front-end-screens.md`, Unit legend
and "Data Requirements"). Keyed by the roster's ids, so `Assets/Data/Waves/WaveData.json` (story 071) is never edited for text.
The file sits in `Assets/Data/UI/Resources/` because the legend loads it with `Resources.Load` and has no scene reference to
hold it. This note stays outside `Resources/` so it is not built into the game. Read by `CastleArchitect.UI.UnitLegendData.Parse`.

`units` is a list. **Its order is the legend's row order**: the order the types are introduced in Siege (reorder the list when
story 075 settles that order). Bad data never stops the game: a file that does not parse, an entry with no id or a repeated
id is skipped with a warning, and a roster type with no entry shows its id and a letter stamp with a warning (AC-4). An
entry whose id is not in the roster is not listed.

| Key | Max (English) | Meaning |
|---|---|---|
| `id` | — | The roster id: a key of `WaveData.json` `units` (`walker`, `runner`, `brute`, `ram`, `climber`, `sapper`, `archer`). |
| `name` | 14 | The name shown. Empty: the id is shown. |
| `letter` | 1 | The letter in the tinted stamp drawn until an icon exists. Empty: the name's first letter. Runner and ram both start with R, so the ram is M (as in story 058's gallery). |
| `description` | 110 | What the unit does; wraps onto two lines, never truncated. |
| `attacks` | 32 | What it attacks, shown after "Attacks: ". |
| `icon` | — | `Resources` path of the authored unit icon (art bible §8.1, story 076), without extension. Empty: the letter stamp. A path that does not load falls back to the stamp with a warning. |

Not in this file, read from elsewhere so they follow balancing (story 087) without a text change:

- **Speed and health pips**: `WaveData.json` `speed` and `health`, as 1 to 3 pips, the nearest of low, middle and high of the
  roster's range (`UnitLegendData.Pips`; owner's choice 2026-12-24).
- **Stamp tint**: the unit's colour on the board, `Assets/Data/Siege/SiegeLookData.json` `unit_looks[].tint`; the walker,
  which has no entry, keeps Siege Indigo. Every stamp letter is drawn in Kiln Ink or Chalk, whichever contrasts more, and each
  of the seven tints reaches 4.5:1 (checked by `UnitLegendTests`).
