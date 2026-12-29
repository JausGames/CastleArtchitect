# Epic: game-modes

> **Brief**: `design/game-brief.md`, "Game modes and siege AI" (items 29–43)
> **Tier**: minimal (no GDD, ADRs or control manifest)
> **Created**: 2026-12-23

## Goal

Turn the five-wave MVP into two modes on one builder: a **Sandbox** where the player builds without limits and stages any attack,
and an endless roguelike **Siege** with credits, repairs, rewards and seven enemy types that besiege the castle organically.

## Stories

| # | Story | Type | Status | Depends on |
|---|-------|------|--------|------------|
| 058 | Clay UI widgets | UI | Complete | — |
| 059 | Settings store and apply | Logic | Complete | 058 |
| 060 | Front-end state, Pause and Quit confirm | UI | Complete | 058, 065 |
| 061 | Title screen | UI | Complete | 058, 060, 065, 070 (Continue reads 086) |
| 062 | Settings screen | UI | Complete | 058, 059, 060 |
| 063 | Controls overlay | UI | Complete | 058, 060 |
| 064 | First-run hints | UI | Complete | 058, 059 (hints fire once 066, 071, 078, 080, 082–085 exist) |
| 065 | HUD frame per mode | UI | Complete | 058, 070 |
| 066 | Unit legend | UI | Complete | 058, 060, 071 |
| 070 | Mode setting and run seed | Logic | Complete | — |
| 071 | Unit roster as data | Logic | Complete | — |
| 072 | Units I: runner, brute, ram, sapper | Integration | Complete | 071 |
| 073 | Units II: climber and archer | Integration | Complete | 072 |
| 074 | Distraction score: an organic siege | Integration | Complete | 072 |
| 075 | Wave formations and attack sides | Integration | Complete | 071 |
| 076 | Models for the new units | Visual/Feel | Complete | 071 (names) |
| 077 | House fire look | Visual/Feel | Complete | castle-architect 050 |
| 078 | Sandbox attack | Integration | Complete | 070, 071, 075, UX 058, UX 065 |
| 079 | Sandbox extras: rewards and scenarios | Integration | Complete | 078, 083 |
| 080 | Credits and block cost | Logic | Complete | 070, UX 058, UX 065 |
| 081 | A closed wall needs a gate | Logic | Complete | UX 065 (where the refusal shows) |
| 082 | Between waves: repair, rubble, endless run | Integration | Complete | 080, UX 065 |
| 083 | Rewards: pick 1 of 3 | Logic | Complete | 080, 072, 073, UX 058, UX 065 |
| 084 | Wave generator, bosses and next-wave preview | Logic | Complete | 071, 075, UX 065 |
| 085 | Challenges every 5 waves | Integration | Complete | 082, 084, UX 065 |
| 086 | Run autosave | Integration | Complete | 080, 082, 083 |
| 087 | Siege balance pass | Config/Data | Complete | 072–086 |

Story 076 replaces the "modelled walkers" story (051) proposed for castle-architect on 2026-12-23; 051 was never written.
Screens are specified in `design/ux/front-end-screens.md` and built by UX stories 058–066: 058 widgets (first), 059 settings store, 060 front-end state and pause, 061 title screen, 062 settings screen, 063 controls overlay, 064 first-run hints, 065 HUD split per screen and mode, 066 unit legend.

## Parallel lanes (2026-12-23)

Unity locks a project folder to one editor, so each lane that needs Unity runs in its own git worktree. Run at most two worktrees beside
the main folder, and pause them while any story measures performance.

| Lane | Sequence | Where |
|---|---|---|
| Art (castle-architect) | 050 → 049 → 077 | Main folder |
| Enemies | 071 → 072 → 073 → 074 | Worktree 1 (all edit `Walker.cs` and the pathfinder) |
| Economy | 070 (done) → 058 → 065 → 080 → 082 → 083 → 086 | Worktree 2. 058 and 065 run in their own session first; 080 started early and builds its logic before its HUD part |
| UI | 059 → 060 → 061, 062, 063, 064; 066 once 071 is merged | A worktree after 065 is merged (all build on `ClayUi.cs` widgets and the HUD slots) |
| Unit models | 076 | Blender only, can start now |
| Small | 081, then 075 once 071 is merged | Worktree 2, between economy stories |
| Joins | 084, 085, 078, 079, then 087 | After the lanes meet |

