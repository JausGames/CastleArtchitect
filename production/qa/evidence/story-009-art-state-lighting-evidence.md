# Evidence: Story 009 — Art pass, per-state lighting and grading

**Date**: 2026-11-30 · **Render**: URP 17.3, Linear colour space · **Build**: SiegePreview player, `--lighting-state <id> --hide-hud --lighting-castle` · **Resolution**: 1280x720

## Retained captures (`production/qa/evidence/story-009-art-state-lighting/`)

| Image | Shows |
|---|---|
| `01-build.png` | Build: warm-neutral key (~4800K) at ~50°, soft low-contrast shadows, light-blue background, demo castle ring with houses |
| `02-test.png` | Test: low warm key (~3800K) at ~20°, cool fill, long hard shadows reading as dark negative space, indigo sky, world −15% saturation |
| `03-review.png` | Review: cool (~6000K), near top-down, almost shadowless, bloom and emissives off, grey-blue background |
| `04-menu.png` | Menu/Gallery: studio three-point lighting, dark `#2A2420` backdrop falloff around the bevelled plinth |

`stamp.txt` hashes the changed files at capture time.

Every capture forced its state with `--lighting-state`. No real Build → Test → Review phase switch was captured.

## Distinctness (art bible §2.7)

All four states are identifiable with the HUD hidden.

- **Test** is the strongest: raking light, long shadows, indigo sky.
- **Menu** is identified by its dark backdrop.
- **Review** is the closest to Build. It differs mainly by the missing shadows and a cooler, olive-tinted ground.

## Frame times (§8.3)

The run used SiegePreview at 1280x720, vsync off, no frame cap, a 1.5 s warm-up and 5 s per state, with a static demo castle on an RTX 5070 Ti. The raw data is in `story-009-art-state-lighting/frame-times.csv`.

| State | Full stack avg ms | Full max ms | Constrained avg ms | Constrained max ms |
|---|---|---|---|---|
| Build | 0.725 | 3.03 | 0.652 | 7.19 |
| Test | 0.727 | 2.05 | 0.654 | 7.54 |
| Review | 0.728 | 1.96 | 0.654 | 4.62 |
| Menu | 0.736 | 8.85 | 0.650 | 7.16 |

What the frame times cover:
- **Full stack:** SSAO, bloom, vignette, colour grading and soft shadows.
- **Constrained:** SSAO off, grading and bloom only.
- **Menu:** timed in the siege scene, not the gallery.
- **Scene size:** the scene is tiny and the GPU is high end, so these numbers say nothing about a minimum-spec machine. Profile there before switching any state to the constrained fallback.
- **How to switch:** set `constrained_fallback` per state, or `quality` globally, in `Assets/Data/Lighting/LightingProfiles.json`.

## Sign-off

- [x] Approved — Art direction (each state matches art bible §2.1–§2.3, §2.6, §2.7, §4.4) — lead, 2026-11-30
- [x] Approved — Technical (data-driven profiles, smooth blending, fallback switchable without code, compiles clean) — lead, 2026-11-30

## Known gaps and deviations

- **Menu grid lines:** "no grid lines" is only partly met. The ground grooves are hidden as lines but still show as shaded geometry.
- **Walker saturation:** the grade covers the whole frame, so Test's −15% also greys the walkers. This was accepted, and the agent exemption is deferred to story 010 or 009a.
- **Emissives:** "emissives off" in Review is a hook (`EmissivesEnabled` / `EmissivesChanged`). Nothing in the built world glows yet.
- **AO in the fallback:** there is no baked or vertex AO, so the constrained fallback only turns SSAO off.
- **Engine advisories:**
  - The SSAO toggle mutates the shared renderer asset at runtime.
  - The Volume components created at runtime are never destroyed.
  - The soft-shadow prefilter flags have not been checked in a player build.
  - The build helper writes the internal `m_RendererFeatures` field.

## Deferred

- The feel of the state blends (rate 4/s) needs a playtest during real phase changes.
