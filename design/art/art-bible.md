# Art Bible: Castle Architect

> **Status**: Draft
> **Owned By**: art-director
> **Last Updated**: 2026-12-14 — §8.4 extended to stacked walls and undersides (story 043); look approved by the owner. Earlier: 2026-12-13, §8.1 and new §8.4 for authored wall modules (story 042); 2026-12-02, building-tool expansion (stories 014, 021, 022, 028, 029, 030)
> **Art Director Sign-Off (AD-ART-BIBLE)**: SKIPPED 2026-11-30 — solo mode

`/art-bible` writes these nine sections in this order and replaces each
section's `[To be designed]` line as that section is approved. A section still
holding its placeholder is incomplete; a later run fills only those.

## 1. Visual Identity Statement

**Identity anchor:** *Fired-Clay Diorama*

**Visual rule:** The silhouette tells you what a piece is; colour tells you what is happening to it.

- If the player can only tell a piece's form (wall, house, tower, gate) by its colour, the shape needs fixing.
- If something changes during a siege but doesn't change colour or value, the colour isn't doing its job.

### 1.1 Shape Is the Language
*Serves: the pitch, "watch it assemble itself... from the shape you paint"*

- Each solver form has its own outline at every camera distance: walls are crenellated and long, houses are roofed masses, towers are tall with a cap, gates are an arched gap.
- Detail sits inside the silhouette, never on its edge.
- Bevels are chunky and edges are softened, so every block reads as one hand-made piece.
- **Design test:** when a detail competes with a form's outline at the far camera distance (~6 units), simplify or flatten the detail until the outline wins.

### 1.2 Quiet World, Loud Stakes
*Serves: "calm and toylike while building; tense while watching the siege"*

- The built world uses a narrow, warm, low-saturation palette: stone, plaster, terracotta, timber, muted ground.
- High saturation and strong hue contrast belong only to things that change during Test: enemies, projectiles, tower fire, damage and breaches.
- Enemies differ from the ground in value as well as hue, so they read in greyscale and for colour-blind players.
- After a siege, damage shows as chipped and cracked blocks that expose a raw inner material of a clearly different value, scannable from overhead.
- **Design test:** when it's unclear whether something gets saturated colour, ask whether it changes during Test. If not, desaturate it.

### 1.3 A Toy You Could Hold
*Serves: "calm and toylike while building" (and the break from Tiny Glade)*

- The look comes from made objects: matte fired clay, painted wood, a slightly hand-glazed surface. It does not come from painterly nature.
- Softness comes from material and light (warm key light, gentle ambient occlusion, rounded edges), not from foliage, pastel washes or haze.
- Trees (story 030) are toy-set trees: a chunky fired-clay or painted-wood crown on a short trunk, one rounded mass, no leaf detail. They read as pieces from the same box as the castle, not as nature.
- The ground is a tabletop for the diorama, not a landscape.
- **Design test:** when choosing between a realistic or organic detail and a chunky simplification, pick the one that looks carved or fired as part of a toy set.

## 2. Mood & Atmosphere

**Rule for every state:** the built world never changes material. Only light, grade and the moving agents change. A screenshot from each state must be identifiable with the HUD hidden.

### 2.1 Build
- **Emotional target:** absorbed, unhurried making. The feeling of rearranging pieces on a desk on a free morning.
- **Lighting:** warm-neutral key (~4800K), sun high (~50° up, front-left of the default camera), soft shadows, low contrast, generous ambient fill, gentle AO.
- **Descriptors:** settled, tactile, airy, inviting.
- **Energy:** low (2/5).
- **Mood carriers:** the Chalk hover ghost "breathes" (slow 2 s alpha pulse). Pieces settle into place with a small squash. No agents move; the world is still.

### 2.2 Test (siege running)
- **Emotional target:** held breath. You watch your design get stress-tested and can't step in. The stakes are clear, not frightening.
- **Lighting:** low raking sun (~20° up, ~3800K warm key) against a cool fill (~8000K). High contrast and long shadows, so wall gaps and gate arches read as dark negative space. World saturation −15% so the agents pop.
- **Descriptors:** taut, raking, watchful, kinetic.
- **Energy:** high (4/5), building with each wave.
- **Mood carriers:** long tower shadows sweep the ground. Ember Gold tracers. Siege Indigo walkers enter from the board edge. Kiln Core cracks open on struck pieces.

### 2.3 Review (post-wave damage)
- **Emotional target:** sober reflection, like a debrief: "here is what happened." Calm again, but not Build.
- **Lighting:** overcast and diffuse, neutral-cool (~6000K), near top-down. Low contrast and minimal shadows, so no damage hides in shade. Saturation returns; Ember emissives are off.
- **Descriptors:** still, clinical, honest, dusty.
- **Energy:** very low (1/5).
- **Mood carriers:** slow drifting dust motes over damaged cells. Kiln Core exposure is the highest-contrast element on screen. Rubble chunks sit where they fell.

### 2.4 Win
- **Emotional target:** earned pride. The toy you made held.
- **Lighting:** warm golden glow (~3500K), sun rising back to ~35°. Mid contrast, soft bloom on the keep.
- **Descriptors:** radiant, proud, warm, celebratory.
- **Energy:** medium-high (3/5), a short burst that then settles.
- **Mood carriers:** the keep pennant unfurls. A rim light sweeps along the walls that held. Saturation +10% over Build, the only time it goes above.

### 2.5 Lose
- **Emotional target:** deflated. The toy got knocked over. Disappointment that invites a retry, not grief.
- **Lighting:** light drains to cool dusk (~7500K), sun drops toward the horizon, mild vignette. World −40% saturation, except Kiln Core and Siege Indigo.
- **Descriptors:** hushed, drained, toppled, cooling.
- **Energy:** low and falling (2/5 → 1/5).
- **Mood carriers:** the breach at the keep keeps full colour while everything else greys. Walkers freeze in place, like toys left mid-pose.

