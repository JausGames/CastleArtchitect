# Story 070: Mode setting and run seed

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Foundation
> **Type**: Logic
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-24

## Context

**Brief**: `design/game-brief.md` item 29 and the core loop; decisions log in `EPIC.md`
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW

**Goal:** the game knows which mode it is in, Siege or Sandbox, and which board seed the run uses, before anything else starts.

Today `SiegeDirector` runs the five-wave preset and the grid seed comes from the scene. The menu that will choose the mode is specified
in `design/ux/` and comes later, so until then launch arguments choose it.

## Scope

- **In:** a `GameMode` value (`Siege`, `Sandbox`) and a run settings object (mode, seed, whether the seed was typed); launch arguments
  `--mode siege|sandbox` and `--seed <n>`; a random seed when none is given; the systems that differ by mode read the run settings,
  never the arguments.
- **Out:** the menu screen and mode select (UX stories 058–066); any behaviour of either mode (stories 078 and 080 onward).

## Acceptance Criteria

- [ ] AC-1 With no arguments the game starts in Siege on a random seed and plays exactly as before this story (regression: the EditMode
  suite, `WallSeamValidation` and `AccessValidation` pass).
- [ ] AC-2 `--mode sandbox` and `--mode siege` set the mode; an unknown value falls back to Siege and logs why.
- [ ] AC-3 `--seed 1234` builds the same board on every launch; two launches without a seed give different boards.
- [ ] AC-4 The run settings are one injectable object (no singleton), unit-tested for parsing and defaults.
- [ ] AC-5 The seed in use is written to the log and readable by the HUD later.

## Dependencies

- Depends on: nothing. Unlocks: 078, 080 and every mode-specific story.

## Files

- Assets/Scripts/Mode/GameMode.cs (new: GameMode, SeedSource)
- Assets/Scripts/Mode/RunSettings.cs (new: run settings and launch argument parser)
- Assets/Scripts/Siege/SiegeDirector.cs (reads RunSettings in Awake, logs the run and board, exposes Run)
- Assets/Scripts/Grid/GridRenderer.cs (Seed, ApplyRunSeed)
- Assets/Tests/EditMode/Mode/Editor/RunSettingsTests.cs (21 test cases)
- production/qa/evidence/story-070-mode-setting/ (seven launch logs and screenshots, stamp.txt)

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Logic
**Required evidence**: EditMode tests for parsing and defaults; a log of two launches with the same seed

**Status**: Created: `Assets/Tests/EditMode/Mode/Editor/RunSettingsTests.cs` (21 test cases) and seven launch logs and screenshots in `production/qa/evidence/story-070-mode-setting/` (`runs.txt` holds the run lines)

## Completion Notes
**Completed**: 2026-12-24
**Criteria**: 5/5 passing (none deferred)
**Deviations**: None. Out of scope, left uncommitted: five settings assets that Unity rewrote when it opened the worktree.
**Test Evidence**: `Assets/Tests/EditMode/Mode/Editor/RunSettingsTests.cs`; `production/qa/evidence/story-070-mode-setting/` (EditMode suite 139/139, both validations passed)
**Reviewed by**: self, no independent review
**Run result**: OBSERVED — seed 1234 twice gives the same board (checksum cd51ca6ba0a8840c); two plain launches give different boards

## Calls beyond the design
- Capture arguments (`--screenshot`, `--after`, `--scene`, `--hide-hud`) do not count as a staged launch (`Assets/Scripts/Mode/RunSettings.cs`) · kept 2026-12-24
- A `--seed` that is not a whole number is ignored with a warning and the run gets a random seed (`RunSettings.cs`) · kept 2026-12-24
- The win-screen restart rerolls a random board; a typed seed repeats (`SiegeDirector.RestartRun`) · kept 2026-12-24
- Random seeds are non-negative GUID hashes; typed seeds may be negative (`RunSettings.NewRandomSeed`) · kept 2026-12-24
- An extra `Run board` log line with seed, quad count and checksum (`Assets/Scripts/Siege/SiegeDirector.cs`) · kept 2026-12-24
- Owner's decision, 2026-12-24: staged launches (any other `--` game argument) keep the scene's seed 173 unless `--seed` is given
