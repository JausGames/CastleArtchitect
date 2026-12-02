# Story 027: Save/load and blueprints

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 25, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] **Save** (Ctrl+S) writes the castle to a JSON file under `Application.persistentDataPath/castles/`: grid seed and settings, every block (quad, level, type, colour) and the keep cell, with a format version
- [ ] **Load** (Ctrl+O) shows a clay-tile list of saved castles with a thumbnail captured at save time, and replaces the current castle; the load is one undo step
- [ ] Loading a file with a different grid seed or an unknown format version is refused with a clear message; a newer minor version loads what it can
- [ ] Derived state (columns, gates, stairs, keep storeys) is not saved; it is recomputed on load, so a loaded castle looks identical to the saved one
- [ ] **Blueprints**: a box selection (story 024) can be saved as a named blueprint and pasted from a blueprint list
- [ ] Round-trip test: save, load and compare every block and every derived column/gate for three castles, including the 3-tier aqueduct
- [ ] Retained screenshots: the load list and a castle before save and after load

---

## Implementation Notes

- Reuse `CastleSnapshot` as the in-memory shape
- Never write outside `persistentDataPath`; validate input lengths when loading

---

## Out of Scope

- Cloud saves
- Sharing castles online
- More than one map (brief out of scope)

---

## Files

- Assets/Scripts/Building/CastleSnapshot.cs
- Assets/Scripts/Building/CastleSaveFile.cs (new)
- Assets/Scripts/UI/SaveLoadPanel.cs (new)
- Assets/Tests/EditMode/Building/SaveLoadTests.cs (new)

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Integration
**Required evidence**: Round-trip tests and retained screenshots in `production/qa/evidence/story-027-save-load-blueprints/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-024-painting-tools.md`
- Unlocks: none