### 2.6 Menus / Gallery
- **Emotional target:** curatorial pride, like finished models in a display case.
- **Lighting:** studio three-point (~5000K), soft key, rim light separating the model from a backdrop that falls off to dark at the tabletop edge.
- **Descriptors:** displayed, polished, quiet, collectible.
- **Energy:** low (1/5).
- **Mood carriers:** the diorama sits on a visible bevelled plinth. Slow turntable orbit. No grid lines.

### 2.7 Distinctness check

| State | Key temp | Sun elevation | Contrast | Saturation vs Build |
|---|---|---|---|---|
| Build | 4800K | 50° | Low | 0 |
| Test | 3800K key / 8000K fill | 20° | High | −15% world |
| Review | 6000K | ~top-down, diffuse | Very low | 0, emissives off |
| Win | 3500K | 35° | Mid | +10% |
| Lose | 7500K | ~5° | Mid, vignette | −40% (agents and damage exempt) |
| Menu | 5000K studio | n/a | Mid, rim | 0 |

## 3. Shape Language

### 3.1 Core principles
- **Outline before detail** (1.1). Each piece type owns one primitive silhouette. Detail is carved inside the outline and never breaks it. Test: at ~6 units, or flat-filled black at 32 px, every piece type can be named.
- **Rounded built world, pointed threat** (1.2 + feel line). Everything the player builds uses bevelled, rounded-rectangle masses: holdable, safe, toylike. Everything that attacks leans forward and carries one point or wedge. The calm/tense split is drawn into the geometry before colour is added.
- **Chunky over fine** (1.3). Bevel radius ≥ 8% of the piece's shortest dimension. No feature thinner than ~0.05 units. Nothing reads as filigree; a piece should look like it could survive being dropped.
- **Horizontal = protection, vertical = importance.** Walls and houses spread low and long. Towers and the keep rise. The eye climbs to what matters.

### 3.2 Building silhouettes

| Piece | Primitive | Signature trait | Communicates |
|---|---|---|---|
| Wall | Long low box | Square crenel rhythm along the top | Barrier, steadiness |
| House | Box + pitched roof | Triangle roof mass with a visible rim | Shelter, the life you protect |
| Tower | Tall cylinder/octagon | Cap (cone or crenellated crown) wider than the shaft | Watchfulness, active defence |
| Gate | Wall with an arch void | Round-arch negative space | Passage, vulnerability |
| Keep (hero) | Stepped stack on one grid point, wide stepped foot | Tallest point on the board + unique cap and pennant | Goal, the thing that must not fall |

- The keep stays the tallest silhouette. Tower cap height is capped below the keep's shoulder line.
- Damage changes the outline (chipped crenels, a broken roof plane, a rubble apron), so state stays readable without colour.

### 3.3 Enemy walker silhouettes
- **Shared grammar:** compact, rounded-pebble body (still toys), forward lean of ~10–15°, one hard point per archetype. Feet or base sit flat on the board; no floating.
- **Scale:** height ~0.35–0.5 of a wall's height. Small enough to read as an army, big enough to identify at ~24 px tall on screen at the far camera.
- **One trait per archetype, never two.** Placeholder roster: the MVP builds only the basic walker (brief); the others are reserved silhouettes for later enemy types, to be confirmed by game-designer:
  - Basic walker (MVP): single spike helmet.
  - Fast walker: narrow, tall, deep lean.
  - Heavy/ram: wide body carrying a horizontal log; breaks the vertical read on purpose.
  - Ranged: raised arm or stave breaking the top outline.
- Enemy silhouettes never use crenels, arches or pitched roofs. Those shapes belong to the player.

### 3.4 Environment geometry
- **Board:** slab with a bevelled, visible edge, like a diorama plinth. Elevation (story 028) comes only as whole-level stepped terraces with bevelled clay edges in Tabletop, like stacked plinth layers; never smooth undulating terrain or cliffs. Rock outcrops are chunky rounded clay boulders in a darker Tabletop groove tone.
- **Water (story 029):** only the player-dug moat. A flat, still, glazed plane sunk into the board (shallower than one level, because the plinth is thinner than a level; amended 2026-12-14), in a desaturated blue-green within the built-world chroma cap (≤ ~25) and kept well apart in value and hue from Siege Indigo; no waves, foam or reflections beyond the glaze highlight. The drawbridge is Timber with iron `#4A4744` hardware, like a gate: down in Build, raised during a wave, lying across the water once broken.
- **Grid:** thin inset lines (grooves pressed into the board), never raised.
- **Spawn edges:** notches or small posts on the plinth rim: a shape cue, not only colour.
- **Props:** at most a few rounded pebbles or stumps on the rim. Every other prop is automatic decor (story 030): placed by rule from the player's shape, never by the player, never blocking clicks, enemies or fire, and never competing with piece silhouettes. Trees grow in small clumps of toy trees (1.3), not dense foliage.

### 3.5 UI shape grammar
- **Panels and buttons:** rounded-rectangle "clay tiles" with a bevel inset. Corner radius matches the world's bevel ratio, so UI and world share one material family.
- **Icons:** stamp/token style, heavy single-weight outline, filled silhouettes drawn from §3.2 (a wall icon is crenels).
- **Shape meanings:** circle = status/info; rounded square = action; downward wedge = threat (echoes the enemy point); arch frame = selected/primary context (echoes the gate).
- No hairline rules or sharp 90° corners anywhere in the UI.

### 3.6 Hero vs supporting
- **Build:** hero = the piece under the cursor and the keep; everything else supports.
- **Test:** heroes = enemies, fire and damage, winning through colour and motion, not size. Buildings become the stage.
- **Review:** hero = damaged geometry (outline breaks + Kiln Core).
- **Rule:** at most two hero elements pushed at once per state.

