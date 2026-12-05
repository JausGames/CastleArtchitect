# Story 027: Save/load and blueprints

> **Epic**: castle-architect
> **Status**: Superseded by story 035
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Superseded. The vertex save format (035) replaces the cell format.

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
- Assets/Tests/EditMode/Building/SaveLoadTests.cs (new) — placed in `Assets/Tests/EditMode/Building/Editor/`, see below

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

## Implementation Notes (as built, 2026-12-02)

- `Assets/Scripts/Building/CastleSaveFile.cs` (new): the pure save format and its validation.
  - `ISaveFileStore` (injected file I/O) and `DiskSaveFileStore`, rooted at `Application.persistentDataPath`. Every path
    is resolved under that root and refused if it is rooted or would leave it. Writes go to a `.tmp` beside the file
    first.
  - `GridIdentity`: grid seed and every `GridSettings` value, the region position, the quad count and
    `GridData.ComputeChecksum()`.
  - `CastleSaveFile`: format `1.0` (`format_major` / `format_minor`). `castles/NAME.json` holds the board identity, the
    keep cell and every other block (quad, level, type, colour), sorted level then quad; `castles/NAME.png` is the
    thumbnail. `blueprints/NAME.json` holds clipboard entries (offset x/z from the copy's centre, level offset, type,
    colour). Derived state is never written.
  - Load validation: file size cap (4 MB) checked before reading. Refused when damaged, the wrong kind (castle vs
    blueprint), another major version, another seed, another board shape (quad count or checksum), a keep off the
    board, or more entries than the board holds (blueprints: more than one paste places). Per-block problems (off the
    board, above the level cap, unknown or over-long type, the keep type, colour outside 0–3, duplicate cell, on the
    keep) are skipped and counted, and the player is told how many. A newer minor version loads with a note. Names are
    sanitised to letters, digits, space, `-`, `_`, at most 40 characters, never a Windows device name; a listed file is
    only loaded if its name is a plain sanitised name with the `.json` extension.
  - Load = `CastleState.Restore(snapshot)`: one undo step; columns and gates are re-derived by the castle (the support
    solver depends on occupancy alone, lowest quad index first, so build order does not matter).
- `Assets/Scripts/Building/CastleSnapshot.cs`: doc comment (it is the in-memory shape of a save) and `Count`.
- `Assets/Scripts/Building/BuildTools.cs`: `BuildClipboard.Load(entries, maxCells)` fills the clipboard from a blueprint.
- `Assets/Scripts/Building/BlockPlacementController.cs` (minimal): `EditingAllowed` getter, `PasteBlueprint(entries)`
  (loads the clipboard and starts a normal Ctrl+V paste), two help lines (`HelpLines` 13 → 15).
