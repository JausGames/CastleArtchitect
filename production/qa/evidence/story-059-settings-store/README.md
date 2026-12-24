# Story 059 evidence: settings store and apply

**Date:** 2026-12-24. **Build:** SiegePreview Windows player from branch `claude/story-059-settings-store-445660`, 1280x720, on a
hidden desktop (`tools/run-hidden.ps1`).

## AC-6: AO Full, Soft and Off on the same board

```
CastleArchitect.exe -screen-width 1280 -screen-height 720 -screen-fullscreen 0 --lighting-state build --hide-hud --lighting-castle --ao <full|soft|off> --screenshot <abs>/ao-<x>.png --after 180
```

- `ao-full.png`, `ao-soft.png`, `ao-off.png`: the whole board. `ao-*-close.png`: the same with `--lighting-camera 30,35,9`.
- `ao-compare.png`: the same 400x260 crop (x 340, y 300) of the three board shots, enlarged 1.5x. Full has the darkest creases under
  the merlons and at the tower foot, Soft lighter ones, Off none.
- Measured over the whole frame (every second pixel): full vs soft 1.04 mean difference (9.8 % of pixels differ by more than 4),
  soft vs off 1.38 (14.6 %), full vs off 2.41 (21.4 %). Castle-area brightness: full 114.7, soft 115.8, off 117.2, so Soft sits
  between the two.
- The Constrained lock is covered by tests (`ConstrainedQuality_ReportsAmbientOcclusionLockedOff`,
  `ConstrainedQuality_AppliesOff_AndSaysSetByQuality`); `--lighting-quality` is applied in the controller's Start, after the
  settings' scene-load apply, so a run with it logs the unlocked value while SSAO is still off through the constrained look.

## AC-5: a log line per apply in a run

Each `ao-*.log` has the launch lines: `Settings: no settings file at …; using the defaults.`, then `Settings: applied UI scale
100 %.`, `reduce motion off.`, `orbit speed 100 %, zoom speed 100 % on Orbit Camera.`, `ambient occlusion <x> (launch argument).`
The player read no settings file and wrote none (launch overrides are never saved).

## Tests

`editmode-results.xml`: 258 of 258 EditMode tests passed, 35 of them story 059's (`SettingsStoreTests`, `SettingsApplyTests`).
`stamp.txt`: hashes of the changed files at capture time.