## 4. Color System

### 4.1 Primary palette (7)

| Name | Hex | Value (L*) | Role / meaning | vs. placeholder |
|---|---|---|---|---|
| Kiln Stone | lit `#CFC2B1` / shade `#B0A393` | ~79 / ~68 | Walls, towers, keep body. "Built and holding." | Adjusts `#CDC1B5`/`#B6ABA5`: warmer shade, less pink |
| Terracotta | `#B06F58` | ~54 | Default roof, tower caps. "Home, warmth." | Adjusts; house variant roofs kept (§4.3) |
| Timber | `#7A5646` | ~40 | Gate doors, roof rims, framing. "Joinery, the handmade." | Merges `#866354` and `#8D584C` |
| Tabletop | `#938F70`, grooves `#837F62` | ~59 | Ground. "The board, not land." | **Replaces** pale green (read as landscape, Townscaper-adjacent, broke 1.3) |
| Siege Indigo | `#2E3A8F` | ~27 | Enemies, spawn markers. "Threat / who." | New |
| Ember Gold | `#FFB43C` (emissive) | ~79 | Tower fire, projectiles. "Our defence answering." | New |
| Kiln Core | `#8C2A1C`; Test-only crack rim `#E8622C` | ~31 | Exposed damage, breaches. "What was lost." | New |

- **Saturation cap:** built-world colours (rows 1–4 and house variants) stay at chroma ≤ ~25. Test agents (rows 5–7) sit at chroma ≥ 45. This band split enforces 1.2.
- **Value ladder:** Stone (79) > Tabletop (59) > Terracotta (54) > Timber (40) > Kiln Core (31) > Indigo (27). Ember (79) separates by motion and bloom, not value.

### 4.2 Why these meanings
- **Indigo = threat.** The only cool, saturated mass in a warm, low-saturation world; complementary to every built material, so enemies cannot camouflage. Large value gap against the ground (1.2).
- **Gold = defence.** Fire-coloured, the brightest light source in Test. Indigo vs Gold is the blue/yellow axis, which survives red-green colour blindness.
- **Kiln Core = damage.** The "raw inner material" of 1.2: unglazed, deep-fired clay under the stone glaze, fitting the fired-clay anchor. ~48 L* below lit stone, so it scans from overhead.
- **Tabletop olive-ochre.** Neutral enough that the buildings own the warmth, dark enough that stone pops, light enough that Indigo walkers read as dark figures.

### 4.3 Semantic usage

| Meaning | Colour | Backup (non-colour) | Notes |
|---|---|---|---|
| Danger / threat | Siege Indigo | Downward-wedge icon; spawn posts on the plinth | Danger is coloured by who threatens |
| Damage | Kiln Core (+ ember rim during Test) | Outline break, rubble apron, 3 tiers (chip / crack / breach) | Never used in Build |
| Tower fire / projectiles | Ember Gold | Motion trail, muzzle-flash shape | Emissive only |
| Selection / hover preview | Chalk `#FFF6E5` rim + 35% ghost fill, inner line `#6B5E52` | Arch-bracket cursor, rim thickness | Build only |
| Invalid placement | Desaturated `#8C8580` ghost + diagonal hatch | X stamp icon | **Never red** — red means damage |
| Keep | Kiln Stone body + Verdigris cap `#5F9488` + pennant | Tallest, unique stepped silhouette | Verdigris is reserved for the keep: the only static cool accent |
| Gate | Timber door + iron hardware `#4A4744` | Arch void | Under attack: Kiln Core crack rim like any piece |

**House variants (kept, within the cap):** plaster `#E5CDB8`, `#D6C8B7`, `#E7BAA4`, `#C3D1C4`; roofs `#BD8066`, `#A77C71`, `#B67462`, `#9C7E77`. `#C3D1C4` is the coolest variant; acceptable because static and desaturated, but never used for selection.

### 4.4 Per-state temperature rules (no biomes)
- **Build:** neutral-warm grade, full built-world saturation. No Gold or Core on screen. Indigo appears only as the enemy path preview (story 014): a thin dotted line at reduced opacity and its breach stamps, threat shown ahead of time. Torches (story 030) stay unlit.
- **Test:** warm key, cool fill. World −15%; agents keep full saturation. Crack rim `#E8622C` active.
- **Review:** neutral-cool grade. Emissives off (no Gold, no rim). Kiln Core at full strength.
- **Win:** warm grade, world +10%. Keep cap and pennant bloom.
- **Lose:** cool grade, world −40%. Indigo and Kiln Core exempt.
- **Menu/Gallery:** neutral studio grade, dark backdrop falloff `#2A2420`.

### 4.5 UI palette

| Token | Hex | Use |
|---|---|---|
| Glaze Cream | `#F2E8D8` | Panels |
| Kiln Ink | `#2E2622` | Body text and icons on cream |
| Fired Terracotta | `#96523D` | Primary action button (cream text, ~4.8:1) |
| Panel Shade | `#D9CBB6` | Secondary buttons, dividers |
| Chalk | `#FFF6E5` | Focus and selection outline |

**Divergence from the world:** higher contrast; all text meets WCAG AA (4.5:1). Terracotta darkened from `#B06F58` to pass contrast. Siege Indigo, Ember Gold and Kiln Core appear in UI only tied to their world meaning (wave/enemy counts, tower stats, damage report) — never as decoration or button colour.

### 4.6 Colourblind safety