- `Assets/Scripts/UI/SaveLoadPanel.cs` (new): the clay-tile UI. Ctrl+S: save dialog (name field, "replaces the saved
  one" when the name exists, Enter or Ctrl+S saves, Esc cancels); captures a 320×180 thumbnail by rendering the main
  camera into a RenderTexture. Ctrl+O: centred modal with Castles / Blueprints tabs (Tab switches), 2×3 tiles per page
  (thumbnail, name, date, block count), Previous / Next, Close. Clicking a castle loads it (a refusal shows in the panel,
  which stays open); clicking a blueprint closes the panel and starts the paste. Ctrl+B saves the current box selection
  as a named blueprint. A bottom-centre note confirms each result.
- `Assets/Scripts/UI/PhaseHud.cs`: ignores Enter while the panel is up, so Enter saves instead of starting the wave.
- `Assets/Tests/EditMode/Building/Editor/SaveLoadTests.cs` (new): 19 EditMode tests on an in-memory store. Round trips
  of three castles (walled court with a gate, long overhang with columns, 3-tier aqueduct) compare every block, the keep,
  every column and every ground gate; load is one undo step; listing and thumbnails; refusals (seed, board shape, major
  version, damaged or foreign text, too many blocks, keep off the board, paths outside the folder); partial loads (newer
  minor, invalid blocks); name sanitising; blueprint round trip and refusals.

## Calls beyond the design

1. **Test location**: the story lists `Assets/Tests/EditMode/Building/SaveLoadTests.cs`; the file is in
   `Assets/Tests/EditMode/Building/Editor/` like the other EditMode tests, because the project has no assembly
   definitions and only an `Editor` folder compiles into the assembly that references NUnit.
2. **Grid seed source**: `GridRenderer` keeps its `GridSettings` private and `Grid*` files are off-limits this wave
   (story 028), so the panel reads `_settings` and `_regionPosition` by reflection. If that ever fails, the save still
   carries the board checksum and the load compares that. Refusals: another seed → "built on another map (seed …)"; same
   seed but another quad count or checksum → "a board of a different shape". The other settings are saved but not
   compared on their own (the checksum covers them).
3. **Keys**: Ctrl+S save, Ctrl+O load list, Ctrl+B save the selection as a blueprint (B alone is the Box tool).
   Blueprints are pasted from the Blueprints tab of the Ctrl+O list.
4. **Names**: castles and blueprints are named in a small dialog (default "My castle" or the last saved / loaded name;
   "Blueprint N"). Saving under an existing name replaces that file; the dialog says so before you confirm. No delete or
   rename in this story.
5. **Blueprints are board-independent**: they store offsets like the clipboard and paste by nearest quad, so they carry
   no grid seed and work on any map. They have no thumbnail (an Action stamp stands in).
6. **Unknown block types and bad colours** are skipped (counted, reported) rather than refusing the castle: the "loads
   what it can" behaviour. A keep off the board refuses the load (there must be exactly one keep).
7. **No support check on load**: a hand-edited file may hold blocks the placement rules would refuse; they are restored
   as written and the support solver adds columns as usual. Only bounds, types, colours and duplicates are validated.
8. **Building pauses while the panel is up** (`SetEditingAllowed(false)`, resumed one frame after closing so the Esc or
   Enter that closed it does not reach the Build tools or the phase panel). It only opens in Build / Review with no end
   screen; if the wave starts underneath it, it closes.
9. **The panel is attached at runtime** (`RuntimeInitializeOnLoadMethod`) to the object carrying the
   `BlockPlacementController`, so no scene or scene-build script changed. `Configure(...)` exists for editor-built
   scenes.
10. **Thumbnail** = the main camera rendered into a 320×180 RenderTexture (no IMGUI; hover ghosts are hidden while the
    panel is up). If the render throws, the castle saves without one.
11. **UI rules not met, as elsewhere in the project**: strings are hard-coded English (no localisation system exists yet),
    input is keyboard and mouse only (no gamepad support exists yet), and the panel restores a castle snapshot directly
    (`CastleState.Restore`), as `SiegeDirector.RestoreCastle` does.

## Testing still needed

Nothing was compiled or run (owner's rule for this wave: code only). All of these need a Unity compile and a run:

- [ ] Compiles in Unity 6000.3.10f1 with no errors or new warnings
- [ ] `SaveLoadTests` (19 EditMode tests) pass in the Test Runner
- [ ] Ctrl+S opens the save dialog; typing a name works (letters do not trigger Build tools); Enter saves; the file and
      thumbnail appear in `persistentDataPath/castles/`; the note confirms
- [ ] In the Unity Editor, Ctrl+S in Play mode does not also trigger the editor's Save Scene (else rebind)
- [ ] Thumbnail capture works in URP via `Camera.Render()` into a RenderTexture (no errors; image matches the view)
- [ ] Ctrl+O shows the clay-tile list with thumbnails, dates and block counts; paging and Tab work; Esc closes
- [ ] Loading replaces the castle; Ctrl+Z restores the previous castle in one step; columns, gates, stairs, keep storeys
      and the tile view look identical after load
- [ ] A file with another seed or a hand-edited `format_major` is refused with its message; a newer `format_minor` loads
- [ ] Ctrl+B saves a box selection as a blueprint; choosing it in the Blueprints tab starts a paste ghost; a click places
      it as one undo step; Esc cancels
- [ ] Enter in the dialog never starts the wave; the panel cannot open during Test or on an end screen
- [ ] The two new help lines fit the 340 px help panel at 1080p
- [ ] Retained screenshots in `production/qa/evidence/story-027-save-load-blueprints/`: the load list, and a castle
      before save and after load

## Questions for the owner

1. Keys Ctrl+S / Ctrl+O / Ctrl+B: OK? (Ctrl+S may clash with the Unity Editor's Save Scene in Play mode.)
2. Saving under an existing name replaces it after the dialog warns. Do you want delete / rename in the list?
3. Blueprints carry no grid seed and paste on any board. OK, or should they be board-bound too?
4. Unknown block types and bad entries are skipped with a count rather than refusing the castle. OK?
5. `GridRenderer`'s settings are read by reflection. May a later story (after 028 merges) add public `Settings` /
   `RegionPosition` getters to `GridRenderer` so the reflection can go?
6. Should blueprints get a thumbnail too (a camera shot framed on the selection)?
