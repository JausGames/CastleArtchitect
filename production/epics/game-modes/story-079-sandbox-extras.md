# Story 079: Sandbox extras: rewards and scenarios

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

## Context

**Brief**: `design/game-brief.md` item 31; decisions log in `EPIC.md` ("Sandbox")
**Builds on**: story 078 (Sandbox attack), 083 (rewards), 035 (save format)
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW

**Goal:** Sandbox is a workshop for Siege: the player can switch any reward on to test it, and save a castle with its attack to replay.

## Scope

- **In:**
  - A list of every Siege reward, each switchable on or off for the next attack.
  - **Scenario files:** castle, attack setup (counts and sides), rewards switched on, and the board seed. Saved and loaded from the save
    panel (story 035), as a new minor version of the castle file or a new file kind beside it.
- **Out:** sharing online; Siege runs (086).

## Acceptance Criteria

- [ ] AC-1 Each reward switched on changes the next attack as it does in Siege (checked for one reward per category).
- [ ] AC-2 A saved scenario reloads to the same castle, setup and rewards, and the same seed replays the same attack (story 074 AC-2).
- [ ] AC-3 A plain castle file still loads in Sandbox and Siege; a scenario loaded in Siege keeps only the castle, with a note.
- [ ] AC-4 Old castle files load as before (regression of story 035).

## Dependencies

- Depends on: 078, 083. Unlocks: nothing.

## Files

- Assets/Scripts/Building/CastleSaveFile.cs
- Assets/Scripts/Siege/SandboxScenario.cs (new)
- Assets/Scripts/Siege/ScenarioDemoStage.cs (new)
- Assets/Scripts/Siege/SiegeDirector.cs
- Assets/Scripts/Siege/TowerFireController.cs
- Assets/Scripts/UI/RewardListPanel.cs (new)
- Assets/Scripts/UI/SaveLoadPanel.cs
- Assets/Scripts/UI/Hud/AttackSetupSlot.cs
- Assets/Scripts/UI/Hud/HudFrame.cs
- Assets/Scripts/UI/BetweenWavesPanel.cs
- Assets/Data/UI/Resources/Controls.json
- Assets/Tests/EditMode/Siege/Editor/ScenarioTests.cs (new, 19 cases)

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: EditMode tests for the scenario file; screenshots of the reward list and a reloaded scenario, in
`production/qa/evidence/story-079-sandbox-extras/`

**Status**: [x] Created 2026-12-27: `ScenarioTests` (19 cases, all 903 EditMode tests pass) and screenshots with a README in
`production/qa/evidence/story-079-sandbox-extras/`

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 4/4 passing (none deferred; AC-2 replay checked at a fixed 1/50 s step, accepted by the owner)
**Deviations**: Advisory: Economy rewards are listed but cannot be switched on (owner's choice); built while story 083 still read In
Progress; `SaveLoadPanel` re-reads every castle file while a matching save name is typed, and `RewardListPanel` allocates in OnGUI;
keys, mouse, gamepad, 150 % UI scale and loading a scenario from the title screen were not tried with real input.
**Test Evidence**: `production/qa/evidence/story-079-sandbox-extras/` and `Assets/Tests/EditMode/Siege/Editor/ScenarioTests.cs`
**Reviewed by**: self, no independent review

## Calls beyond the design
- Scenarios are castle format 2.2, plain castles stay 2.1; unknown, bad or Economy entries are skipped and counted, too-high unit counts capped (`CastleSaveFile.cs`, `SandboxScenario.cs`) · kept 2026-12-27
- Loading a scenario sets unlisted units to 0 and unlisted rewards off and repairs every block; loading a plain castle leaves setup and rewards alone (`SandboxScenario.cs`, `SiegeDirector.cs`) · kept 2026-12-27
- Scenarios show in both the Castles and Scenarios tabs; files load only once the siege is ready (`SaveLoadPanel.cs`) · kept 2026-12-27
- A switched-on reward never expires, "for a few waves" ones included; Royal masons repairs after every Sandbox attack, Stop and keep fall too (`SiegeDirector.cs`) · kept 2026-12-27
- Towers start each Sandbox attack with cooldowns reset (`TowerFireController.cs`) · kept 2026-12-27
- Save scenario button and Ctrl+S on the Scenarios tab, default name "My scenario"; "Rewards… (n)" button, after which Enter still attacks (`SaveLoadPanel.cs`, `AttackSetupSlot.cs`) · kept 2026-12-27
- The HUD ignores input while the reward list or save panel is open, in Siege too; the list closes when an attack starts (`HudFrame.cs`, `BetweenWavesPanel.cs`, `RewardListPanel.cs`) · kept 2026-12-27
- Wording: "Needs credits: not in Sandbox", "A reward stays on until you switch it off…", "Loading replaces the castle, the attack and the rewards", "Rewards and attack setup are Sandbox only: castle loaded"; text stays in code (`RewardListPanel.cs`, `SaveLoadPanel.cs`) · kept 2026-12-27