| Pair at risk | Deficiency | Required backup |
|---|---|---|
| Kiln Core vs Timber | Protan/deutan (both dark brown) | Damage always changes geometry (chips, rubble, outline breaks); Test crack rim adds a value spike |
| Kiln Core vs Terracotta roof | Protan | Value gap (31 vs 54); damage is jagged holes, roofs are whole planes |
| Verdigris keep cap vs Tabletop | Deutan | Keep identified by silhouette (tallest, stepped) + pennant motion |
| Siege Indigo vs Kiln Core | Tritan, low light | Enemies move on the ground; damage is static on buildings. Distinct audio cues for enemy spawn and piece damaged/breached (owned by audio-director) |
| Ember Gold vs crack rim `#E8622C` | Deutan/tritan | Gold moves as tracers; rim is static in cracks and stops in Review |
| Chalk preview vs light plaster | All (low value gap) | Dark inner line `#6B5E52` + arch-bracket cursor shape |

- **Required:** a colourblind-mode option that swaps Siege Indigo to a higher-value violet and outlines enemies (specifics: accessibility-specialist).
- **Validation:** check every Test screenshot in greyscale and with deuteranopia/protanopia/tritanopia simulation before sign-off.

## 5. Character Design Direction

*Serves: 1.2 (threat is loud), 1.3 (toy you could hold); the pitch's "watch" during Test.*

- **No player avatar.** The player is the builder's hand. Its only visual presence is the Chalk hover ghost and the arch-bracket cursor (§4.3), never a figure on the board.
- **Characters = enemy walkers only.** No NPCs or allies in the MVP. Towers defend without visible soldiers, so any moving figure on the board is a threat by definition.
- **Tell-apart rule:** all walkers share the Siege Indigo pebble body and forward lean (§3.3); archetypes differ by their single trait only. A walker is never as tall as a wall.
- **Pose and motion:** toy-like and stiff, like wind-up tin soldiers. Rigid body with a rocking waddle (~±8° roll); no limb articulation; no facial expression. Hit: quick squash-and-recoil. Defeated: tips over and stays down until Review.
- **LOD philosophy:** only silhouette + the one trait survive at game distance. No faces (at most one Chalk eye-slit); no texture detail on bodies; flat Indigo with baked AO. At the far camera (~6 units) a walker reads as a dark wedge-topped pebble, and that is sufficient.
- **Design test:** if a character detail cannot be seen at 24 px on screen, cut it.

## 6. Environment Design Language

*Serves: 1.1 (shape is the language), 1.2 (quiet world, marked only by the siege), 1.3 (toy you could hold).*

