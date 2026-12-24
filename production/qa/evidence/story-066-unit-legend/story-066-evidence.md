# Story 066 evidence: unit legend (2026-12-24)

All runs: Builds/SiegePreview (`SiegePreviewBuild.BuildPreviewPlayer`), 1920x1080 windowed, hidden desktop through
tools/run-hidden.ps1, board `--seed 173`. Checks drive a virtual Input System keyboard (never the real desktop). Full log
lines: `check-log.txt`. EditMode: `editmode.xml`, UI suite 303 of 303 passed (17 new in `UnitLegendTests`).

## AC-1 Seven types, all parts (spec AC 13b)
- `legend-full-100.png`: all seven rows at 100 %: tinted letter stamp, name, description, Speed and Health pips, Attacks.
- `UnitLegendTests.ShippedData_EveryRosterType_HasAFullRowWithinLengths`: every roster type has a row, within 14 / 110 / 32
  characters, pips 1 to 3, stamp letters all different (ram is M).
- Stamp tints are the board's (`SiegeLookData.json` `unit_looks`; walker Siege Indigo). Stamp letter contrast (Chalk on the
  tint): walker 9.24, runner 4.59, brute 13.55, ram 7.32, climber 8.54, sapper 6.91, archer 4.59. All reach 4.5:1
  (`ShippedTints_EachStampLetter_ReachesAaNormal`); runner and archer only just.

## AC-2 Ways in
- `--unit-legend-check keys` (100 % and 150 %): U in play opens it from Play; Pause shows Units; U on Pause opens it from Pause
  and the same press does not close it; Esc closes to Pause; U, U opens and closes; a unit icon's `Open("archer")` opens on row 6
  inside the list. All PASS.
- Title (061) and the unit icons (064, 078, 084) do not exist on this base: they call `UnitLegend.Open(unitId)`.

## AC-3 Pip rounding
`UnitLegendData.Pips`: nearest of low / middle / high, `1 + round(2t)` with halves rounded up (owner's choice). Tests: lowest
(1), highest (3), middle (2), single-unit roster (2), the quarter point (rounds up to 2), outside the range, and a whole roster.

## AC-4 Missing row
`BuildRows_RosterIdWithoutEntry_ShowsIdAndLetterAndWarns`, `Parse_BrokenJson_WarnsAndReturnsNoEntries`,
`Parse_MissingFile_WarnsAndEveryRowFallsBack`, `Parse_EntryWithoutIdOrRepeated_IsSkippedWithWarning`: the id and its first
letter are shown, and the problem goes to a warning callback (`Debug.LogWarning` in game). Nothing throws.

## AC-5 Freeze during an attack
`--unit-legend-check freeze --siege-phase test`, using story 060's `FrontEndCheckStage.Snapshot`: U opens the legend from
Play, the game is Paused and time scale is 0. After 120 frozen frames nothing has changed. U closes it: Playing, with the
same units and health (2 units, 2 unspawned, health 60, keep 150), and none were lost or doubled. 60 frames later 2 units
had moved. PASS.

## AC-6 Keyboard, 150 %
`legend-archer-150.png`: opened on Archer, the list is scrolled to its end (266 of 266 px), the focus ring is on Archer,
and the panel (390,24 1140x1032) stays on screen. Keyboard walk at 150 %: up through every row, to Back, then down
through every row. Every focused row stays inside the list. PASS.

## AC-7 Screenshots
`legend-full-100.png`, `legend-full-150.png` (the sixth row's edge shows that the list scrolls), `legend-archer-100.png`,
`legend-archer-150.png`. Taken on the build before last. The last build changed only the text of a log line.

## AC-8 Frame of opening and frame time: not met as written
- The legend is drawn in the same frame the key is read, in every run.
- The legend's own CPU on its first drawn frame:
  - first open of a run: 5.4–6.6 ms;
  - every later open: 1.5–3.1 ms.
  It was 8.6–10.4 ms before an off-screen warm-up pass at startup. Most of the remaining ~4 ms on a first open is unexplained.
- Longest frame in the 11 frames from the key: 34.7–62.5 ms, usually not the opening frame itself. With nothing opening,
  the frames just before the key reach 34.8–97.3 ms on this machine, which several Unity lanes share.
- There is no profiler capture: the preview player is not a development build. Story 060 recorded AC-8 as not met in the
  same way.
