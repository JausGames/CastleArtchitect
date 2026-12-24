# UX Spec: Front End and Mode Screens

> **Status**: In Design
> **Author**: owner + ux-designer
> **Last Updated**: 2026-12-24 (rev 4: error and loading states, data triggers, text limits, speed criterion)
> **Journey Phase(s)**: unknown — no journey map (see Open Questions)
> **Platform Target**: PC (Windows 64-bit) · Keyboard/Mouse primary · Gamepad partial · Touch none
> **Template**: UX Spec (one flow, several surfaces)
> **Sources**: `design/game-brief.md` (core loop, goals, items 29–43); `production/epics/game-modes/EPIC.md` (decisions log) and stories 070–087; art bible §2.6, §3.5, §4.5, §4.6, §7, §8.3; current UI in `Assets/Scripts/UI/` (`ClayUi`, `PhaseHud`, `EndScreens`, `SaveLoadPanel`, `StatsPanel`) and the Build help panel in `BlockPlacementController`

**Rev 2 (2026-12-23):** two modes, **Siege** (endless roguelike with credits and rewards) and **Sandbox** (free building, staged attacks). Adds mode choice, seed and Continue on Title; the Sandbox attack panel; the Siege HUD (credits, price, next wave, rewards, between-wave actions); the reward picker; the Siege end of run; hints per mode. The 3–5 wave run, its Victory screen and "Restore pre-wave castle" in Siege are gone (brief).

**Rev 3 (2026-12-23):** the full change list from the game-modes planning session (sources committed in a1c13e5). Adds the **unit legend** (story 066), a first-appearance hint per unit type, the `CostLabel` widget, Quit text that follows the Siege autosave (story 086: saved right after each wave, after the reward pick and at each wave start — updated the same day), the closed-wall refusal string (story 081), and states plainly that Sandbox has no wave chips or credits and Siege has no restore button.

**Rev 4 (2026-12-24):** fixes from `/ux-review` (verdict NEEDS REVISION). Adds the unreadable-autosave and board-loading states on Title, the load and settings error states, when each data item updates and what shows when it is missing, text length limits with 40 % room, a speed criterion, H/F1 during an attack, and aligns the mode switch rule and the Story Split table with decisions already in this spec.

---

## Purpose & Player Need

- **Title**: a calm first frame (art bible §2.6 "curatorial pride") where the player chooses Siege or Sandbox, a board (random or a typed seed), or continues a Siege run.
- **Pause / Settings / Controls**: the same in both modes. Settings: UI scale, camera speed, ambient occlusion (default Full, owner 2026-12-23), reduce motion, hints.
- **Sandbox attack panel**: stage any attack — how many of each unit, from which sides — watch it, then carry on or reset.
- **Siege HUD**: always know credits, what the next click costs, what wave comes next, which rewards are active, and what can be mended between waves.
- **Reward picker**: a short, clear 1-of-3 choice after each survived wave.
- **End of run**: how far you got, against your best.
- **First-run hints**: teach what a new player cannot guess, per mode, plus one line the first time each unit type appears.
- **Unit legend**: look up any of the seven unit types — silhouette, name, what it does, what it attacks.

Out of scope (brief): campaign and hand-made maps, meta progression, audio settings, key rebinding, a tutorial level.

---

## Player Context on Arrival

| Surface | Arrives from | State of mind |
|---|---|---|
| Title | Launch; "Title screen" in Pause | Unhurried, low energy (§2.6) |
| Pause | Esc | Interrupted; mid-attack possibly tense |
| Settings | Title, Pause | Fixing one thing |
| Controls | Title, Pause, H/F1 | Stuck |
| Sandbox attack panel | Sandbox Build | Curious, experimenting: "what if 20 rams hit the gate?" |
| Siege HUD | Siege Build/Review | Planning under a budget |
| Reward picker | A survived Siege wave | Relief, then a decision |
| End of run | Keep falls in Siege | Deflated or proud; wants "again" |
| Hints | First moments of each mode | New |
| Unit legend | U, Pause, Title, a unit icon in the next-wave panel or the attack setup | "What is that thing and what does it hit?" |

---

## Navigation Position

```
Launch ─▶ TITLE ─┬─ Continue run ─────────────▶ Siege Build (autosave, story 086)
                 ├─ New Siege run (seed) ─────▶ Siege Build, wave 1
                 ├─ Sandbox (seed) ───────────▶ Sandbox Build, empty board
                 ├─ Load castle ─▶ list ──────▶ Sandbox Build with that castle (see Open Questions)
                 ├─ Settings / Controls / Units ─▶ back to Title
                 └─ Quit ─▶ confirm
             ▲
             └── Title screen ── PAUSE ◀─Esc─ any phase, either mode (not offered during an attack)
                                  └─ Resume · Settings · Controls · Units · Quit

Siege:   Build ─Test─▶ wave ─▶ Review (report + REWARD PICKER, mend) ─Continue─▶ Build ... keep falls ─▶ END OF RUN ─▶ New run / Title
Sandbox: Build (ATTACK PANEL) ─Attack─▶ attack ─(keep falls | Stop | all dead)─▶ report ─▶ Continue (damaged) | Reset (pre-attack)
```

- **Front-end state is not a `GamePhase`.** A front-end controller (`Title`, `Playing`, `Paused`) sits over the phases; while it is not `Playing`, the phase is frozen.
- **Title is an overlay in the play scene** (owner, 2026-12-23). Title → Resume loses nothing. Starting a mode from Title starts a new board (seed), so it may lose work and asks first (see Entry & Exit).
- **Pause during an attack freezes it**, in both modes, and offers no way out of it (owner, 2026-12-23). Sandbox's own Stop is the way to end an attack early.
- **Mode switch rule** (main session, 2026-12-23): Siege always starts a new run or continues its autosave; Sandbox starts an empty board on the chosen seed. A castle file loads into Sandbox only, for now (owner, Open Question 2); loading into Siege waits for its rule.

