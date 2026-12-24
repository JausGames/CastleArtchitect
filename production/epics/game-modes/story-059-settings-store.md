# Story 059: Settings store and apply

> **Epic**: game-modes
> **Status**: In Progress
> **Layer**: Foundation
> **Type**: Logic
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-24

## Context

**Spec**: `design/ux/front-end-screens.md`, "Settings" wireframe, "Data Requirements" (settings values, seen-hint flags), "Events Fired"
(`SettingsChanged`, `HintShown`, `HintDismissed`), Open Question 1 (AO default Full, owner 2026-12-23)
**Builds on**: story 058 (`ClayUi.UserScale`, `ReduceMotion`), `StateLightingController` (quality, SSAO feature), `OrbitCamera`
(`_orbitSensitivity` 0.16, `_zoomSensitivity` 0.2)
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW

**Goal:** the player's settings are stored, survive a restart, and apply live to the UI scale, reduce motion, camera speeds and ambient
occlusion. There is no screen in this story; 062 adds it.

## Scope

**In:**
- A defaults data file, `Assets/Data/UI/SettingsDefaults.json`, documented in a `.md` beside it: UI scale 100 % (allowed 100/125/150),
  ambient occlusion Full (Full/Soft/Off), orbit speed and zoom speed 100 % (50–200 %), reduce motion off, first-run hints on.
- A player settings file in `Application.persistentDataPath`, read at launch, written on each change. A missing or broken file falls back
  to the defaults and logs why; unknown keys are ignored, missing keys take the default.
- Seen-hint flags: one per hint id, including one per unit type (`unit-<id>`); "Show again" clears them all.
- A `SettingsStore` (plain class, injectable, no singleton) with typed get/set, `RestoreDefaults()` and a `SettingsChanged(key)` event.
- Apply on change and at launch:
  - UI scale → `ClayUi.UserScale`;
  - reduce motion → `ClayUi.ReduceMotion`;
  - orbit and zoom speed → new setters on `OrbitCamera` (the percentage multiplies the serialized base);
  - ambient occlusion → a new AO strength method on `StateLightingController`: Full is today's look, Soft a lower intensity from the
    lighting data, Off disables the SSAO feature. Under Constrained quality AO is forced Off and reported as locked (spec States:
    "Off (set by quality)").
- Launch arguments override for captures without touching the file: `--ui-scale <100|125|150>`, `--reduce-motion` (058's gallery argument, now read everywhere), `--ao <full|soft|off>`.

**Out:** the Settings screen (062); hint triggers (064); colourblind mode (its slot stays reserved in Comfort); audio and key rebinding
(out of scope in the brief).

## Acceptance Criteria

- [ ] AC-1 With no settings file, every value equals `SettingsDefaults.json`; AO is Full.
- [ ] AC-2 A value set, then a restart, reads back the same (EditMode test with a temp folder injected in place of
  `persistentDataPath`).
- [ ] AC-3 A broken file, a missing key, an unknown key and an out-of-range value each fall back as described and log why (unit tests).
- [ ] AC-4 `RestoreDefaults` returns every value to the data file and keeps seen-hint flags unless "Show again" is used (unit test).
- [ ] AC-5 Changing each setting raises `SettingsChanged` once with its key, and the listener applies it the same frame: UI scale,
  reduce motion, camera speeds and AO (unit tests for the store; a log line per apply in a run).
- [ ] AC-6 AO Full, Soft and Off are visibly different on the same board (three captures with `--ao`); under Constrained quality the
  store reports AO as locked Off.
- [ ] AC-7 Orbit and zoom at 50 % and 200 % change the camera speed by that factor (unit test on the multiplier).

## Dependencies

- Depends on: 058 (`UserScale`). Unlocks: 062 (Settings screen), 064 (seen-hint flags).

## Files

- Assets/Data/UI/Resources/SettingsDefaults.json (new; in Resources/ so it loads before the first scene, owner 2026-12-24)
- Assets/Data/UI/SettingsDefaults.md (new)
- Assets/Scripts/UI/Settings/SettingsStore.cs, SettingsDefaults.cs, SettingsStorage.cs, SettingsLaunchOverrides.cs, SettingsApplier.cs, SettingsBoot.cs (new)
- Assets/Scripts/View/StateLightingController.cs (SetAmbientOcclusion, AmbientOcclusionLocked)
- Assets/Scripts/View/LightingProfile.cs (AmbientOcclusionStrength, SsaoSoftIntensity)
- Assets/Data/Lighting/LightingProfiles.json and .md (ssao_soft_intensity 0.5)
- Assets/Scripts/Camera/OrbitCamera.cs (SetOrbitSpeedPercent, SetZoomSpeedPercent, OrbitSensitivity, ZoomSensitivity)
- Assets/Tests/EditMode/UI/Editor/SettingsStoreTests.cs (22 tests), SettingsApplyTests.cs (13 tests)
- production/qa/evidence/story-059-settings-store/ (AO captures, logs, test results, stamp)

## Test Evidence

**Story Type**: Logic
**Required evidence**: EditMode tests in `Assets/Tests/EditMode/UI/Editor/`; three AO captures (Full, Soft, Off) in
`production/qa/evidence/story-059-settings-store/`

**Status**: [ ] Not yet created
