# Smoke Test: Critical Paths

**Purpose**: Run these checks in under 15 minutes before a QA hand-off or a story that ends in a smoke check (story 087).
**Run via**: `/smoke-check` (reads this file when no QA plan has a "Smoke Test Scope").
**Update**: Add an entry when a new core system lands. Items marked *(from story NNN)* apply once that story is done.

Build first, then launch the player through the hidden desktop (`CLAUDE.md`, "Never interrupt the user's screen"):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/ci/build-windows.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-hidden.ps1 Builds/Windows/CastleArchitect.exe -screen-width 1280 -screen-height 720 -screen-fullscreen 0 --mode siege --seed 1234 --screenshot C:/abs/smoke-siege.png --after 600
```

To play a check yourself, run `Builds/Windows/CastleArchitect.exe` directly with the same arguments.

## Automated (always run)

1. The Edit Mode suite passes: `testcasecount` above 0 and no failures (`tests/README.md`, "Running Tests").
2. The Windows player builds: `tools/ci/build-windows.ps1` exits 0.

## Core Stability (always run)

3. With no arguments the player starts in Siege, on a random seed, without a crash; the seed is in the log. *(from story 070)*
4. `--mode siege --seed 1234` launches without a crash and builds the same board on two launches. *(from story 070)*
5. `--mode sandbox --seed 1234` launches without a crash, with no wave chips and no credits. *(from stories 070, 078)*

## Core Mechanic

6. Siege: build a closed wall with a gate, start wave 1, and the attack runs to its end (castle holds or falls) without a crash or a stuck unit.
7. Sandbox: set up an attack during Build, start it, and it runs to its end without a crash. *(from story 078)*

## Data Integrity

8. Castle save round trip: save a castle from the save panel, load it, and the castle is identical (blocks, gates, houses).
9. Siege run autosave: quit during Build, Continue, and credits, rewards, damage and the next wave preview are unchanged. *(from story 086)*

## Performance

10. No visible frame drops during a wave on this PC.