---

## Entry & Exit Points

| Surface | Entry | Exit |
|---|---|---|
| Title | Launch · Pause → Title screen (Build/Review only) | Resume (only when opened from play) · Continue run · New Siege run · Sandbox · Load castle · Quit |
| Pause | Esc (see Esc order) · focus lost during an attack | Resume/Esc · Settings · Controls · Title screen · Quit |
| Settings / Controls | Title, Pause; Controls also H/F1 | Back/Esc → opener |
| Unit legend | U in play · Units on Title and Pause · click a unit icon (next-wave panel, attack setup, unit hint) — opens on that unit | Back, Esc or U → opener |
| Quit confirm | Quit | Quit → desktop · Cancel/Esc. Text depends on mode and phase (see Strings) |
| New-board confirm | New Siege run while an autosave exists; Sandbox or Load castle from Title while a castle is in play | Start → new board · Cancel/Esc |
| Sandbox attack panel | Sandbox Build (always shown) | Attack → attack · collapses to a summary row |
| Reward picker | Start of Siege Review after a survived wave | Pick (1/2/3 or click) · "Look at the castle" (hides it; reopens from the phase panel) |
| End of run | Keep falls in Siege | New run (same mode, random board) · Retry this board (same seed) · Title screen |
| Hint | Its trigger | Got it · Hide all hints · trigger no longer true |

**Esc order** (innermost first; one Esc does one thing):
1. Quit confirm, new-board confirm, Settings, Controls, Unit legend → close.
2. Reward picker → "Look at the castle" (it never closes for good: a reward must be picked before Continue).
3. Save/Load panel → closes (existing).
4. Build tool back-out (paste, drag, selection, non-brush tool) → existing step.
5. Otherwise → toggle Pause.
Esc on Title does nothing unless Title was opened from play, where it is Resume. End of run ignores Esc.

---

## Layout Specification

All panels are opaque Glaze Cream clay tiles (§3.5, §7.2); 1080p pixels through `ClayUi.S`; 32/24/18/16 text, never under 16 px; primary action Fired Terracotta, others Panel Shade; every button has a keycap. Siege Indigo only on enemy counts and wave marks, Kiln Core only on damage, Ember Gold only as an icon fill (§4.5).

### Credits colour and icon

Credits are new and the palette has no economy colour. Proposal: a **coin stamp icon** (circle = status, §3.5) filled **Panel Shade with a Kiln Ink rim**, numbers in Kiln Ink. No new hue, so §4.5 holds. Not enough credits uses the existing Refused X stamp and Invalid Grey. *(Art direction to confirm — Open Questions.)*

### ASCII Wireframes

**Title** — diorama on its plinth, slow turntable, Menu lighting, no grid lines. One column bottom-left.

```
  ╭───────────────────────────────╮
  │ CASTLE ARCHITECT           32 │
  │ [ Resume              Esc ]   │ ◀ only when opened from play (primary)
  │ [ Continue run · wave 7  Enter ]│ ◀ only if a Siege autosave exists
  │ [ New Siege run         N ]   │ ◀ primary when nothing above shows
  │   Endless waves. Build with   │ 16
  │   credits, pick rewards.      │
  │ [ Sandbox               B ]   │
  │   Build freely. Stage any     │
  │   attack.                     │
  │ Board  ( Random | 48213   )🎲 │ ◀ seed field: Random or typed digits
  │ [ Load castle      Ctrl+O ]   │
  │ [Settings S][Controls H]       │
  │ [Units U]   [Quit Q]           │
  ╰───────────────────────────────╯
```
The seed field applies to New Siege run and Sandbox, not to Continue (the run keeps its own seed). The board in use is shown in Pause and End of run so a good board can be replayed.

**Pause** — centred modal (520) over a Kiln Ink scrim at 40%.

```
        ╭──────────────────────────────╮
        │ ⌂ Paused                  32 │
        │ Siege · wave 7 · board 48213 │ ◀ or "Sandbox · board 48213"
        │ [ Resume              Esc ]  │
        │ [ Settings              S ]  │
        │ [ Controls              H ]  │
        │ [ Units                 U ]  │
        │ [ Title screen          T ]  │ ◀ hidden during an attack
        │ [ Quit                  Q ]  │
        ╰──────────────────────────────╯
```

**Settings** — unchanged from rev 1 (modal 640): Display (UI scale 100/125/150 %, Ambient occlusion Full/Soft/Off, default Full), Camera (orbit speed, zoom speed 50–200 %), Comfort (reduce motion, first-run hints + Show again), Restore defaults, Back.

**Controls** — modal 760, key rows from a data table, groups: Build · View · Files · Game, plus the current mode's group first:
- *Siege*: Enter Test / Continue · K mend tool · Shift+K repair all · 1/2/3 pick reward · R reroll (picker open)
- *Sandbox*: Enter Attack / Continue · S Stop · Ctrl+R Reset
- *Game* group gains: U unit legend

**Unit legend** — centred modal (760) over the scrim, one row per unit type, in the order the types are introduced in Siege. Opening it from a unit icon scrolls to and focuses that row.

```
╭──────────────────────────────────────────────────────────────╮
│ Units                                                     32 │
│ ┌──────┐ Walker                                           24 │
│ │ sil. │ The default attacker. Walks the shortest route   18 │
│ └──────┘ to the keep and strikes what blocks it.             │
│          Speed ●●○  Health ●●○  Attacks: anything in its way 16│
│ ┌──────┐ Runner                                              │
│ │ sil. │ Fast and fragile. Slips through gaps before         │
│ └──────┘ towers can turn.                                    │
│          Speed ●●●  Health ●○○  Attacks: anything in its way │
│   … Brute, Ram, Climber, Sapper, Archer …                    │
│                                         [ Back   Esc ]       │
╰──────────────────────────────────────────────────────────────╯
```
- **Silhouette**: the authored unit icon (art bible §8.1, after story 076). Until then a letter stamp in a circle filled with the unit's placeholder tint, so the legend matches what walks on the board.
- **Speed / Health**: three-pip scales (filled circle + outline circle, readable without colour), from the unit data, rounded to thirds of the roster's range. Words, not numbers: exact values change in balancing (087).
- **Attacks**: words ("anything in its way", "gates and walls only", "one block, then dies", "any block in range").
- All seven are always listed, in both modes.

