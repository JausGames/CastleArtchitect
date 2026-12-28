# Story 085: Challenges every 5 waves

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-28

## Context

**Brief**: `design/game-brief.md` item 41; decisions log in `EPIC.md` ("Siege")
**Builds on**: story 082 (income), 084 (boss waves), 077 (burning houses read clearly)
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW

**Goal:** every boss wave carries an optional challenge that pays bonus credits.

## The rule

- On each boss wave (every 5 waves) one challenge is drawn, seeded per run, and shown with the next-wave preview.
- Starting list: kill every enemy within N seconds; lose no tower; lose no house. Values are settings.
- Met: `challenge_bonus` credits paid with the wave's income, and the Review report says so. Missed: nothing lost.

## Acceptance Criteria

- [ ] AC-1 Each challenge is unit-tested for met and missed on staged waves.
- [ ] AC-2 The challenge shows during the Build before the boss wave and in the Review after it.
- [ ] AC-3 Bonus credits are paid exactly once.
- [ ] AC-4 Deterministic for a run seed.

## Dependencies

- Depends on: 082, 084, UX story 065 (HUD split). Unlocks: 087.

## Files

- Assets/Scripts/Siege/BossChallenge.cs (new: ChallengeKind, ChallengeResult, BossChallenge: draw, watch, settle once)
- Assets/Scripts/Siege/ChallengeDemoStage.cs (new: --challenge-demo evidence stage)
- Assets/Scripts/Siege/SiegeDirector.cs (NextChallenge, LastChallenge; fixed at Test, settled with the wave pay, saved in Review)
- Assets/Scripts/Siege/RunRewards.cs (WaveRewardPay.Pay settles the challenge before the income and interest)
- Assets/Scripts/Siege/RunAutosave.cs (format 2: the challenge result of a Review save)
- Assets/Scripts/Building/EconomySettings.cs (challenges block: kill_seconds, bonus)
- Assets/Data/Siege/EconomyData.json, Assets/Data/Siege/EconomyData.md (challenges block)
- Assets/Scripts/UI/Hud/NextWaveSlot.cs (challenge row)
- Assets/Scripts/UI/Hud/PhaseSlot.cs (Review report line)
- Assets/Tests/EditMode/Siege/Editor/ChallengeTests.cs (new, 31 tests)
- Assets/Tests/EditMode/Siege/Editor/RunAutosaveTests.cs (format 1 refused as older)

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: EditMode tests; screenshots of a challenge in the preview and in Review, in
`production/qa/evidence/story-085-challenges/`

**Status**: [x] Created (EditMode 1014/1014 in `editmode.xml`; six screenshots; three demo logs)

## Completion Notes
**Completed**: 2026-12-28
**Criteria**: 4/4 passing
**Deviations**: ADVISORY: the challenge wording is fixed English in `NextWaveSlot.cs` and `PhaseSlot.cs` (no localization yet, as in 084). ADVISORY: 720p at 150 % UI scale was not shot, so the taller next-wave panel is unchecked there
**Test Evidence**: `production/qa/evidence/story-085-challenges/` (the automated test is waived at qa.level minimal; 31 tests written anyway in `Assets/Tests/EditMode/Siege/Editor/ChallengeTests.cs`, as AC-1 asks)
**Reviewed by**: self, no independent review

## Calls beyond the design
- A met challenge pays 100 credits (the balance review's figure), the same for all three (`EconomyData.json`) · kept 2026-12-28
- The kill time is 45 s on every boss wave, for story 087 to tune (`EconomyData.json`) · kept 2026-12-28
- A kill exactly on the limit counts; a sapper that blows up, a ram that gives up or a unit that never spawns means not every enemy was killed (`BossChallenge.cs`) · kept 2026-12-28
- Lost means a tower or house standing at Test start is gone at wave end; a house that only turns into a wall is not lost; a burned house is a destroyed one (`BossChallenge.cs`) · kept 2026-12-28
- The drawn challenge can move during Build when the last tower or house is removed or a first one is built; it is fixed when Test starts (`BossChallenge.Draw`, `SiegeDirector.NextChallenge`) · kept 2026-12-28
- The challenge shows in Build and Review, not during the wave; no line on the run-over screen; gold star when open or met, grey when missed (`NextWaveSlot.cs`, `PhaseSlot.cs`) · kept 2026-12-28
- Wording: "CHALLENGE", "+100 credits", "Lose no tower", "Lose no house", "Kill every enemy within 45 s", "Challenge met: +100 credits", "Challenge missed" (`NextWaveSlot.cs`, `PhaseSlot.cs`) · kept 2026-12-28
