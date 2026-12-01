## Technical Debt Register

Last updated: 2026-12-01
Total items: 8 | Estimated total effort: S x7 + M

| ID | Category | Description | Files | Effort | Impact | Priority | Status | Added | Sprint |
|----|----------|-------------|-------|--------|--------|----------|--------|-------|--------|
| TD-001 | Code Quality | Placeholder piece proportions (width fractions, offsets) hardcoded in the view instead of data — from production/epics/castle-architect/story-003-tile-solver.md | Assets/Scripts/TileSolver/TileSolverView.cs | S | Low | — | Open | 2026-11-01 | Backlog |
| TD-002 | Test | Solver validation lives in an editor menu command, not an automated EditMode test; evidence folder also holds a full preview-player build — from production/epics/castle-architect/story-003-tile-solver.md | Assets/Scripts/TileSolver/Editor/TileSolverPreviewBuild.cs, production/qa/evidence/story-003-tile-solver/ | S | Low | — | Open | 2026-11-01 | Backlog |
| TD-003 | Code Quality | Preview-scene block seeding positions and the 0.05 pick tolerance are hardcoded literals in the placement controller — from production/epics/castle-architect/story-003b-vertical-stacking.md | Assets/Scripts/Building/BlockPlacementController.cs | S | Low | — | Open | 2026-11-01 | Backlog |
| TD-004 | Test | Gallery panel has no retained screenshot; BuildingGallery scene has no player build method — from production/epics/castle-architect/story-011-art-clay-tile-ui.md | Assets/Scripts/TileSolver/BuildingGalleryPreview.cs, production/qa/evidence/story-011-art-clay-tile-ui/ | S | Low | — | Open | 2026-12-01 | Backlog |
| TD-005 | Code Quality | Invalid-placement ghost is still red; art bible 4.3 says never red — from production/epics/castle-architect/story-011-art-clay-tile-ui.md | Assets/Scripts/Building/PlacementHoverPreview.cs | S | Low | — | Open | 2026-12-01 | Backlog |
| TD-006 | Code Quality | Help panel title reads 'Castle Architect — Build' during Review — from production/epics/castle-architect/story-011-art-clay-tile-ui.md | Assets/Scripts/Building/BlockPlacementController.cs | S | Low | — | Open | 2026-12-01 | Backlog |
| TD-007 | Performance | OnGUI allocates per redraw: ClayUi.Measure creates a GUIContent, BlockPlacementController rebuilds its hint array — from production/epics/castle-architect/story-011-art-clay-tile-ui.md | Assets/Scripts/UI/ClayUi.cs, Assets/Scripts/Building/BlockPlacementController.cs | S | Low | — | Open | 2026-12-01 | Backlog |
| TD-008 | Code Quality | Hover ghost loads URP Unlit with Shader.Find, which a player build can strip; player-facing strings hard-coded — from production/epics/castle-architect/story-011-art-clay-tile-ui.md | Assets/Scripts/Building/PlacementHoverPreview.cs, Assets/Scripts/UI/ | M | Med | — | Open | 2026-12-01 | Backlog |