**Siege HUD** — top-right column (width 380) replaces the phase panel; the help panel stays top-left, stats bottom-right.

```
                                   ╭──────────────────────────────╮
                                   │ ⌂ Build                   32 │
                                   │ (⛁ 340 credits) (ⓘ Wave 7 next)│ ◀ chips
                                   │ [ Test                Enter ]│
                                   ╰──────────────────────────────╯
                                   ╭──────────────────────────────╮
                                   │ NEXT WAVE        ▼ BOSS      │ ◀ boss mark: wedge + word
                                   │ [walker]12 [runner]6 [ram]2  │ ◀ unit icon + count
                                   │ ★ Challenge: lose no tower   │
                                   │   +150 credits               │
                                   ╰──────────────────────────────╯
                                   ╭──────────────────────────────╮
                                   │ BETWEEN WAVES (Review/Build) │
                                   │ [ Mend tool             K ]  │ ◀ click a block: repair / clear rubble
                                   │ [ Repair all · ⛁ 85  Shift+K ]│
                                   │ 4 damaged · 2 rubble         │
                                   ╰──────────────────────────────╯
╭──────────────────────────╮
│ REWARDS (5)           ▴  │ ◀ bottom-left, click the header to fold
│ ◆ Tower damage +10%  run │
│ ◆ Interest 10%       run │
│ ◆ Slow units  1 wave left│
╰──────────────────────────╯
```

- **Price under the cursor**: the existing hover note gains the price, drawn with `CostLabel` — "Place House • 1 nearby piece changes • ⛁ 24". The price is recalculated as the hovered edit changes roles around it (a wall point that would turn a neighbour into a house shows the new total), and for every tool (line, box, fill, mirror, paste). Erase shows the refund: "⛁ +24 refund" or "no refund (faced a wave)". Free pieces (stairs, gates, unreachable moat water) show "free".
- **Refusal**: Refused X + "Not enough credits: 24 needed, 18 left" (through `PlacementReasons`, story 016).
- **Test refused** (closed wall without gate, story 081; water cut-off, story 029): the same refusal chip the water cut-off uses today (Refused X, Invalid Grey, one line: "A closed wall needs a gate"), Test button greyed; the path preview marks the ring (081). Shown in both modes, on the Attack button in Sandbox.
- **No restore button in Siege.** "Restore pre-wave castle" and Ctrl+R are gone from the Siege HUD and end screens; in Sandbox the same idea is "Reset to before the attack".
- **During a wave** the column shows only the phase panel with wave and enemy chips (as today); next-wave and between-waves panels hide.

**Reward picker** — centred over the Review scene, three cards in a row (each 300 × 360), no scrim so damage stays visible around it.

```
   ╭────────────╮  ╭────────────╮  ╭────────────╮
   │   [icon]   │  │   [icon]   │  │   [icon]   │
   │ Fire arrows│  │ Interest   │  │ Slow units │
   │ Towers set │  │ +10% of    │  │ Next wave's│
   │ units      │  │ unspent    │  │ units 20%  │
   │ alight.    │  │ credits    │  │ slower.    │
   │ ATTACK     │  │ ECONOMY    │  │ 1 WAVE     │ ◀ category · or duration
   │ [ Pick  1 ]│  │ [ Pick  2 ]│  │ [ Pick  3 ]│
   ╰────────────╯  ╰────────────╯  ╰────────────╯
     [ Reroll · ⛁ 10   R ]      [ Look at the castle  Esc ]
```
Numbers in these mockups (reward values, reroll and repair prices, credits) are placeholders aligned with the balance report; story 083's rewards data and the economy data (080, 082) decide the real values.

Continue in the phase panel stays disabled with "Pick a reward first" until a card is picked; while the picker is hidden the panel shows "Choose reward" (primary).

**Sandbox attack panel** — top-right column replaces the phase panel in Sandbox Build. Collapsible to one summary row ("ATTACK · 24 units · 2 sides ▾").

```
╭──────────────────────────────╮
│ ⌂ Sandbox                 32 │
│ ATTACK SETUP              ▴  │
│ [walker]  Walker   ◀  10  ▶  │ ◀ counter, 0–max from data
│ [runner]  Runner   ◀   4  ▶  │
│ [brute]   Brute    ◀   0  ▶  │
│ [ram]     Ram      ◀   2  ▶  │
│ [climber] Climber  ◀   0  ▶  │
│ [sapper]  Sapper   ◀   0  ▶  │
│ [archer]  Archer   ◀   0  ▶  │
│ FROM          ( N )          │
│          (NW)  ▢  (NE)       │ ◀ side chips around a board glyph,
│          (SW)     (SE)       │   one per side defined by story 075,
│               ( S )   (Any)  │   compass names as in the stats panel
│ [ Rewards…  ]  [ Scenarios… ]│ ◀ story 079
│ [ Attack (16 units)    Enter ]│
╰──────────────────────────────╯
```
- **No wave chips and no credits** anywhere in Sandbox; the hover note shows no price.
- Clicking a unit icon in a counter row opens the unit legend on that unit.
- Attack is refused with a reason when the total is 0 or no side is chosen (story 078 AC-5, 075 AC-3).
- **During the attack**: title "Attack", chips "Units left 12" and the elapsed time, and a **Stop** button (S). Nothing else.
- **After it**: the existing Review report line plus how long the keep held, then **Continue** (primary, Enter; repairs free) and **Reset to before the attack** (Ctrl+R).
- **Rewards…** opens a modal list of toggles grouped Attack / Defence / Economy / For a few waves (story 079). **Scenarios…** opens the save/load panel on a Scenarios tab (story 079).