- **Architecture:** an invented toy-medieval tradition: fired-clay stone walls, lime-plaster houses, terracotta roofs, timber joinery. Not tied to any real culture or period (no Gothic tracery, onion domes, Japanese roofs). Forms come only from the solver vocabulary (§3.2), and every variation is chosen by rule, never by the player.
  - **Roofs (story 022):** only exposed tops of classified House points receive roofs. A single-point House has a small hipped roof; a narrow straight House footprint is gabled; a compact wider footprint is hipped; L and T joins have valleys. Narrow arms end in gables and wide arms in hips. Chimneys in Kiln Stone sit on suitable high roof areas. Roofs use Terracotta or the house-variant roof colours (§4.3), with valleys in a darker shade of the selected roof colour.
  - **House styles (story 048):** three, derived from the castle and never saved or chosen by the player. A house is one connected group of House blocks.
    - **Timber framing** on every storey from block level 2 up: plaster panels between timber posts, a head rail and a foot band; a diagonal brace only where one of 45 to 60 degrees fits beside the window or door, so on most faces posts and rails only.
    - **Stone storey** on levels 0 and 1 of a house that has a framed storey above it and has a Wall or Tower block at level 1 or higher beside any point of it: the house's own plaster shape drawn in Kiln Stone, with stone corner blocks (quoins), a smaller deep-set stone window, and a ledge where the framed storey starts. The stone belongs to the whole house.
    - **Plain plaster** otherwise (a house of one or two levels, or one with no wall or tower at level 1 or higher beside it). A wall that only stands on level 0 does not give stone.
    - The course groove of the wall continues across the stone storey: walls and houses share one fixed groove depth (0.006 world units, tagged in the Blender pieces, `groove.json`), so the grooves meet without a step at the junction.
    - Styles change construction, never palette; the four player house colours stay visible in every style (the plaster storeys and the framed panels keep the player's colour; a stone storey is stone, so a house with a stone storey shows its colour on its framed storeys, and every house shows its colour over at least half of one storey on each front).
    - During a wave the styles stay as they were when the wave began (like the tower caps), until the castle is restored, Build returns, or the player builds in Review. A wall that falls beside a house does not turn its stone to plaster.
  - **Wall-top defences (story 021):** arrow slits as dark rounded-slot voids, hoardings as chunky Timber galleries, machicolations as Kiln Stone corbels; chunky per §3.1, chosen by height.
  - **Masonry:** one masonry style.
- **Texture philosophy:** stylised flat colour, not PBR. Matte materials with little roughness variation and one subtle surface pattern per material (roof tile courses, stone coursing, plaster grain at very low contrast). Softness comes from shape and light: baked or screen-space AO plus the warm key (§2.1). No normal-map grime, moss, dirt or weathering in Build — a quiet world is marked only by the siege (1.2), and a glazed toy is clean (1.3).
- **Prop density by area:**
  - Buildable cells: zero props, except automatic decor that belongs to a piece (banners on towers and gatehouses, torches by doors and on walkways) and toy trees on empty cells away from blocks (story 030).
  - Board rim: sparse — at most a few pebbles or stumps per edge.
  - Courtyard terraces: paving, plus toy trees (story 030).
  - Spawn edges: posts or notches only (§3.4).
- **Environmental storytelling (no text):**
  - Damage tiers: chip → crack → breach (§4.3).
  - Rubble aprons fall on the side the attack came from.
  - Kill notches and crown soot only on towers that fired; cleared at each new wave.
  - House colour variants let the player build readable "neighbourhoods".
  - Nothing is pre-placed for story; every mark is caused by play. Automatic decor is caused by play too: it follows the shape the player built and the siege. Banners fall with their tower; torches go out at a breached gate.
  - **Decor in each state (story 030):** Build is still (banners hang static, torches unlit; 2.1); Test lights torches with a small Ember Gold flicker and lets banners sway; Review leaves them unlit and still.
  - **Decor colours:** banners use the house-variant roof colours (§4.3), never Siege Indigo, Ember Gold, Kiln Core or Verdigris (the keep's pennant stays unique).
- **Design test:** if an environment element exists for flavour and neither the player's shape nor the siege caused it, it does not go on the board. If the player would have to place it by hand, it is not decor we make.

## 7. UI/HUD Visual Direction

*Serves: 1.1 (stamp icons from the piece silhouettes), 1.3 (clay-tile UI shares the world's material family); the feel line (calm Build UI, tense but legible Test).*

### 7.1 Art view
- **HUD type:** screen-space HUD built from rounded "clay tile" panels (§3.5, UI palette §4.5), anchored to screen corners so the diorama owns the centre.
- **Diegetic elements:**
  - Keep health lives on the keep itself: the pennant lowers as health falls, and the keep cracks in Kiln Core tiers (§4.3).
  - Wave progress shows as clay tokens along the board rim.
- **Typography:** one rounded humanist sans; bold for headings, medium for body. Size hierarchy at 1080p: 32 / 24 / 18 / 16 px. No serif or blackletter "medieval" fonts — the medieval read comes from the world, not the type.
- **Iconography:** stamp/token style, single heavy outline, filled silhouettes from §3.2.
- **Animation feel:** tiles press in with a small squash (~120 ms); panels slide on with a soft overshoot (~200 ms). Nothing loops at idle except the Build hover pulse (§2.1).

### 7.2 UX view
- **Interaction fit:** Build is precise mouse painting; the help panel and hover prediction ("Place House • 1 nearby piece changes") must stay readable over a busy board, so panels are opaque Glaze Cream, never translucent.
- **Accessibility floor:**
  - Minimum text 16 px at 1080p, scaling with resolution.
  - Every status pairs colour with an icon and a number.
  - No flashing faster than 3 Hz.
  - Every Build action keeps a keyboard shortcut.
  - No critical information is hover-only (platform notes).
- **Feedback:** after each wave, Review names what failed in text (e.g. "Breach at gate · 3 pieces lost"), not only in 3D.

### 7.3 Decided conflict: keep health
- **Art view:** keep health is diegetic only (pennant + cracks).
- **UX view:** the orbit camera can put the keep off-screen or behind towers during Test, hiding health exactly when it matters.
- **Decision (2026-11-30, by the project owner):** diegetic only. Accepted trade-off: keep health can be hidden by the camera. Revisit if playtests show players losing track of the keep during Test; the fallback is a screen-space keep health bar in the HUD.

## 8. Asset Standards

*Engine: Unity 6000.3.10f1 (6.3 LTS), URP. Budgets from `.claude/docs/technical-preferences.md` (none set in `project.yaml`): 60 fps, 16.6 ms frame, < 2000 draw calls per frame.*

### 8.1 Art view
- **What is authored:** building pieces are modular meshes generated by Blender scripts and bent onto the grid at runtime, starting with walls (story 042, §8.4). House roof surfaces are generated in code to fit their irregular point-grid footprints; reusable roof details may be Blender-made, with procedural fallback. Runtime-generated shapes remain the fallback for other pieces not yet modelled. Also authored: enemy walkers, keep cap and pennant, rim props, UI icons, one font family.
- **Formats:** FBX for authored meshes; PNG for textures and UI rasters; one font family.
- **Naming:** `[category]_[name]_[variant]_[size].[ext]` — e.g. `enemy_walker_basic_01.fbx`, `prop_pebble_02.fbx`, `ui_icon_wall_64.png`. C# files follow the coding standard (PascalCase matching the class).
- **Texture tiers:** flat colour first. Pattern textures (roof tile courses, stone coursing, plaster grain): 256 px. Keep cap/pennant: 512 px. UI icons: authored at 256, exported at 64 and 128.
- **LOD:** one LOD for pieces and walkers — detail lives in the silhouette, not in triangles (§5).
- **Look requirements:** soft shadows, ambient occlusion, bloom and per-state colour grading across the six lighting states (§2).

### 8.2 Technical view
- **Draw calls (< 2000):** one GameObject per cell with several child meshes and per-variant materials makes draw calls grow with castle size. Shared material instances let the SRP Batcher help; vertex colour or a palette texture would cut material count further (engineering choice — not decided here).
- **Bevels (§3.1):** add vertices, not draw calls; they fit the draw-call budget.
- **Not set:** no memory ceiling, no texture memory budget, no poly budget per asset category, no minimum-spec hardware. These are recorded as unset, not invented; set them before content production scales.
- **Unverified:** URP specifics (GPU Resident Drawer behaviour, SSAO cost, post-processing cost at 16.6 ms) are not covered by `docs/engine-reference/unity/`; treat them as unverified until profiled.

### 8.3 Decided conflict: post-processing stack
- **Ideal standard:** SSAO, bloom, vignette, per-state colour grading and soft shadows in every state (§2.7).
- **Constrained standard:** baked or vertex-colour AO, colour grading and bloom only; no SSAO, no vignette.
- **Decision (2026-11-30, by the project owner):** document both. Build to the ideal standard; once a minimum-spec machine is profiled, drop to the constrained standard per state wherever the 16.6 ms frame budget is exceeded. Per-state mood must still read under the constrained standard through sun angle, light temperature and grading alone.

### 8.4 Wall modelling sheet (stories 042, 043 and 044)
Values approved by the owner: one-block walls in story 042, every height in story 043, wall details in story 044. Bevel size and course depth stay adjustable in the Blender script. Grid cells are irregular, so horizontal sizes vary a little from cell to cell.

| Item | Value | Why |
|---|---|---|
| Level height | 0.36 units | The level height used in the scenes |
| Bevel | About 0.05 units (14% of level height) | Above the 8% minimum and equal to the 0.05 minimum feature size (§3.1) |
| Stone courses | Two per level, separated by one modelled groove | Lines up with the half-height modules |
| Groove | 0.05 units wide, shallow | Readable without breaking the outline (§3.1) |
| Joint between levels | Same groove, half on each block, where both wall faces line up; otherwise a sharp joint | Keeps stone courses equal from bottom to top |
| Underside over air | Flat, with the same bevel as the top edge (bridges, overhangs, piers) | Reads as one moulded block from every side |
| Foot on the ground | Sharp, no bevel | The wall sits flat on the board |
| Vertical stone joints | None in the proof | They add seams to line up; decide after seeing the courses |
| Triangles | Up to 200 per half-height module | Keeps the limit of 400 per full-height module |
| Colour | Kiln Stone (§4.1), no textures | The module loader does not read UVs yet |
| Surface | Regular and moulded, no random wobble | §9.1 |
| Crenel | Same size and spacing as before; top and vertical edges bevelled about 0.025 units, one smooth facet; up to 64 triangles | Moulded like the wall at a size the small merlons can carry |
| Corner crenel | One L-shaped crenel at an outer corner, as tall as the others | Replaces the two boxes that overlapped there |
| Detail bevels on short sides | All bevels of a piece shrink together when a side is too short for them | Bevels never cross on small or skewed cells |
| Step and landing | Step fronts and outer top edges bevelled about 0.015 units; no joint lines on the sides | Steps are only about 0.07 high |
| Tower door | One straight stone frame across the cell, bevel about 0.012; timber door with three modelled planks | A wider bevel left no flat stone on the 0.05 frame members |
| Battered base | Slope with a rounded ledge ending just below the middle groove, corner bevel down the outer corner, sharp foot; ledge and bevel narrow with the run on squashed cells | Groove stays open, and narrow runs read like the slope |
| Piece size when stretched | Bevels keep their modelled size; only the part between them stretches | A wide stair and a narrow one get the same edge |

### 8.5 Tower modelling sheet (story 045)
Shaft, foot, caps and colour approved by the owner on 2026-12-15. Sizes stay adjustable in `tools/asset-pipeline/blender/tower_pieces.py`.

| Item | Value | Why |
|---|---|---|
| Plan | Regular octagon, one column per grid point, about as wide as the cell area it stands on | The owner chose it over a shaft that follows the grid, which looked skewed (§3.2) |
| Walls and houses beside it | Narrow into the octagon through a plain strip without courses | Closes the gap between the irregular grid and the regular tower |
| Top and underside bevel | 0.05 units, two facets | Same as the walls (§8.4) |
| Upright corners | Bevel strip 0.05 wide | The eight corners stay readable |
| Grooves | 0.05 wide, 0.006 deep, in line with the wall courses | As deep as a wall groove looks on the board |
| Battered foot | Eight-sided skirt that follows the octagon; none toward water or a gateway | The foot that followed the grid stuck out as loose fins |
| Crown | Ring 0.06 wider than the shaft, one crenel per side; on towers a wall-walk door opens into | Wider cap (§3.2); shows where defenders can get in |
| Cone | Eave 0.06 wider than the shaft, bevelled eave, rounded tip; on every other tower | Wider cap (§3.2) |
| Colour | Terracotta (§4.1) for shaft, crown and cone | Towers stand out from the walls; Kiln Stone was compared and not chosen |
| Triangles | Up to 400 per complete cap (crown 396, cone 220) | Same limit as a full-height wall module |
| Gatehouse plinth | The foot piece, in the plinth's own height and colour, open toward the passage | One shape for every tower base |

### 8.6 Gate modelling sheet (story 046)
The owner approved the gatehouse stone at look gate 1 and the door, portcullis and plain gates at look gate 2 on 2026-12-16. Settings are in `tools/asset-pipeline/blender/gate_pieces.py` and `DualCastleLook`.

| Item | Value | Why |
|---|---|---|
| Stone | Kiln Stone, one-level block with a round arch void | Continues the walls beside the passage (§3.2) |
| Gatehouse depth | Projects beyond the wall faces; plain gates use wall depth | Keeps the gatehouse silhouette distinct |
| Bevel | 0.05 units | Same moulded edge as the walls |
| Arch ring | Continuous front and back moulding, about 0.07 wide and 0.03 proud, down to the ground | Makes the round opening readable |
| Courses | Aligned with the wall's half-height joint (§8.4) | Stone lines continue beside the gate |
| Crenels | Reuse the bevelled wall crenel, front and back; none beneath a block above | Continues the wall line and leaves the banner clear |
| Fitting | Round arch; bevel, ring and grooves keep modelled size while spans adjust | Openings vary on the irregular grid |
| Door and iron | Three timber planks, two iron bands; gatehouse portcullis bars at least 0.05 thick, hardware `#4A4744` | Approved at look gate 2 |
| Portcullis pose | Half raised in Build; down in Test and Review; instantaneous change | Visual phase cue; no gate-opening rule |
| Budgets | At most 1,200 triangles per gatehouse and 800 per plain gate, excluding crenels; at most 15 authored pieces | Story 046 pipeline limits |

### 8.7 House modelling sheet (story 047)

The owner approved the plaster walls, outer corner posts and continuous storey bands at look gate 1, and the complete house at look gate 2 on 2026-12-18. Settings are in `tools/asset-pipeline/blender/house_pieces.py`, `DualHousePieceSet` and `DualHouseRoofTuning`. Sign-off and native Build/Test, door/stair and one-level views are retained in the story 047 evidence folder.

| Item | Value | Why |
|---|---|---|
| Wall | Smooth plaster in the existing four house colours, without stone courses | Reads as a home above the surrounding wall-walk |
| Corner bevel | About 0.05 units, tapering at storey ends | Same starting bevel as walls; timber covers the outer corner |
| Outer corner post | Timber, about 0.07 wide and 0.02 proud | Marks outer corners without adding the later timber-framing style |
| Storey band | Timber, about 0.05 high and 0.02 proud; continuous across quarter joins | Separates the 0.36-unit storeys |
| Colour boundaries | Preserve the existing split between house quarters | Recolouring keeps the four player house colours |
| Fitting | Reuse the wall selector and module fitter; stone courses taper at plaster joins | Irregular cells must meet without a second fitting system |
| Timber geometry | Shared bevelled box, feature distances clamped on narrow parts; one merged rendering pass | Keeps the accepted chunky proportions within the draw-call budget |
| Kit at first gate | 18 plaster halves and one shared timber piece | Leaves one piece below the story's limit of 20 |
| Windows | Timber frames and open shutters around a 0.12 by 0.15 clear pane; fixed modelled size, no stretching | Narrow faces lose shutters, then the window |
| Pane glow | Shared torch flame material and hue at 0.5 strength, Test only | Warm home lights; Build and Review panes stay dark |
| Door | One two-plank Timber door per connected House group, about 0.14 by 0.24 with a 0.05 frame | Opens onto a physically supporting wall-walk; existing access rules stay intact |
| Roof rim | Original story 022 size and mitres, with bevelled edges fitted from the shared timber box | Keeps the accepted roof shape and chunky edge |
| Chimney | Original shaft position, width, burial and total top; bevelled Kiln Stone with a 0.05 cap at 1.25 times shaft width | Adds a small cap without changing chimney count or roof forms |
| Complete kit | 18 plaster halves, one shared bevelled box and one combined window mesh (20 pieces); window 148 triangles, door 160 | Meets the authored-piece and opening budgets |

Horizontal plaster cap bevels and authored coverage at border/terrain-step/tower-return closures remain unfinished story requirements. Look approval does not waive final fit, damage/lifecycle checks or performance limits. The keep gets its own sheet when it is modelled.

#### 8.7.1 House styles (story 048)

The owner approved the look at look gate round 5 on 2026-12-22 (stone storey, framing, shared groove). Settings are in `tools/asset-pipeline/blender/house_pieces.py`, `groove.json` and `DualHousePieceSet`.

| Item | Value | Why |
|---|---|---|
| Stone storey | The house plaster pieces in the wall's Kiln Stone material, levels 0 and 1 | A house on the wall reads as a stone-based house, not as a window cut into the rampart |
| Quoins | Stone blocks up each convex corner of a stone storey, long and short alternating, about 0.08 high and 0.02 proud; lengths 0.16 and 0.08 along the face | The classic corner of laid stone, and the cue that separates the house from the wall |
| Stone window | About 0.09 by 0.12 clear pane, stone jambs, sill and lintel, deep-set dark pane | Smaller than the plaster window; a scope exception to the story: one new window shape |
| Storey ledge | Timber ledge where the framed storey starts, about 0.02 proud | Separates the stone storey from the timber storey |
| Framing | Posts at both ends and beside each opening, a head rail unless a storey stands above, the foot band of story 047; braces only where a 45 to 60 degree diagonal fits (run 0.6 to 1.0 of the rise), never crossing a window, shutter or door | Reads as half-timber without clutter; on the real grid most faces carry a window, so posts and rails are what shows |
| Beam | Shared bevelled box, about 0.05 wide and 0.02 proud, stretched only in length | One piece for posts, rails and braces at any angle |
| Course groove | 0.006 deep, width 0.05, one fixed world depth on walls and houses; stored as a vertex tag in a UV layer "Groove" of each authored piece | The groove on a wall and on the house beside it match at every junction, on any grid |
| Kit added | Beam, ledge, quoin, stone window (surround and pane), groove piece | Within the authored-piece limit |

Look approval does not waive the final fit, damage, lifecycle and performance checks. The AC-10 one-block edit ratio is about 1.16 times the story 047 time (limit 1.25).

### 8.8 Keep modelling sheet (story 049)

The owner approved the keep's stone at look gate 1 and the complete keep at look gate 2 on 2026-12-28. Settings are in `tools/asset-pipeline/blender/keep_pieces.py` and the `keep` group of `SiegeLookData.json`.

| Item | Value | Why |
|---|---|---|
| Plan | Square, one grid point, with the area of the cell it stands on (as a tower's octagon); turned to follow the cell's longest direction; smallest half-width 0.15 | Unlike the octagon towers (§3.2); does not look twisted against the grid lines |
| Storeys | 1 to 4 (story 023), one level each; each 8% narrower than the one below | Stepped stack with less narrowing than before, so the top stays bulky |
| Stone courses | Lower course and upper ledge per storey, groove 0.05 wide and 0.006 deep at mid-level; ledge top bevel 0.05 | Lines up with the wall courses (§8.4) |
| Foot | Two stepped ledges round the ground storey, 0.07 and 0.04 out, 0.07 and 0.14 high; bevel 0.02 | The widest part of the keep; reaches about 0.07 past the cell |
| Corner turrets | Square posts 0.10 wide, 0.03 proud of each face, full storey height; bevel 0.02; top storey's rise 0.04 above the crenels | A small thick turret at each corner |
| Crenels | Bevelled wall crenel, 0.07 wide, 0.05 gap, 0.055 deep, 0.08 high; top storey only, centred between the turrets; none under a block above | Smaller than the walls'; above the 0.05 minimum (§3.1) |
| Colour | Kiln Stone (§4.1) | The yellow keep was replaced; the Verdigris roof carries the hero colour |
| Neighbours | Walls and houses narrow into the square through the tower neck (§8.5) | Closes the gap between the cell and the square |
| Walls off | The story 023 keep, in yellow | Unchanged when authored walls are off |
| Roof | Steep square pyramid inside the crenels, 0.8 of a level high, Verdigris; rim 0.05 high with a 0.02 bevel, slopes start 0.035 in from its edge | The hero colour on the tallest part (§4.3); none under a block above |
| Door | The tower door (§8.4): timber planks in a stone frame 0.05 wide, opening 0.12 by 0.15, standing on the foot's upper ledge; on the free side facing the nearest gate, else the nearest board edge; none with no free side | Shows where the keep is entered without a new piece |
| Window slots | One dark slot, 0.05 by 0.14, in the middle of each side of every upper storey, 0.006 proud; the house window's dark pane, no glow | Reads as a lived-in tower at any distance |
| Pole and flag | The story 023 pole and Verdigris flag, bevelled; the pole stands on the roof's tip and rises above every tower cap and pennant | The keep's flag stays the highest point (§3.2) |
| Kit | 5 pieces (course, ledge, step, turret, roof) plus the walls' crenel and the tower door; largest 38 triangles | Within the story's limit of 12 pieces |

## 9. Reference Direction

**Not a visual reference — Townscaper.** Mechanical reference only (irregular grid, self-assembling pieces). Take nothing visual: no pastel water, floating islands or pastel palette (§4.1 replaced its pale green ground).

### 9.1 Tiny Glade (game)
- **Take:**
  - Assembly as reward: a painted stroke resolving into finished form in front of you — crenels, arches and roof rims appearing as the shape grows, with a small settle squash (§2.1, §3.2).
  - Chunky masonry: rounded, oversized stones and generous bevels, so a wall reads as one solid mass, not a pile of bricks (§3.1, bevel ≥ 8%).
- **Avoid:**
  - Painterly landscape: grass, flowers, trees, ivy, rolling terrain, water. Our ground is a flat tabletop (§3.4).
  - Pastel washes, haze, watercolour bloom in Build; our softness is bevels and AO (§1.3).
  - Organic, uneven field-stone wobble; our pieces look fired and moulded, regular.
  - Green-gold meadow colours; built-world chroma stays ≤ ~25 (§4.1).

### 9.2 Glazed and unglazed fired-clay miniatures (ceramic village houses, terracotta figurines)
- **Take:**
  - Surface response: matte bisque on lit faces; thin glaze pooling slightly darker in recesses and at crenel bases — what our AO should imitate (§2.1).
  - Chipped glaze exposing darker raw clay: the direct model for Kiln Core damage (§1.2, §4.2).
- **Avoid:**
  - Folk-pottery decoration: painted florals, regional motifs, culture-specific forms (§6: the tradition is invented).
  - Glossy, wet-looking glaze with sharp speculars; we stay matte (§6).
  - Kiln flaws (crazing, drips, speckle) in Build; marks come only from play (§6).

### 9.3 Classic wooden toy castle and block sets (painted beech blocks, turned-wood figures)
- **Take:**
  - One painted primitive per piece, one flat colour; identity is the outline (§1.1, §3.2).
  - Cone and crown tower caps wider than the shaft (§3.2).
  - Turned-wood figure construction for walkers: rounded body, flat base, no limbs (§3.3, §5).
  - The stiff, rocking waddle of a wind-up or push-along toy (§5).
- **Avoid:**
  - Primary red/blue/yellow toybox colours; only Test agents get saturation (§4.1).
  - Visible wood grain on stone, plaster or roofs; wood is only the Timber role.
  - Peg-doll faces and painted features (§5).
  - Studs, knobs or anything reading as a branded building toy.

### 9.4 Tabletop diorama and miniature photography (model-maker display shots, tilt-shift)
- **Take:**
  - The board as plinth: visible bevelled edge, tight contact shadows where pieces meet the board (§3.4).
  - Menu/Gallery staging: three-point studio light, rim separation, dark falloff at the table edge (§2.6, `#2A2420`).
  - Camera height: looking down at a model on your desk, never eye level inside the castle.
- **Avoid:**
  - Heavy tilt-shift depth of field in Build, Test or Review — it hides grid grooves and breaks readability at ~6 units. At most a light touch in Gallery.
  - Model-railway realism: flocked grass, static-grass tufts, weathering powders, scenic backdrops (§6).
  - Glass display cases or vitrine reflections.

### 9.5 Aardman stop-motion (practical miniature lighting)
- **Take:**
  - Light as storyteller on a small set: one clear key with real warm/cool bounce; mood changes by moving or recolouring lights, not changing the set — our "only light, grade and agents change" rule (§2, §2.7).
  - Hard, long practical shadows for Test's raking sun, so gaps and arches read as dark negative space (§2.2).
  - *Optional, not a rule:* walker animation on twos (12 fps steps) for toy feel; confirm with whoever owns animation feel.
- **Avoid:**
  - Plasticine surfaces: thumbprints, smears, deforming buildings. Our clay is fired and rigid; only the settle squash and walker hit-recoil deform.
  - Expressive faces, eyebrows, character acting (§5).
  - Cosy warm lighting in every scene; Review is overcast and clinical, Lose drains to cool dusk (§2.3, §2.5).

**Ownership:** Tiny Glade owns assembly and settle; ceramic miniatures own surface and damage; wooden toy sets own silhouette, colour blocking and walker construction; diorama photography owns board, framing and menu staging; Aardman owns per-state lighting and shadow.
