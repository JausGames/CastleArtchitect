# Story 070: Mode setting and run seed

> **Epic**: game-modes
> **Status**: In Progress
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

**Status**: [ ] Not yet created