**End of run (Siege)** — replaces "Keep lost" in Siege; centred modal (520) over Lose lighting.

```
        ╭──────────────────────────────╮
        │ ⌂ The keep has fallen     32 │
        │        12                    │ ◀ waves survived, 64 px display number
        │   waves survived          18 │
        │ Best: 15                     │ ◀ or "New best!" with the arch icon
        │ Breach at gate · 9 pieces lost│ ◀ last wave's report (existing)
        │ Board 48213                  │
        │ [ New run            Enter ] │
        │ [ Retry this board       R ] │
        │ [ Title screen           T ] │
        ╰──────────────────────────────╯
```
The 64 px display number is a new size above the 32/24/18/16 hierarchy, used only here *(art direction to confirm)*.

**Hint tile** — bottom-centre, max width 520, 96 px above the bottom edge; optional wedge toward a target. Never over a modal or the reward picker.

### Layout Zones

| Zone | Siege | Sandbox | Title |
|---|---|---|---|
| Top-left | Build help panel (+ "H: all controls") | same | hidden |
| Top-right column | Phase panel, next wave, between waves | Phase panel / attack setup | hidden |
| Bottom-left | Active rewards | — | Title column |
| Bottom-right | Stats panel | Stats panel | hidden |
| Centre | Reward picker, end of run, modals | modals | modals |
| Bottom-centre | Hint tile | Hint tile | — |

At UI scale above 100 %, the top-right column can reach the stats panel: the attack setup starts collapsed and the stats panel folds while the setup or the between-waves panel is open. AC 7 checks this.

### Component Inventory

Existing `ClayUi`: `Tile`, `FocusRing`, `Icon`, `Label`, `Chip`, `Button`, `SlideIn`, press squash.

New `ClayUi` widgets — **story 058, the only story that edits `ClayUi.cs`**:

| Widget | What it is | Used by |
|---|---|---|
| `Stepper` | ◀ value ▶ in a Panel Shade tile; optional fill track; Left/Right ±1, Shift ±5; min/max/step from the caller | Settings |
| `Counter` | `Stepper` for integers with an icon and a name on the left (one row) | Sandbox attack setup (078) |
| `Toggle` | Switch whose label reads On/Off | Settings, Sandbox reward list (079) |
| `ChoiceChip` | Selectable chip (arch frame when on, text always) for multi-select sets | Sandbox sides (078) |
| `TextField` | Clay text field with a character filter (digits for the seed) and a Chalk caret | Title seed |
| `Card` | Tall tile: icon, title, body, footer tag, one button | Reward picker (083) |
| `CostLabel` | Coin icon + amount, with variants: price, "+N refund", "free", "no refund", and unaffordable (Refused X + Invalid Grey + the amount still written) | Hover note (080), Repair all (082), Reroll (083), challenge bonus (085) |
| `PipScale` | Three filled/outline circles for a rough scale | Unit legend (066) |
| `Keycap` / `KeyRow` | The keycap `Button` already draws, made public; keycaps + description | Controls, hints |
| `Scrim` | Full-screen Kiln Ink at a set alpha | Pause, Settings, Controls, confirms |
| `Callout` | Hint tile with an optional wedge toward a target rect | Hints |
| `FocusList` | Keyboard focus order: Up/Down/Tab move, Enter activates, Left/Right to the focused stepper/counter | All new panels |
| `DisplayNumber` | One large number (64 px at 1080p) | End of run |
| Icons | New stamps: `Coin` (credits), `Boss` (heavy wedge), `Challenge` (star); `Icon(Texture)` for authored PNG icons (unit types, rewards; art bible §8.1 sizes 64/128); `LetterStamp(letter, tint)` as the fallback before an icon exists | Siege HUD, picker, setup, legend |
| `ClayUi.UserScale` | Player multiplier on `ClayUi.Scale`; 16 px floor holds | Settings |

Unit and reward icons are art assets (authored PNGs from data), not code; until they exist each falls back to `LetterStamp` — for units, filled with the unit's placeholder tint, so icons match the tinted placeholders on the board.

### Information Hierarchy

- Title: Resume/Continue → the two modes → board → everything else.
- Siege HUD: credits and Test → next wave (boss mark first) → between-wave actions → rewards.
- Sandbox: total units and Attack → counters → sides → extras.
- Reward picker: the three names → what each does → category/duration → reroll.
- End of run: waves survived → best → what broke → next action.

---

## States & Variants

