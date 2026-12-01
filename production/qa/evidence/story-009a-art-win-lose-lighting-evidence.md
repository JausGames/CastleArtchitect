# Evidence: Story 009a — Art pass, Win and Lose lighting and grading

**Date**: 2026-12-01 · **Render**: URP 17.3, Linear colour space · **Build**: SiegePreview player · **Resolution**: 1280x720

## Retained captures (`production/qa/evidence/story-009a-art-win-lose-lighting/`)

| Image | Launch | Shows |
|---|---|---|
| `01-win.png` | `--lighting-state win --hide-hud --lighting-castle` | Win: warm golden key (~3500K) at ~35°, mid contrast, warm sand background, saturation above Build |
| `02-lose.png` | `--lighting-state lose --hide-hud --lighting-castle` | Lose: cool dusk (~7500K), low sun, grey-blue world at −40% saturation, mild vignette, dark indigo sky |
| `03-lose-damage-exempt.png` | Lose with `--siege-demo late-damage` | Lose with damage: Kiln Core / damage marks stay full red against the desaturated world (grade exemption working) |

`stamp.txt` hashes the changed files at capture time.

**Not captured:**
- No walkers are on screen in either Lose capture, because the wave is aborted when the keep falls. The walker exemption is therefore unverified.
- A real Test → Win or Test → Lose transition was not captured. Every capture forced its state.

## Distinctness (art bible §2.7)

Compared with story 009's Build, Test, Review and Menu captures:

| State | How it stands apart |
|---|---|
| Win | The only warm-golden, above-Build-saturation look |
| Lose | The only grey-desaturated world with full-colour damage |

Both are identifiable with the HUD hidden.

## Frame times (§8.3)

Measured in SiegePreview at 1280x720, with vsync off. Raw data is in `story-009a-art-win-lose-lighting/frame-times.csv`.

| State | Full stack avg ms | Full max ms | Constrained avg ms | Constrained max ms |
|---|---|---|---|---|
| Win | 0.689 | 5.52 | 0.548 | 2.87 |
| Lose | 0.705 | 3.27 | 0.550 | 2.71 |

These numbers have limits:
- They were measured without the demo castle, so they exclude the cost of the exempt redraw.
- They come from a high-end GPU, so they say nothing about a minimum-spec machine.

Each profile has its own `constrained_fallback` flag in `Assets/Data/Lighting/LightingProfiles.json`.

## Sign-off

- [x] Approved — Art direction (Win and Lose match art bible §2.4, §2.5, §2.7, §4.4) — lead, 2026-12-01
- [x] Approved — Technical (data profiles, end-state signal, Lose exemption pass, fallback flags, compiles clean) — lead, 2026-12-01

## Known gaps and deviations

- **Keep bloom:** "bloom on the keep" is a whole-frame bloom (threshold 0.75, intensity 0.9), not bloom on the keep alone, and the still does not clearly show it.
- **Rim light:** Win has no rim light, because the bible's sweeping rim is an animation.
- **Exemption mechanism:** a RenderObjects pass at AfterRenderingPostProcessing redraws layer 8 (walkers and damage marks). It has these limits:
  - The pass switches on instantly, so exempt objects pop to full colour before the grade finishes blending.
  - Edges of exempt objects can keep a graded halo.
  - Exempt objects skip bloom and the vignette.
  - The pass breaks if MSAA or upscaling is turned on later.
  - Transparent materials on exempt objects would vanish.
- **Story 010 dependency:** story 010's damage visuals must call `GradeExempt.Assign` to keep the exemption.
- **Out-of-list changes:** `SiegeDirector.cs` (end-state event, late-damage demo), `Walker.cs` and `HealthDamageView.cs` (exempt layer) are outside the story's listed files.
- **Player hangs:** the preview player intermittently hangs at startup. Killing it and retrying cleared it each time.

## Deferred

- The feel of the Win and Lose blends, and of the exemption pop, needs a playtest of a real game end.
