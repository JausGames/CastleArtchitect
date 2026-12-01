# Story 010: Art pass — siege visuals

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-01

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 10
**Visual source**: `design/art/art-bible.md` §1.2, §3.2, §3.3, §4.1–§4.3, §4.6, §5, §6

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

*From the brief's MVP feature 10 and goal ("the player can point to the part of the castle that let it [break through]"):*

- [ ] The basic walker is a Siege Indigo `#2E3A8F` rounded pebble body with a single spike helmet, leaning 10–15° forward, ~0.35–0.5 of wall height, flat on the board (§3.3, §5)
- [ ] Walkers move with a stiff rocking waddle (~±8° roll), squash-and-recoil when hit, and tip over and stay down until Review when defeated; no faces beyond at most one Chalk eye-slit (§5)
- [ ] A walker is identifiable at ~24 px tall on screen at the far camera (~6 units) (§3.3)
- [ ] Tower fire and projectiles are Ember Gold `#FFB43C` emissive with a motion trail (§4.3)
- [ ] Damage shows in three tiers (chip, crack, breach) that change the piece outline and expose Kiln Core `#8C2A1C`; during Test, cracks have the `#E8622C` rim, which turns off in Review (§1.2, §3.2, §4.3)
- [ ] Rubble aprons fall on the side the attack came from; scorch marks appear only where a tower fired (§6)
- [ ] After a wave, the breach location can be pointed to from the overhead Review view without UI (brief goal)
- [ ] Test and Review screenshots pass a greyscale check and deuteranopia/protanopia/tritanopia simulation per §4.6

---

## Implementation Notes

- Walker gameplay (pathing, attack) comes from story 004/005; towers from 007; health and breaches from 006. This story only changes how they look.
- Other walker archetypes in §3.3 are reserved for later and are not built here.
- Colour-blind mode (§4.6) and enemy/damage audio cues are separate follow-ups, not part of this story.

---

## Out of Scope

- Story 009: per-state lighting
- Story 011: UI/HUD (wave counts, damage report text)
- Fast, heavy and ranged walker archetypes (reserved, §3.3)

---

## Files

- Assets/Scripts/Siege/SiegeLookSettings.cs
- Assets/Scripts/Siege/WalkerVisual.cs
- Assets/Data/Siege/SiegeLookData.json
- Assets/Data/Siege/SiegeLookData.md
- Assets/Scripts/Siege/Walker.cs
- Assets/Scripts/Siege/WaveSpawner.cs
- Assets/Scripts/Siege/SiegeDirector.cs
- Assets/Scripts/Siege/TowerFireController.cs
- Assets/Scripts/Siege/HealthDamageView.cs
- Assets/Scripts/TileSolver/CastleVisualStyle.cs
- Assets/Scripts/Siege/Editor/SiegePreviewBuild.cs
- Assets/Data/Waves/WaveData.json
- Assets/Data/Waves/WaveData.md

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

**Story Type**: Visual/Feel
**Required evidence**: retained Test and Review screenshots (normal, greyscale and colour-blind simulations) in `production/qa/evidence/story-010-art-siege-visuals/`, plus sign-off in `production/qa/evidence/story-010-art-siege-visuals-evidence.md`. Automated tests waived at `qa.level: minimal`.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-004-enemy-pathfinding.md`, `production/epics/castle-architect/story-005-phases-wave-spawner.md`, `production/epics/castle-architect/story-006-health-win-lose.md`, `production/epics/castle-architect/story-007-auto-firing-towers.md`, `production/epics/castle-architect/story-008-art-palette-materials.md`
- Unlocks: None

## Completion Notes
**Completed**: 2026-12-01
**Criteria**: 6/8 passing (criterion 2 DEFERRED to a playtest: waddle, squash, tip-over; criterion 7 is staged by the `breach-review` demo, not reached in live play)
**Deviations**: Closed with the Visual/Feel sign-off file `production/qa/evidence/story-010-art-siege-visuals-evidence.md` missing: the user chose to close anyway. Spike helmet not readable at the far camera and walkers 19–22 px at 720p (30–32 px at 1080p), accepted by the user. Out of scope changes: `SiegePreview.unity`, `TowerShotPreview.mat`, `WalkerPreview.mat`, `TileSolverPreview.unity`. Open engine advisories: crack-rim `_EMISSION` variant survives in the player only because `TowerShotPreview.mat` uses the same shader keyword; the shared round-column mesh's top face points down.
**Test Evidence**: retained screenshots in `production/qa/evidence/story-010-art-siege-visuals/` (waived automated tests at qa.level minimal); sign-off file not written
**Reviewed by**: self, no independent review

## Calls beyond the design
- Walker 0.18 units tall, width 0.6 of height, spike 0.4 of height, lean 12°, waddle 3 steps/s, hit squash 0.3 over 0.18 s, fall 0.4 s, fallen walkers cleared when Review starts (`Assets/Data/Siege/SiegeLookData.json`, `Assets/Data/Waves/WaveData.json`) · kept 2026-12-01
- Shot trail 0.2 s, shot glow 1.0 (`SiegeLookData.json`, `Assets/Scripts/Siege/Editor/SiegePreviewBuild.cs`) · kept 2026-12-01
- Crack rim glow 0.5, crack tier only; rubble apron 14 chunks over 60°, with a staged side for blocks nothing struck; scorch one dark streak per tower, width 0.6, laid on its first shot, not cleared by restore-castle; `breach-review` demo (`SiegeLookData.json`, `HealthDamageView.cs`, `TowerFireController.cs`, `SiegeDirector.cs`) · kept 2026-12-01