| Surface | Variant | Difference |
|---|---|---|
| Title | First launch, no autosave | New Siege run is primary; no Resume, no Continue |
| Title | Autosave exists | Continue run · wave N is primary; New Siege run asks to confirm (the run is lost) |
| Title | Opened from play | Resume is primary; any mode button asks to confirm when the current castle would be lost (Sandbox castle unsaved; a Siege run is kept by its autosave, so New Siege run still confirms) |
| Title | Seed field | Random by default; typing a digit switches to Typed; the dice button returns to Random. Invalid input never reaches the field (digits filter) |
| Title | Saved run unreadable | Continue is replaced by a line with the Refused X: "Your saved run could not be read." New Siege run becomes primary and needs no confirm. The unreadable file is set aside, never deleted (story 086), and the reason is logged |
| Title | Board loading | After a mode button, Continue or Load castle, the column's buttons lock and "Building the board…" shows under the pressed button until the board is ready; the turntable keeps turning; Esc does nothing. Shown only when loading takes longer than 0.3 s |
| Load castle | File cannot be read | The Save/Load panel's existing message ("The castle could not be loaded: {reason}"); Title and the current castle stay as they were |
| Settings | Settings file unreadable | Nothing shown: the defaults are used and the reason is logged (story 059) |
| Pause | Build/Review | World input locked; no time to stop |
| Pause | Attack (either mode) | `Time.timeScale = 0`; status line shows wave/units; no Title screen |
| Quit confirm | Siege, Build or Review | "Your run is saved. Continue picks up right here." (story 086: saved right after each wave, again after the reward pick) |
| Quit confirm | Siege, during a wave | "Your run is saved at the start of each wave. Continue will restart this wave." (story 086; open: a wave quit midway may later count as played, which would change this line) |
| Quit confirm | Sandbox | "This castle is not saved automatically. Ctrl+S saves it first." |
| Unit legend | Opened from a unit icon | Scrolled to and focused on that unit's row |
| Settings | AO under Constrained quality | "Off (set by quality)", locked |
| Siege HUD | Build | Phase panel + next wave + between waves (if anything is damaged or rubble remains) |
| Siege HUD | Wave running | Phase panel only (wave n, enemies left) |
| Siege HUD | Review | Report + reward picker; Continue locked until a pick |
| Siege HUD | Boss wave next | "▼ BOSS" in the next-wave title; challenge row shown (story 085) |
| Siege HUD | Not enough credits | Hover note shows the refusal; Test is never blocked by credits |
| Siege HUD | No rewards yet | Rewards list hidden |
| Reward picker | Reroll unaffordable | Reroll button greyed with "Not enough credits" |
| Reward picker | Free reroll (reward) | "Reroll · free" |
| Sandbox panel | Collapsed | One summary row with the total and Attack |
| Sandbox panel | Zero units / no side | Attack greyed with the reason chip |
| End of run | New best | "New best!" with arch icon replaces "Best: N" |
| Any | End of run up | Esc, H, F1 do nothing |

---

## Interaction Map

| Surface | Input | Action |
|---|---|---|
| Title | Enter | The primary (Resume, Continue, or New Siege run) |
| Title | N / B | New Siege run / Sandbox (confirm if work would be lost) |
| Title | Tab to seed, digits | Type a seed; dice button or Ctrl+Backspace → Random |
| Title | Ctrl+O | Load castle list |
| Title | S, H, U, Q | Settings, Controls, Units, Quit |
| Pause | Esc, S, H, U, T, Q | Resume, Settings, Controls, Units, Title screen, Quit |
| Play (any phase) | U | Unit legend. During an attack it freezes the attack exactly like Pause, and closing it resumes |
| Play (any phase) | H / F1 | Controls. During an attack it freezes the attack like U, and closing it resumes |
| Unit icon | Click (next-wave panel, attack setup, unit hint) | Unit legend on that unit |
| Unit legend | Up/Down, Esc/U/Back | Move between units, close |
| Settings | Up/Down/Tab, Left/Right, Enter | Move, change (live), toggle |
| Siege | Enter | Test (Build) / Continue (Review, after a pick) |
| Siege | K | Mend tool: click a damaged block to repair (price in the hover note), click rubble to clear (free). Paint on rubble rebuilds at full price |
| Siege | Shift+K | Repair all damaged blocks (price on the button) |
| Picker | 1 / 2 / 3 or click | Pick that card |
| Picker | R | Reroll (price shown) |
| Picker | Esc | Look at the castle; the phase panel's "Choose reward" reopens it |
| Sandbox | Up/Down in setup, Left/Right | Change the focused counter (Shift ±5) |
| Sandbox | Enter | Attack (Build) / Continue (after the report) |
| Sandbox | S | Stop the attack |
| Sandbox | Ctrl+R | Reset to before the attack (after the report) |
| End of run | Enter, R, T | New run, Retry this board, Title screen |
| Hint | Enter | Got it |
| Any panel | Mouse | Hover = focus; clicks never reach the board (extend the HUD hit test) |

Key notes: K, U, N, B (on Title) and H/F1 are new. S means Settings on Title/Pause and Stop in a Sandbox attack — never both at once. R inside the picker is reroll; outside it R still holds tower ranges. 1/2/3 pick rewards only while the picker has focus; otherwise they choose block types as today.

---

## Data Requirements