**HUD slots (story 065, 2026-12-24).** `PhaseHud.cs` is gone: the right-hand HUD is `HudFrame` with one slot file per panel in
`Assets/Scripts/UI/Hud/`. Each mode story replaces its placeholder's body and keeps the file: 078 `AttackSetupSlot.cs`, 082
`BetweenWavesSlot.cs` and `EndOfRunSlot.cs`, 083 `RewardPickerSlot.cs` and `RewardsListSlot.cs`, 084 `NextWaveSlot.cs` (085 adds its
challenge row there). 080's credits chip is a new `CreditsChip.cs` (`IHudChip`, order below 100, registered with
`HudFrame.RegisterChip`), not an edit to `PhaseSlot.cs`. The File lists of 078, 083, 084 and 085 point there now. **Follow-up:** 080
(committed) and 082 (in progress) still name `PhaseHud.cs` or "the HUD": their sessions update their own File lists when they adopt
the slots. 081's refusal goes on the phase slot's cut-off chip row.

Shared file between the two worktree lanes: `Assets/Data/Waves/WaveData.json` (new keys only). Merge one lane before the other adds keys
next to the same lines.

## Decisions log (owner, 2026-12-23)

Asked one question at a time. Where the owner did not answer, the default used is marked *(default)*.

**Sandbox**
- Unlimited building. The player picks how many units of each type attack and from which sides. One attack, no waves.
- The attack ends when the keep falls, when the player presses Stop, or when every unit is dead. Then: continue from the damaged castle
  (repairs are free and only happen between attacks) or reset to the castle before the attack.
- Result: today's Review report *(default)*. Board: random or a typed seed *(default, as Siege)*.
- Extras: choose attack sides, switch any Siege reward on to test it, save a scenario (castle and attack setup).

**Units** (all seven in the first version)
- Walker (the default), runner (fast, fragile), brute (slow, armoured, many hit points), ram (strikes gates and walls only),
  climber (climbs walls of any height, slower the higher), sapper (blows up one block and dies), archer (shoots the nearest tower in range, else what blocks its route, from range;
  owner decision, balance Q&A 2026-12-24).
- Organic siege: units do not march straight to the keep. Each has a distraction score; passing near a building raises it, and every hit
  a building lands on it raises it more. Thresholds differ by type, with a small variation per unit. Past the threshold the unit turns on
  the building that tipped it, can pull nearby units along (small groups, by type), and returns to its route afterwards.
- Additions proposed and accepted with the drafts: the score fades over time; it resets after a raid, with a cooldown; each type counts
  only what it can strike (a ram counts gates and walls); randomness is seeded per wave; a small cue marks a unit changing course;
  a unit gives up on a target it cannot reach.
- Waves: one big column or several groups at once, never groups one after another.
- Fire: no mechanic. A house damaged by any enemy shows flames as its damage look; fire does not spread; a broken house is broken.

**Siege**
- Credits. Block cost = flat base × height factor ± a modifier for its current role, recalculated after every edit and shown under the
  cursor.
- Support columns are added to the price of the block that needs them. Stairs and gates are free. A gatehouse is charged when its last
  piece is placed. Moat water costs where enemies can reach it and is free where they cannot.
- A closed wall must have a gate somewhere.
- Refunds: full until the block has faced a wave (undo gives back exactly what was spent); none after.
- Damaged blocks: repair for credits, proportional to the missing health *(default)*, back to full health. Destroyed blocks: clear the
  rubble, free *(default)*, or rebuild at full price. No restore to the pre-wave castle.
- Income: a fixed amount after each wave; starting credits are a tuning value.
- Challenges every 5 waves for bonus credits ("kill every enemy in N seconds", "lose no tower", "lose no house"), on the boss waves
  *(default)*.
- Rewards: pick 1 of 3 after each wave. Rerolls cost credits; free or cheaper rerolls can be rewards. Most rewards last the run, some a
  few waves. The full list is in story 083.
- Waves never end. Unit types are introduced gradually, a boss wave comes every 5 waves, and the next wave's mix shows during Build.
- The run ends when the keep falls. Score = waves survived.
- A new random board each run; the player can type a seed. One autosave per run, written right after each wave ends (and after the reward pick and at each wave start), so quitting can never replay a bad wave.

## Later upgrades

- **Meta progression (V2)**: new rewards or starting bonuses unlocked across runs, roguelike style.
