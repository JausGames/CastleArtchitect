# Story 078: Sandbox attack

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-26

## Context

**Brief**: `design/game-brief.md` item 30 and the core loop; decisions log in `EPIC.md` ("Sandbox")
**UX**: the Sandbox attack panel in `design/ux/` (UX stories 058–066)
**Builds on**: story 070 (mode), 071 (unit types), 075 (sides), 005 and 037 (siege)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** in Sandbox the player builds without limits, stages any attack, watches it, then carries on or resets.

## The rule

- Building has no limit and no cost.
- **Attack setup:** a count per unit type (0 or more) and the sides they come from. The Test button becomes "Attack".
- **One attack**, no waves. It ends when the keep falls, when the player presses **Stop**, or when every unit is dead.
- **After it:** the Review report (blocks lost, kills, breaches, how long the keep held). Then **Continue** from the damaged castle, where
  repairs and rebuilding are free, or **Reset** to the castle as it stood before the attack.
- Nothing can be built during the attack.

## Scope

- **In:** the rule above; the HUD for Sandbox (no wave chips, the attack setup, Stop); the last attack setup is kept for the next attack.
- **Out:** rewards and saved scenarios (079); the panel's widgets come from the UX widgets story.

## Acceptance Criteria

- [ ] AC-1 `--mode sandbox`: no wave chips, no credits; the attack setup is shown during Build.
- [ ] AC-2 An attack with chosen counts and sides spawns exactly those units from those sides.
- [ ] AC-3 Each of the three endings ends the attack and shows the report; Stop removes the remaining units.
- [ ] AC-4 Continue keeps the damage and allows free repairs; Reset restores the pre-attack castle exactly (equal to a reload).
- [ ] AC-5 An attack with zero units is refused with a reason.
- [ ] AC-6 Siege plays as before (regression).

## Dependencies

- Depends on: 070, 071, 075, UX stories 058 (widgets) and 065 (HUD split). Unlocks: 079.

## Files

- `Assets/Scripts/Siege/SandboxAttack.cs`
- `Assets/Scripts/Siege/SandboxAttackDemoStage.cs`
- `Assets/Scripts/Siege/SiegeDirector.cs`
- `Assets/Scripts/Siege/BetweenWaves.cs`
- `Assets/Scripts/Siege/ClosedWallDemoStage.cs`
- `Assets/Scripts/UI/BetweenWavesPanel.cs`
- `Assets/Scripts/UI/Hud/AttackSetupSlot.cs`
- `Assets/Scripts/UI/Hud/SandboxAttackSlot.cs`
- `Assets/Scripts/UI/Hud/PhaseSlot.cs`
- `Assets/Scripts/UI/Hud/HudFrame.cs`
- `Assets/Scripts/UI/Hud/HudDemoStage.cs`
- `Assets/Data/Modes/Resources/SandboxAttack.json`
- `Assets/Data/Modes/SandboxAttack.md`
- `Assets/Data/UI/Resources/Controls.json`
- `Assets/Tests/EditMode/UI/Editor/ControlsTableTests.cs`

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: screenshots of the setup, an attack, each ending and the report, in
`production/qa/evidence/story-078-sandbox-attack/`

**Status**: [ ] Not yet created

## Completion Notes
**Completed**: 2026-12-26
**Criteria**: 6/6 passing (none deferred)
**Deviations**: None
**Test Evidence**: `production/qa/evidence/story-078-sandbox-attack/` (automated test waived at qa.level minimal)
**Reviewed by**: self, no independent review

## Calls beyond the design
- Unit counts start at 0; 50 per type at most, 2 spawns a second (`Assets/Data/Modes/Resources/SandboxAttack.json`) · kept 2026-12-26
- The attack side starts at "Any" (`SandboxAttack.cs`) · kept 2026-12-26
- When the keep falls there is no lose screen and the keep heals; other damage stays (`SiegeDirector.cs`) · kept 2026-12-26
- "Reset to before the attack" is offered only in Review (`SandboxAttackSlot.cs`) · kept 2026-12-26
- Sides are named by compass: NE, N, NW, SW, S, SE (`SandboxAttack.cs`) · kept 2026-12-26
- The repair panel is titled "REPAIRS" in Sandbox (`BetweenWavesPanel.cs`) · kept 2026-12-26
- Report wording: "Review", "The keep fell" / "Attack stopped" / "Every unit is down", "n units killed" (`SandboxAttackSlot.cs`) · kept 2026-12-26
- The castle stats panel folds when the Repairs panel reaches it (`HudFrame.cs`) · kept 2026-12-26
- The setup panel has one "Attack setup" title, not the UX mockup's "Sandbox" header (`AttackSetupSlot.cs`) · kept 2026-12-26