| Data | Source (story) | Read / write | Updates when | When missing |
|---|---|---|---|---|
| Mode, seed, typed or random | Run settings (070) | Write from Title, read by HUD | A run starts | Siege on a random seed (070's default) |
| Siege autosave exists, its wave | Autosave (086) | Read | Title opens | No save: Continue hidden. Unreadable: the "Saved run unreadable" state |
| Credits, price and refund of the hovered edit, refusal reason | Credit ledger and cost rule (080) | Read | Credits: each spend, refund or income. Price: each frame the hovered edit changes | Before 080: no chip, no price in the hover note |
| Damaged / rubble counts, repair-all price | Between waves (082) | Read | A wave ends; each repair, clear or rebuild | Panel hidden when both counts are 0 |
| Next wave mix, boss flag | Wave generator (084) | Read | Build starts | Panel hidden |
| Challenge text and bonus | Challenges (085) | Read | Build starts before a boss wave | Row hidden |
| Offer, reroll price, active rewards with duration | Rewards (083) | Read; pick and reroll are requests | Review starts; each reroll; each pick; durations at each wave end | No offer: no picker and Continue not locked. No active rewards: list hidden |
| Sandbox counts, sides, last setup | Sandbox attack (078), sides (075) | Read/write the setup (requests) | Each counter or chip change | Counts 0, side Any |
| Score, best score | 082 | Read | The keep falls | No best yet: "Best: —" |
| Settings values, seen-hint flags (incl. one per unit type) | Settings file (059) | Read/write | Each Settings change; each hint shown or dismissed | Defaults from the data file |
| Unit types: id, placeholder tint, speed, health, what it attacks | Unit roster data (071) | Read | Launch | The legend lists only the types the roster has |
| Unit legend text and icon path per unit id | UI data table `Assets/Data/UI/UnitLegend.json` (066), keyed by the roster's ids so 071's file is not edited | Read | Launch | The row shows the id and a letter stamp; a warning is logged |
| First wave each type appears | Wave generator (084) / Sandbox counts (078) | Read (unit hint triggers) | Build starts / a counter goes above 0 | The unit hint never fires |
| Key rows, hint list | UI data tables (059, 063, 064) | Read | Launch | A row whose feature does not exist yet stays hidden |

UI never owns game state: it sends requests (pick reward, reroll, repair, attack, stop, reset, start run) and reads the result.

---

## Events Fired

| Event | When | Listeners |
|---|---|---|
| `FrontEndChanged(old, new)` | Title ⇄ Playing ⇄ Paused | HUD panels, placement lock, lighting (Menu state), camera (turntable) |
| `RunRequested(mode, seed, continue)` | A mode button on Title | Run settings (070), autosave (086) |
| `SettingsChanged(key)` | A Settings row | `ClayUi.UserScale`, `ReduceMotion`, `OrbitCamera`, `StateLightingController` AO, hints |
| `HintShown(id)` / `HintDismissed(id)` | Hint tile | Settings store |

The rest (`RewardPicked`, `RerollRequested`, `RepairRequested`, `AttackRequested`, `StopRequested`, `ResetRequested`) are defined by the stories that own those rules; this spec only names the buttons that send them.

---

## Transitions & Animations

- Existing motion only: `SlideIn` (~200 ms, soft overshoot), press squash (~120 ms).
- Title → play: column slides off left; lighting blends Menu → phase; camera eases from the turntable to the play view (~0.8 s, data).
- Reward cards slide up one after another, 60 ms apart; the picked card presses and the other two slide down.
- Credits number counts to its new value over 300 ms when income is paid; a spend changes it at once.
- End of run: the display number counts up from 0 over 600 ms.
- **Reduce motion**: everything snaps, no count-ups, turntable stops, camera cuts.
- Nothing pulses or flashes faster than 3 Hz.

---

## Input Method Completeness Checklist

- [x] Every action by keyboard alone (focus list, keycaps, the keys above)
- [x] Every action by mouse alone
- [x] No hover-only information: prices also show on Repair all and in refusal text; reward names and durations are written in the list
- [ ] Gamepad (partial): D-pad on the focus list, South = Enter, East = Esc, Start = Pause. Recorded, not in these stories (no play-side gamepad controls yet)
- [x] Key clashes checked against the input code (see Interaction Map notes)

---

## Accessibility

- 16 px minimum, AA contrast (§4.5), UI scale up to 150 %.
- Never colour alone: credits have the coin icon and a number; the boss mark is a wedge and the word BOSS; selected side chips carry the arch frame and stay labelled; reward duration is written ("1 wave left").
- Focus ring on every control; Reduce motion covers every count-up and slide.
- Pause freezes every attack.
- Colourblind mode (§4.6, required) still awaits accessibility-specialist's spec; Settings keeps its slot in Comfort.

---

## Localization Considerations

- No localization system yet; strings are kept per surface in the Strings section so a later pass lifts them at once.
- Every button, chip, card and row is laid out with room for 40 % longer text; card bodies, hint text and legend descriptions wrap, never truncate.
- Length limits for the English text (characters, spaces included):

| Element | Max |
|---|---|
| Button label (without keycap) | 24 |
| Chip text | 28 |
| Panel and modal titles | 24 |
| Title mode lines, help lines | 60 (two lines of the column) |
| Reward card title / body / tag | 20 / 90 / 14 |
| Unit legend name / description / attacks | 14 / 110 / 32 |
| Hint text | 140 |
| Confirm and refusal lines | 80 |

### Strings

- Title: Castle Architect · Resume · Continue run · wave {n} · "Your saved run could not be read." · Building the board… · New Siege run · "Endless waves. Build with credits, pick rewards." · Sandbox · "Build freely. Stage any attack." · Board · Random · Load castle · No saved castles · Settings · Controls · Quit
- New-board confirm: "Start a new run? Your run at wave {n} will be lost." · "Start an empty board? This castle is not saved. Ctrl+S saves it first." · Start · Cancel
- Pause: Paused · Siege · wave {n} · board {seed} · Sandbox · board {seed} · Resume · Settings · Controls · Title screen · Quit
- Quit confirm: "Quit Castle Architect?" · "Your run is saved. Continue picks up right here." · "Your run is saved at the start of each wave. Continue will restart this wave." · "This castle is not saved automatically. Ctrl+S saves it first." · Quit · Cancel
- Refusals: "A closed wall needs a gate" (story 081, in `PlacementReasons.json` beside the water cut-off reason)
- Unit legend: Units · Speed · Health · Attacks: {text} · Back (names and descriptions in `UnitLegend.json`)
- Settings: as rev 1 (Display, UI scale, Ambient occlusion, Full, Soft, Off, "Soft shadows in corners. Lower is flatter and faster.", "Off (set by quality)", Camera, Orbit speed, Zoom speed, Comfort, Reduce motion, First-run hints, Show again, On, Off, Restore defaults, Back)
- Siege HUD: {n} credits · Wave {n} next · Next wave · Boss · Challenge: {text} · +{n} credits · Between waves · Mend tool · Repair all · {n} damaged · {n} rubble · Rewards ({n}) · run · {n} waves left · 1 wave left · "Not enough credits: {cost} needed, {left} left" · "+{n} refund" · "no refund (faced a wave)" · Pick a reward first · Choose reward
- Reward picker: Pick · Reroll · free · Look at the castle · Attack · Defence · Economy · For a few waves (reward names and bodies come from the rewards data, story 083)
- Sandbox: Sandbox · Attack setup · Walker · Runner · Brute · Ram · Climber · Sapper · Archer · From · Any · Rewards… · Scenarios… · Attack ({n} units) · "Choose at least one unit" · "Choose at least one side" · Attack · Units left {n} · Stop · Keep held {time} · Continue · Reset to before the attack
- End of run: The keep has fallen · waves survived · Best: {n} · New best! · Board {seed} · New run · Retry this board · Title screen
- Hints:

| Id | Mode | Trigger | Text | Points at |
|---|---|---|---|---|
| `paint` | both | First Build frame | "Left-drag on the ground to paint. The shape decides what it becomes: a line is a wall, a lone point a tower, a filled patch a house." | — |
| `erase-view` | both | 5 blocks placed | "Right-drag erases. Middle-drag turns the view, scroll zooms. H shows every control." | — |
| `credits` | Siege | First price shown | "Every block costs credits; the price shows by the cursor. Undo refunds in full until a block has faced a wave." | credits chip |
| `test` | Siege | 12 blocks or 60 s in Build | "Ready? Press Test (Enter). The next wave is shown below." | Test button |
| `watch` | both | First attack starts | "During an attack you only watch. Towers fire on their own; a taller tower reaches farther." | — |
| `reward` | Siege | First reward picker | "Pick one reward. Most last the whole run. Rerolling costs credits." | picker |
| `mend` | Siege | First Build with damage | "Damaged blocks stay damaged. K mends: repair for credits, clear rubble for free." | between-waves panel |
| `boss` | Siege | First boss in the preview | "Every fifth wave is a boss wave, with a challenge for bonus credits." | next-wave panel |
| `setup` | Sandbox | First Sandbox Build after `erase-view` | "Choose how many of each unit attack and from which sides, then press Attack." | attack setup |
| `after` | Sandbox | First Sandbox report | "Continue keeps the damage (repairs are free here). Reset puts the castle back as it was." | Continue / Reset |

**Unit hints** (both modes): a short `unit-<id>` hint the first time each type appears — in Siege when it first shows in the next-wave preview (so the player meets it during Build, not mid-attack), in Sandbox when its counter first goes above 0. One line from `UnitLegend.json` plus the unit's icon; the icon opens the legend. Walker's hint fires with the first preview. They queue behind the mode hints and never stack: one tile at a time.

| Id | Draft line |
|---|---|
| `unit-walker` | "Walkers take the shortest way to your keep and strike whatever blocks it." |
| `unit-runner` | "Runners are fast and fragile: close the gaps they slip through." |
| `unit-brute` | "Brutes are slow and armoured. They soak up arrows." |
| `unit-ram` | "Rams only strike gates and walls — and hit them hard." |
| `unit-climber` | "Climbers scale walls of any height, slower the higher they climb." |
| `unit-sapper` | "Sappers blow up one block and die with it." |
| `unit-archer` | "Archers shoot any block in range, from behind the others." |

Hint wording is a draft for the writer; triggers and order are the design. A hint whose trigger's system doesn't exist yet simply never fires.

---

## Acceptance Criteria

1. Launch opens on Title: Menu lighting, turntable, no grid lines, HUD hidden.
2. Title offers exactly the buttons of its variant (first launch / autosave / from play); Resume loses nothing; New Siege run and Sandbox start the chosen mode on the seed shown (random or typed); confirms appear exactly when work would be lost.
3. The same typed seed gives the same board in either mode; the seed in use is shown in Pause and End of run.
4. Esc follows the Esc order exactly.
5. Pause freezes any attack in either mode; Resume continues with no lost or doubled units; Title screen is absent during an attack.
6. Settings rows apply live and survive a restart; Restore defaults returns the data-file values; AO defaults to Full.
7. At UI scale 150 % on 1920×1080 no panel overlaps another or leaves the screen, in each Siege state, each Sandbox state, Title and every modal.
8. Siege HUD shows credits, the price under the cursor (equal to what is charged), the refusal text, the next wave with boss and challenge marks, the active rewards with durations, and the mend actions with prices, each in the states listed.
9. The reward picker blocks Continue until a pick, can be hidden and reopened, and its reroll shows the price that is then charged.
10. The Sandbox panel's counters and sides set exactly the attack that spawns; Attack is refused with a reason at 0 units or no side; Stop, Continue and Reset do what their labels say.
11. End of run shows waves survived and the best; "New best!" only when beaten; Retry this board starts a run on the same seed.
12. Every new control works by keyboard alone with a visible focus ring.
13. Each hint shows once, in its mode, in order, never over a modal; Hide all and Show again work. Each unit hint fires once, the first time its type appears in the preview (Siege) or its counter goes above 0 (Sandbox).
13b. The unit legend lists all seven types with silhouette (or tinted letter stamp), name, description, speed and health pips and what it attacks; it opens from U, Title, Pause and every unit icon, on the right unit.
13c. The Quit confirm shows the text for its mode and phase; Sandbox shows no wave chips, credits or prices; Siege shows no restore button anywhere.
14. Controls lists every binding the game reads, with the current mode's group first.
15. Reduce motion snaps every animation and count-up and stops the turntable.
16. Retained screenshots in `production/qa/evidence/` for every surface and variant above, captured through `tools/run-hidden.ps1` with launch arguments that open the state directly — never by driving the real desktop.
17. Title shows "Your saved run could not be read." in place of Continue when the autosave cannot be read, with New Siege run primary and no confirm; a castle file that cannot be loaded shows the Save/Load message and changes nothing; a broken settings file starts with the defaults.
18. When a board takes longer than 0.3 s to build, Title shows "Building the board…" and its buttons are locked until play starts.
19. Pause, Settings, Controls, Unit legend and every confirm appear on the frame after their key or click, and no frame while a screen opens or closes exceeds the 16.6 ms frame budget on the reference PC (a profiler capture of opening each).

---

## Open Questions

1. ~~SSAO default~~ **Decided 2026-12-23 by the owner:** Full; players choose Soft or Off.
2. **Loading a castle into Siege** (mode rule, main session): is a loaded castle charged, free, or refused once a run has started? **Owner, 2026-12-23:** for now Load castle from Title opens in Sandbox, and in-game Ctrl+O loads a castle only in Sandbox. Revisit when the Siege rule is decided.
3. **Credits look** (art-director): coin stamp in Panel Shade with an ink rim, no new hue — confirm. Also the 64 px display number on End of run.
4. **Unit and reward icons** (art-director): authored PNGs per art bible §8.1; letter stamps until then.
5. **Retry this board** (main session): the brief gives each run a new random board unless a seed is typed; Retry types the last seed for the player. Confirm it is allowed.
6. ~~Who builds the mode screens~~ **Decided 2026-12-23:** the mode stories, in 065's slots (Story Split). ~~Reward picker placement~~ **Decided 2026-12-23:** over Review, a pick is required before Continue, Esc hides it to look at the castle.
7. **Colourblind mode** (§4.6): awaits accessibility-specialist; add a row and a story then.
7b. ~~Quitting in Review~~ **Decided 2026-12-23 by the owner** (story 086): the run is saved right after each wave, after the reward pick and at the start of each wave, so quitting in Review or Build never replays a wave. **Still open:** a wave quit midway restarts from its start today; if the owner decides it counts as played, the mid-wave Quit line changes.
7c. ~~Unit legend place and discovery~~ **Decided 2026-12-23 by the owner:** its own modal on U (also from Title, Pause and every unit icon), listing all seven types from the start in both modes.
8. **Gamepad**: focus list ready for it; no story.
9. **Player journey map** not yet created (`design/player-journey.md`).
10. **Accessibility requirements doc** (`design/accessibility-requirements.md`) not created; this spec uses the art bible §7.2 floor.

---

## Story Split

UI stories 058–069 (mode rules are 070–087). **058 is first**: every other UI story and stories 078, 080 and 083 use its widgets, and it is the only story that edits `ClayUi.cs`.

| Story | Title | Type | Scope | Depends on |
|---|---|---|---|---|
| 058 | Clay UI widgets | UI | Every widget and icon in the Component Inventory, `UserScale`, a widget gallery stage for screenshots | — |
| 059 | Settings store and apply | Logic | Defaults data file (AO Full), settings file, apply to UI scale, reduce motion, camera, AO; seen-hint flags; unit tests. No UI | 058 (`UserScale`) |
| 060 | Front-end state and Pause | UI + Logic | Front-end controller over the phases; Esc order; Pause in every mode and state; freeze during attacks; Quit confirm | 058, 065 |
| 061 | Title screen | UI + Visual | Title overlay; Menu lighting (needs a way to release a forced lighting state); turntable; Resume / Continue / New Siege run / Sandbox / seed field / Load castle; new-board confirms; sends `RunRequested` to run settings | 058, 060, 065, 070; Continue reads 086 (hidden until 086 lands) |
| 062 | Settings screen | UI | The Settings modal from Title and Pause | 058, 059, 060 |
| 063 | Controls overlay | UI | Key-row table; mode groups; H/F1; help panel line | 058, 060 |
| 064 | First-run hints | UI + Logic | The ten mode hints and seven unit hints, triggers and order; `Callout` targets | 058, 059 (mode and unit hints fire once 071, 078, 080, 082–085 exist) |
| 065 | HUD frame per mode | UI | Split `PhaseHud` into a column of slots per mode — phase panel, credits chip, next wave, between waves, rewards list, attack setup, end of run — each slot its own small class. Empty slots hide; the column handles stacking, collapsing and the stats-panel fold | 058, 070 |
| 066 | Unit legend | UI | Legend modal (U, Title, Pause, unit icons); `UnitLegend.json` keyed by roster ids; tinted letter stamps until 076's icons; launch argument to open it | 058, 060, 071 |

**Who builds the mode screens — decided 2026-12-23 by the owner:** the 070+ stories build their own screens to this spec, inside 065's slots. Stories 078, 080, 082, 083, 084 and 085 already name the UI in their scope and ACs ("follow the UX spec"); 065 gives each its own slot file, so six stories stop colliding in `PhaseHud.cs`. **Follow-up for the game-modes epic:** those stories' File lists change from `PhaseHud.cs` to their slot, and each gains 065 as a dependency. 067–069 stay free.

| Screen in this spec | Built by |
|---|---|
| Sandbox attack panel (setup, Attack, Stop, Continue, Reset) | 078 |
| Sandbox Rewards… list, Scenarios tab | 079 |
| Credits chip, price and refund in the hover note, not-enough-credits refusal | 080 |
| Test refused: closed wall without gate | 081 |
| Between-waves panel (mend tool, repair all), end of run | 082 |
| Reward picker, active rewards list | 083 |
| Next-wave panel, boss mark | 084 |
| Challenge row | 085 |
| Continue run on Title (the save query) | 086 |

**Order:** 058 → 059 and 065 in parallel → 060 (after 065) → 061, 062, 063, 064, 066 in parallel (066 also after 071); 078, 080 and 082–085 need 058 and 065 before their UI work.

**Shared files:** 060, 061 and 065 touch `PhaseHud` / the HUD hit test (065 first, then 060 and 061 use its frame); 063 edits the help panel in `BlockPlacementController`; 059 adds an AO-strength method to `StateLightingController` and sensitivity setters to `OrbitCamera`. No UI story edits `PhaseMachine`, `WaveSet` or `SiegeDirector` beyond reading them and the front-end freeze.
