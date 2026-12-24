# Story 065 evidence: HUD frame per mode (2026-12-24)

All captures: Builds/SiegePreview (SiegePreviewBuild.BuildPreviewPlayer), 1920x1080 windowed, hidden desktop through
tools/run-hidden.ps1, each launch `--screenshot <png> --after 120`, board `--seed 173` so before and after show the same board.

## AC-1: before and after (today's five-wave game, no --mode argument)

before/ = commit 83f1907 code (PhaseHud.cs); after/ = story 065 code (HudFrame + PhaseSlot). Launches: plain (build.png),
`--siege-phase test` (test.png), `--siege-demo damage-review` (review.png). A pixel differs when any channel differs by more
than 8 of 255. Test: enemies move, so only the panel is compared.

```
build (plain launch)
help panel                   16,16 340x290                 0 of 98600    max delta 0
phase panel + route          1524,16 380x236               0 of 89680    max delta 0
stats panel                  1584,786 320x278              0 of 88960    max delta 2
whole frame                  0,0 1920x1080                 2 of 2073600  max delta 9
test (--siege-phase test)
phase panel                  1524,16 380x124               0 of 47120    max delta 0
review (--siege-demo damage-review)
help panel                   16,16 340x290                 0 of 98600    max delta 8
phase panel + restore        1524,16 380x296               0 of 112480   max delta 6
stats panel                  1584,686 320x378              0 of 120960   max delta 4
whole frame                  0,0 1920x1080               409 of 2073600  max delta 23
```

Result: every HUD panel is pixel-identical; the few whole-frame pixels are scene noise (smoke, particles) outside the panels.
EditMode suite: editmode.xml, 223 of 223 passed (22 new: HudColumnLayoutTests, HudFrameRegistrationTests).

## AC-2: clicks on panels never place or erase blocks

`--hud-demo <state> --hud-click-check`: a virtual Input System mouse (never the real desktop) clicks the centre of every
visible panel rect (phase panel, route and restore buttons, stub slots, help panel, stats panel) and counts the castle's blocks
before and after. A control click on open board must place a block, which shows the clicks do reach the placement controller.
In Test editing is off, so no click can place anything (no control). The last siege-build line is at UI scale 150 %.

```
EVIDENCE hud-click-check siege-build: phase Build, editing on; PhaseSlot no change; PhaseSlot no change; stub BetweenWavesSlot no change; stub NextWaveSlot no change; stub RewardsListSlot no change; help panel no change; stats panel (folded) no change; control board click at (480,540 0x0) placed a block; result no panel click changed the castle
EVIDENCE hud-click-check siege-build: phase Build, editing on; PhaseSlot no change; PhaseSlot no change; stub BetweenWavesSlot no change; stub NextWaveSlot no change; stub RewardsListSlot no change; help panel no change; stats panel no change; control board click at (480,270 0x0) placed a block; result no panel click changed the castle
EVIDENCE hud-click-check siege-review: phase Review, editing on; PhaseSlot no change; PhaseSlot no change; stub BetweenWavesSlot no change; stub RewardPickerSlot no change; stub RewardPickerSlot no change; stub RewardPickerSlot no change; stub RewardPickerSlot no change; stub RewardsListSlot no change; help panel no change; stats panel no change; control board click at (240,405 0x0) placed a block; result no panel click changed the castle
EVIDENCE hud-click-check siege-wave: phase Test, editing off; PhaseSlot no change; stub RewardsListSlot no change; control: no board click placed a block (editing off or no free point); result no panel click changed the castle
```

## AC-4: --hud-demo at 100 % and 150 %

demo-<state>-<scale>.png. Stub slots stand in for the placeholders at the spec's wireframe sizes. The review and report states
add `--siege-demo damage-review` to reach Review. Each launch logs the panels' rects and the overlap and on-screen checks:

```
hud-demo sandbox-attack: scale 1, screen 1920x1080, phase Test, mode Sandbox, panels: PhaseSlot (1524,16 380x124); overlaps none; off-screen none
hud-demo sandbox-attack: scale 1.5, screen 1920x1080, phase Test, mode Sandbox, panels: PhaseSlot (1326,24 570x186); overlaps none; off-screen none
hud-demo sandbox-build: scale 1, screen 1920x1080, phase Build, mode Sandbox, panels: stub AttackSetupSlot (1524,16 380x736); help panel (16,16 340x290); stats panel (1584,786 320x278); overlaps none; off-screen none
hud-demo sandbox-build: scale 1.5, screen 1920x1080, phase Build, mode Sandbox, panels: stub AttackSetupSlot (collapsed) (1326,24 570x270); help panel (24,24 510x435); stats panel (1416,639 480x417); overlaps none; off-screen none
hud-demo sandbox-report: scale 1, screen 1920x1080, phase Review, mode Sandbox, panels: PhaseSlot (1524,16 380x240); PhaseSlot (1524,264 380x48); help panel (16,16 340x290); stats panel (1584,686 320x378); overlaps none; off-screen none
hud-demo sandbox-report: scale 1.5, screen 1920x1080, phase Review, mode Sandbox, panels: PhaseSlot (1326,24 570x360); PhaseSlot (1326,396 570x72); help panel (24,24 510x435); stats panel (1416,489 480x567); overlaps none; off-screen none
hud-demo siege-build: scale 1, screen 1920x1080, phase Build, mode Siege, panels: PhaseSlot (1524,16 380x180); PhaseSlot (1524,204 380x48); stub BetweenWavesSlot (1524,426 380x200); stub NextWaveSlot (1524,260 380x158); stub RewardsListSlot (16,932 320x132); help panel (16,16 340x290); stats panel (1584,786 320x278); overlaps none; off-screen none
hud-demo siege-build: scale 1.5, screen 1920x1080, phase Build, mode Siege, panels: PhaseSlot (1326,24 570x270); PhaseSlot (1326,306 570x72); stub BetweenWavesSlot (1326,639 570x300); stub NextWaveSlot (1326,390 570x237); stub RewardsListSlot (24,858 480x198); help panel (24,24 510x435); stats panel (folded) (1416,996 480x60); overlaps none; off-screen none
hud-demo siege-review: scale 1, screen 1920x1080, phase Review, mode Siege, panels: PhaseSlot (1524,16 380x240); PhaseSlot (1524,264 380x48); stub BetweenWavesSlot (1524,320 380x200); stub RewardPickerSlot (502,332 300x360); stub RewardPickerSlot (810,332 300x360); stub RewardPickerSlot (1118,332 300x360); stub RewardPickerSlot (502,700 916x48); stub RewardsListSlot (16,932 320x132); help panel (16,16 340x290); stats panel (1584,686 320x378); overlaps none; off-screen none
hud-demo siege-review: scale 1.5, screen 1920x1080, phase Review, mode Siege, panels: PhaseSlot (1326,24 570x360); PhaseSlot (1326,396 570x72); stub BetweenWavesSlot (1326,480 570x300); stub RewardPickerSlot (606,228 228x540); stub RewardPickerSlot (846,228 228x540); stub RewardPickerSlot (1086,228 228x540); stub RewardPickerSlot (606,780 708x72); stub RewardsListSlot (24,858 480x198); help panel (24,24 510x435); stats panel (folded) (1416,996 480x60); overlaps none; off-screen none
hud-demo siege-wave: scale 1, screen 1920x1080, phase Test, mode Siege, panels: PhaseSlot (1524,16 380x124); stub RewardsListSlot (16,932 320x132); overlaps none; off-screen none
hud-demo siege-wave: scale 1.5, screen 1920x1080, phase Test, mode Siege, panels: PhaseSlot (1326,24 570x186); stub RewardsListSlot (24,858 480x198); overlaps none; off-screen none
```

Result: in all 12 states no slot overlaps another slot, the help panel or the stats panel, and none leaves the screen. At 150 %
in Siege Build and Review the column reaches the stats panel, which folds ("stats panel (folded)"); in Sandbox Build at 150 % the
attack setup starts collapsed and the stats panel stays open.

## Notes for the mode stories

- 083: at 150 % the centre's room between the help panel and the column is 708 px, so three 300 px cards (450 at 150 %) do not
  fit; the stub narrows them to 228 px. The picker must fit its cards into the width it is given.
- 082: Siege Build after a lost wave at 150 % (phase panel with route and restore buttons, next wave, between waves) reaches y = 1023
  at 150 %, past the folded stats header at 996. The spec removes the restore button from Siege (082), which makes it fit.
- The hover note follows the cursor; with the hidden desktop's cursor at 0,0 it sits behind the bottom-left list in the shots.
