using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.Building.Editor;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using CastleArchitect.View;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleArchitect.TileSolver.Editor
{
    /// <summary>Exhaustively validates mask coverage and shape classification, and builds a playable preview.</summary>
    public static class TileSolverPreviewBuild
    {
        private const string ScenePath = "Assets/Scripts/TileSolver/TileSolverPreview.unity";
        private const string GalleryScenePath = "Assets/Scripts/TileSolver/BuildingGallery.unity";
        private const string CatalogPath = "Assets/Scripts/TileSolver/PreviewTilePieceCatalog.asset";
        private const string PlayerPath = "Builds/TileSolverPreview/TileSolverPreview.exe";
        private const string Building = CastleLayouts.Building;

        /// <summary>Enumerate all 256 masks, prove side rejection and fallback, check incremental work and classify layouts.</summary>
        [MenuItem("Castle Architect/Tile Solver/Validate Solver")]
        public static void ValidateSolver()
        {
            var catalog = ScriptableObject.CreateInstance<TilePieceCatalog>();
            catalog.SetDefinitions(BuildDefinitions(null, null, null, null, null, null));
            try
            {
                for (int mask = 0; mask < 256; mask++)
                {
                    IReadOnlyList<TilePieceDefinition> candidates = catalog.Candidates((byte)mask);
                    if (candidates.Count == 0) throw new InvalidOperationException("Uncovered corner mask " + mask);
                    for (int pattern = 0; pattern < 16; pattern++)
                    for (int vertical = 0; vertical < 4; vertical++)
                    {
                        bool hasFallback = false;
                        foreach (TilePieceDefinition candidate in candidates)
                            if (candidate.Kind == TilePieceKind.Fallback && candidate.SideProfiles == pattern &&
                                candidate.BottomProfile == (vertical & 1) && candidate.TopProfile == (vertical >> 1))
                            {
                                hasFallback = true;
                                break;
                            }
                        if (!hasFallback)
                            throw new InvalidOperationException("Missing fallback for mask " + mask +
                                ", sides " + pattern + ", vertical " + vertical);
                    }
                }

                GridData grid = GridGenerator.Generate(new GridSettings(), Vector2Int.zero);
                ValidateProfiles(grid, catalog);
                string layouts = ValidateLayouts(grid, catalog);
                ValidateBuildingContext(grid, catalog);
                string groundStroke = ProfileLongStroke(grid, catalog);
                ValidateOverhangs(grid, catalog, groundStroke);
                Debug.Log("Tile solver validation passed: all 256 masks, 64 fallback profiles each, horizontal and vertical matching, stepped wall sides, block stacks, no collapse, deterministic cost, incremental budget, and layouts: " + layouts);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        private static void ValidateProfiles(GridData grid, TilePieceCatalog catalog)
        {
            var state = new CastleState(grid, CastleLayouts.Keep, 0);
            var settings = new TileSolverSettings { MillisecondsPerFrame = 0.01f };
            using (var solver = new TileSolverModel(grid, state, catalog, settings))
            {
                int wallQuad = -1, wallSide = -1, wallNeighbor = -1, neighborSide = -1;
                for (int q = 1; q < grid.Quads.Count && wallQuad < 0; q++)
                    for (int side = 0; side < 4; side++)
                        if (solver.TryGetNeighbor(q, side, out int adjacent, out int opposite) && adjacent != 0)
                        {
                            wallQuad = q; wallSide = side; wallNeighbor = adjacent; neighborSide = opposite;
                            break;
                        }
                if (wallQuad < 0) throw new InvalidOperationException("Could not find adjacent non-keep cells.");
                var first = new CellAddress(wallQuad, 0);
                var second = new CellAddress(wallNeighbor, 0);
                state.TryToggle(first, Building);
                if (solver.PendingCount <= 1)
                    throw new InvalidOperationException("An edit did not queue affected cells.");
                int processed = solver.ProcessFrame();
                if (processed < 1 || solver.PendingCount == 0)
                    throw new InvalidOperationException("The tiny per-frame budget drained all dirty work synchronously.");
                state.TryToggle(second, Building);

                byte mask = state.GetCornerMask(first);
                bool maskCompatibleButWrongSide = false;
                foreach (TilePieceDefinition candidate in catalog.Candidates(mask))
                    if (candidate.BlockTypeId == "wall" && candidate.Profile(wallSide) == 0)
                    {
                        maskCompatibleButWrongSide = true;
                        break;
                    }
                if (!maskCompatibleButWrongSide)
                    throw new InvalidOperationException("Test did not include an otherwise compatible wrong-side candidate.");

                TilePieceDefinition chosen = solver.Choose(first, mask, "wall");
                if (chosen.Profile(wallSide) != 1)
                    throw new InvalidOperationException("A mask-compatible wrong-side piece was not rejected.");
                TilePieceDefinition fallback = solver.Choose(first, 0, "wall");
                if (fallback.Kind != TilePieceKind.Fallback || fallback.Profile(wallSide) != 1)
                    throw new InvalidOperationException("Fallback did not solve a mask without featured pieces.");

                Drain(solver);
                if (!solver.TryGetTile(first, out ResolvedTile firstPiece) ||
                    !solver.TryGetTile(second, out ResolvedTile secondPiece) ||
                    firstPiece.Piece.Profile(wallSide) != secondPiece.Piece.Profile(neighborSide))
                    throw new InvalidOperationException("Resolved neighbours have mismatched side IDs.");

                var repeat = solver.Choose(first, state.GetCornerMask(first), firstPiece.BlockTypeId);
                if (repeat.Id != firstPiece.Piece.Id)
                    throw new InvalidOperationException("Position-based cost jitter is not repeatable.");

                var middle = new CellAddress(first.QuadIndex, 1);
                var upper = new CellAddress(first.QuadIndex, 2);
                if (!state.TryPlace(middle, Building) || !state.TryPlace(upper, Building))
                    throw new InvalidOperationException("Could not create a supported stack.");
                Drain(solver);
                if (!solver.TryGetTile(first, out ResolvedTile lowerTile) ||
                    !solver.TryGetTile(middle, out ResolvedTile middleTile) ||
                    !solver.TryGetTile(upper, out ResolvedTile upperTile) ||
                    lowerTile.Piece.TopProfile != 1 || middleTile.Piece.BottomProfile != 1 ||
                    middleTile.Piece.TopProfile != 1 || upperTile.Piece.BottomProfile != 1 ||
                    upperTile.Piece.TopProfile != 0 || middleTile.Piece.Profile(wallSide) != 0)
                    throw new InvalidOperationException("Vertical profiles or stepped wall sides did not resolve.");
                if (!state.TryRemove(middle) || !state.TryGetBlock(upper, out _))
                    throw new InvalidOperationException("Removing a mid-stack block collapsed the block above.");
                Drain(solver);
                if (!solver.TryGetTile(first, out lowerTile) ||
                    !solver.TryGetTile(upper, out upperTile) ||
                    lowerTile.Piece.TopProfile != 0 || upperTile.Piece.BottomProfile != 0)
                    throw new InvalidOperationException("Exposed vertical faces did not resolve after removal.");
                CheckSolverAgrees(grid, state, solver, "profiles");
            }
        }

        /// <summary>
        /// Story 003c layouts: straight line, L corners (valence 4 and valence 3), T junction, 2x2 block, six-cell
        /// house, lone block, diagonal-only contact, a block beside the keep, a block on one cell of a house, and a
        /// one-cell gap in a wall. Each is checked through the classifier and through the incremental solver.
        /// </summary>
        private static string ValidateLayouts(GridData grid, TilePieceCatalog catalog)
        {
            var topology = new QuadTopology(grid);
            var log = new StringBuilder();

            List<int> line = CastleLayouts.FindLine(grid, topology, 5, 0);
            RunLayout(grid, catalog, "straight line", Ground(line), null, (state, solver) =>
            {
                foreach (int q in line) CastleLayouts.Expect(state, new CellAddress(q, 0), CellShape.Wall, "straight line");
            });
            log.Append("line=").Append(CastleLayouts.Join(line)).Append(' ');

            foreach (int valence in new[] { 4, 3 })
            {
                int[] corner = CastleLayouts.FindCorner(grid, topology, valence);
                var cells = new List<int> { corner[0], corner[1], corner[2] };
                string name = "L corner (valence " + valence + ")";
                RunLayout(grid, catalog, name, Ground(cells), null, (state, solver) =>
                {
                    CellShape expected = valence == 3 ? CellShape.House : CellShape.Wall;
                    foreach (int q in cells) CastleLayouts.Expect(state, new CellAddress(q, 0), expected, name);
                });
                log.Append("L").Append(valence).Append('=').Append(CastleLayouts.Join(cells)).Append(' ');
            }

            int[] junction = CastleLayouts.FindJunction(grid, topology);
            RunLayout(grid, catalog, "T junction", Ground(junction), null, (state, solver) =>
            {
                foreach (int q in junction) CastleLayouts.Expect(state, new CellAddress(q, 0), CellShape.Wall, "T junction");
            });
            var junctionBase = new CellAddress(junction[1], 0);
            var junctionMiddle = new CellAddress(junction[1], 1);
            var junctionTop = new CellAddress(junction[1], 2);
            RunLayout(grid, catalog, "tower on wall junction", Ground(junction),
                new[] { junctionMiddle, junctionTop }, (state, solver) =>
                {
                    foreach (CellAddress level in new[] { junctionBase, junctionMiddle, junctionTop })
                    {
                        CastleLayouts.Expect(state, level, CellShape.Tower, "tower from ground to crown");
                        ExpectFinish(solver, level, TilePieceKind.Tower,
                            level.Equals(junctionTop), "tower from ground to crown");
                    }
                    if (!state.TryRemove(junctionTop))
                        throw new InvalidOperationException("Could not remove tower crown.");
                    Drain(solver);
                    CastleLayouts.Expect(state, junctionBase, CellShape.Tower, "shortened tower base");
                    if (!state.TryRemove(junctionMiddle))
                        throw new InvalidOperationException("Could not remove tower middle.");
                    Drain(solver);
                    CastleLayouts.Expect(state, junctionBase, CellShape.Wall, "restored wall junction");
                    CheckSolverAgrees(grid, state, solver, "restored wall junction");
                    if (!state.Undo()) throw new InvalidOperationException("Could not restore tower middle.");
                    Drain(solver);
                    CastleLayouts.Expect(state, junctionBase, CellShape.Tower, "undone tower removal");
                    if (!state.TryPlace(new CellAddress(junction[0], 1), Building))
                        throw new InvalidOperationException("Could not extend the upper wall.");
                    Drain(solver);
                    CastleLayouts.Expect(state, junctionBase, CellShape.Wall, "upper wall extension");
                    CheckSolverAgrees(grid, state, solver, "upper wall extension");
                    if (!state.Undo()) throw new InvalidOperationException("Could not undo upper wall extension.");
                    Drain(solver);
                    CastleLayouts.Expect(state, junctionBase, CellShape.Tower, "restored tower column");
                    CheckSolverAgrees(grid, state, solver, "restored tower column");
                });
            log.Append("T=").Append(CastleLayouts.Join(junction)).Append(' ');

            List<int> block = CastleLayouts.FindBlock(grid, topology, 0);
            RunLayout(grid, catalog, "2x2 block", Ground(block), null, (state, solver) =>
            {
                foreach (int q in block)
                {
                    CastleLayouts.Expect(state, new CellAddress(q, 0), CellShape.House, "2x2 block");
                    ExpectFinish(solver, new CellAddress(q, 0), TilePieceKind.House, true, "2x2 block");
                }
            });
            log.Append("block=").Append(CastleLayouts.Join(block)).Append(' ');

            List<int> six = FindSixCellHouse(grid, topology);
            RunLayout(grid, catalog, "six-cell house", Ground(six), null, (state, solver) =>
            {
                foreach (int q in six) CastleLayouts.Expect(state, new CellAddress(q, 0), CellShape.House, "six-cell house");
            });
            log.Append("house6=").Append(CastleLayouts.Join(six)).Append(' ');

            ValidateLongHouseConnection(grid, topology, catalog);

            int lone = CastleLayouts.InteriorQuads(grid, topology)[0];
            RunLayout(grid, catalog, "lone block", Ground(new[] { lone }), null, (state, solver) =>
            {
                CastleLayouts.Expect(state, new CellAddress(lone, 0), CellShape.Tower, "lone block");
                ExpectFinish(solver, new CellAddress(lone, 0), TilePieceKind.Tower, true, "lone block");
            });
            log.Append("lone=").Append(lone).Append(' ');

            int[] diagonal = FindDiagonalPair(grid, topology);
            RunLayout(grid, catalog, "diagonal contact", Ground(diagonal), null, (state, solver) =>
            {
                foreach (int q in diagonal) CastleLayouts.Expect(state, new CellAddress(q, 0), CellShape.Tower, "diagonal contact");
            });

            int besideKeep = topology.GetNeighbor(0, 0) >= 0 ? topology.GetNeighbor(0, 0) : FirstNeighbor(topology, 0);
            RunLayout(grid, catalog, "beside keep", Ground(new[] { besideKeep }), null, (state, solver) =>
            {
                CastleLayouts.Expect(state, new CellAddress(besideKeep, 0), CellShape.Wall, "beside keep");
                CastleLayouts.Expect(state, state.KeepCell, CellShape.Keep, "beside keep");
            });

            List<int> houseBase = CastleLayouts.FindBlock(grid, topology, 1);
            var top = new CellAddress(houseBase[0], 1);
            RunLayout(grid, catalog, "roof room on a house", Ground(houseBase), new[] { top }, (state, solver) =>
            {
                foreach (int q in houseBase)
                {
                    CastleLayouts.Expect(state, new CellAddress(q, 0), CellShape.House, "roof room on a house");
                    ExpectFinish(solver, new CellAddress(q, 0), TilePieceKind.House, q != top.QuadIndex, "roof room on a house");
                }
                CastleLayouts.Expect(state, top, CellShape.House, "roof room on a house");
                ExpectFinish(solver, top, TilePieceKind.House, true, "roof room on a house");
                if (!state.TryRemove(top) || !state.Undo())
                    throw new InvalidOperationException("Roof room removal/undo failed.");
                Drain(solver);
                CheckSolverAgrees(grid, state, solver, "restored roof room");
            });
            log.Append("houseTop=").Append(CastleLayouts.Join(houseBase)).Append("+1:").Append(top.QuadIndex).Append(' ');

            int upperNeighbor = -1;
            foreach (int candidate in houseBase)
                if (candidate != houseBase[0] &&
                    CastleLayouts.SideToward(topology, houseBase[0], candidate) >= 0)
                { upperNeighbor = candidate; break; }
            if (upperNeighbor < 0) throw new InvalidOperationException("House has no upper wing edge.");
            var upperPair = new[] { new CellAddress(houseBase[0], 1),
                new CellAddress(upperNeighbor, 1) };
            RunLayout(grid, catalog, "two-cell upper house wing", Ground(houseBase), upperPair,
                (state, solver) =>
                {
                    foreach (CellAddress cell in upperPair)
                    {
                        CastleLayouts.Expect(state, cell, CellShape.House, "upper house wing");
                        ExpectFinish(solver, cell, TilePieceKind.House, true, "upper house wing");
                    }
                    if (!state.TryRemove(upperPair[0]))
                        throw new InvalidOperationException("Could not shorten the upper house wing.");
                    Drain(solver);
                    CastleLayouts.Expect(state, upperPair[1], CellShape.House,
                        "shortened upper house wing");
                    CheckSolverAgrees(grid, state, solver, "shortened upper house wing");
                });

            var gapped = new List<int>(line);
            gapped.RemoveAt(2);
            var gate = new CellAddress(line[2], 0);
            RunLayout(grid, catalog, "one-cell gap", Ground(gapped), null, (state, solver) =>
            {
                CastleLayouts.Expect(state, gate, CellShape.Gate, "one-cell gap");
                ExpectFinish(solver, gate, TilePieceKind.Gate, true, "one-cell gap");
                foreach (int q in gapped) CastleLayouts.Expect(state, new CellAddress(q, 0), CellShape.Wall, "one-cell gap");
                var towerFlank = new CellAddress(line[1], 1);
                if (!state.TryPlace(towerFlank, Building))
                    throw new InvalidOperationException("Could not stack a tower beside the gate.");
                Drain(solver);
                CastleLayouts.Expect(state, new CellAddress(line[1], 0), CellShape.Tower,
                    "gate-side tower base");
                CastleLayouts.Expect(state, gate, CellShape.Gate, "gate beside grounded tower");
                CheckSolverAgrees(grid, state, solver, "gate beside grounded tower");
                if (!state.TryRemove(towerFlank))
                    throw new InvalidOperationException("Could not remove the gate-side tower.");
                Drain(solver);
                CastleLayouts.Expect(state, new CellAddress(line[1], 0), CellShape.Wall,
                    "gate-side wall restored");
                if (!state.TryPlace(new CellAddress(gate.QuadIndex, 1), Building))
                    throw new InvalidOperationException("one-cell gap: the gate did not support a block above it.");
                Drain(solver);
                CheckSolverAgrees(grid, state, solver, "block over gate");
                ExpectFinish(solver, gate, TilePieceKind.Gate, false, "block over gate");
                if (!state.TryRemove(new CellAddress(line[1], 0))) throw new InvalidOperationException("Could not remove a flank.");
                Drain(solver);
                CastleLayouts.Expect(state, gate, CellShape.Empty, "flank removed");
                if (!solver.TryGetTile(gate, out ResolvedTile gone) || gone.BlockTypeId != null)
                    throw new InvalidOperationException("flank removed: the solver still draws a gate.");
                CheckSolverAgrees(grid, state, solver, "flank removed");
                if (!state.Undo()) throw new InvalidOperationException("Undo failed.");
                Drain(solver);
                CastleLayouts.Expect(state, gate, CellShape.Gate, "flank restored by undo");
                CheckSolverAgrees(grid, state, solver, "flank restored by undo");
            });
            log.Append("gap=").Append(CastleLayouts.Join(gapped)).Append(" gate=").Append(gate.QuadIndex).Append(' ');

            int[] courtyard = FindGalleryCourtyard(grid, topology, out int courtyardHole);
            RunLayout(grid, catalog, "courtyard hole", Ground(courtyard), null, (state, solver) =>
            {
                var hole = new CellAddress(courtyardHole, 0);
                CastleLayouts.Expect(state, hole, CellShape.Empty, "courtyard center");
                foreach (int q in courtyard)
                    CastleLayouts.Expect(state, new CellAddress(q, 0), CellShape.House, "courtyard ring");
                if (!state.TryRemove(new CellAddress(courtyard[0], 0)))
                    throw new InvalidOperationException("Could not open the courtyard ring.");
                Drain(solver);
                CheckSolverAgrees(grid, state, solver, "opened courtyard ring");
                if (!state.Undo()) throw new InvalidOperationException("Could not restore courtyard ring.");
                Drain(solver);
                CheckSolverAgrees(grid, state, solver, "restored courtyard ring");
                foreach (int q in courtyard)
                    CastleLayouts.Expect(state, new CellAddress(q, 0), CellShape.House, "restored courtyard ring");
                foreach (int q in courtyard)
                    if (!state.IsTerrace(new CellAddress(q, 0)))
                        throw new InvalidOperationException("Courtyard ring lost its terrace form.");
            });

            int[] terraceUpper = FindGalleryTerraceUpper(grid, topology, courtyard, courtyardHole);
            var terraceGround = new HashSet<int>(courtyard);
            foreach (int q in terraceUpper) terraceGround.Add(q);
            RunLayout(grid, catalog, "courtyard terrace stairs", Ground(terraceGround),
                Upper(terraceUpper), (state, solver) =>
                {
                    bool stairEdge = false;
                    foreach (int q in courtyard)
                    {
                        var cell = new CellAddress(q, 0);
                        if (!state.IsTerrace(cell)) continue;
                        BuildingCellContext context = BuildingCellContext.Build(state, cell);
                        for (int side = 0; side < 4; side++)
                            stairEdge |= context.Edge(side).NeighborAboveShape == CellShape.House;
                    }
                    if (!stairEdge) throw new InvalidOperationException("Terrace has no stepped edge.");
                });

            var bridgeCenter = new CellAddress(line[2], 1);
            RunLayout(grid, catalog, "bridge arch", Ground(new[] { line[1], line[3] }),
                new[] { new CellAddress(line[1], 1), new CellAddress(line[3], 1) },
                (state, solver) =>
                {
                    if (!state.CanPlace(bridgeCenter, Building) ||
                        !state.TryPlace(bridgeCenter, Building) || !state.IsBridge(bridgeCenter))
                        throw new InvalidOperationException("Supported bridge did not form.");
                    Drain(solver);
                    CheckSolverAgrees(grid, state, solver, "placed bridge");
                    // Story 013: the bridge is a span of the reach rule. Without its pier it is an overhang within
                    // reach of the other pier, so it stays, no longer an arch, and needs no column.
                    if (!state.TryRemove(new CellAddress(line[1], 0)) ||
                        !state.TryGetBlock(bridgeCenter, out _) || state.IsBridge(bridgeCenter) ||
                        state.Columns.Count != 0)
                        throw new InvalidOperationException("Removing a bridge pier did not leave a column-free overhang.");
                    Drain(solver);
                    CheckSolverAgrees(grid, state, solver, "removed bridge pier");
                    if (!state.Undo() || !state.IsBridge(bridgeCenter))
                        throw new InvalidOperationException("Undo did not restore bridge and pier.");
                    Drain(solver);
                    CheckSolverAgrees(grid, state, solver, "restored bridge");
                });

            List<int> mixedHouse = FindSixCellHouse(grid, topology);
            int[] wallRun = FindGalleryWallRun(grid, topology, mixedHouse);
            var mixed = new List<int>(mixedHouse);
            mixed.AddRange(wallRun);
            int towerQuad = wallRun[wallRun.Length - 1];
            RunLayout(grid, catalog, "wall to tower", Ground(mixed),
                new[] { new CellAddress(towerQuad, 1) }, (state, solver) =>
                {
                    CastleLayouts.Expect(state, new CellAddress(towerQuad, 0), CellShape.Tower,
                        "tower base");
                    CastleLayouts.Expect(state, new CellAddress(towerQuad, 1), CellShape.Tower,
                        "tower upper");
                    CastleLayouts.Expect(state, new CellAddress(wallRun[1], 0), CellShape.Wall,
                        "wall to tower");
                });

            RunLayout(grid, catalog, "stable color", Ground(block), null, (state, solver) =>
            {
                var painted = new CellAddress(block[0], 0);
                if (!state.TryPlace(painted, Building, 2))
                    throw new InvalidOperationException("Could not recolor house block.");
                Drain(solver);
                if (!solver.TryGetTile(painted, out ResolvedTile colorTile) ||
                    colorTile.ColorIndex != 2)
                    throw new InvalidOperationException("Recolor did not redraw the resolved tile.");
                if (!state.Undo()) throw new InvalidOperationException("Could not undo recolor.");
                Drain(solver);
                if (!solver.TryGetTile(painted, out colorTile) || colorTile.ColorIndex != 0)
                    throw new InvalidOperationException("Undo did not restore the original color.");
            });

            ValidateIncremental(grid, catalog, block);
            log.Append("line7=").Append(CastleLayouts.Join(CastleLayouts.FindLine(grid, topology, 7, 0)));
            Debug.Log("LAYOUTS " + log);
            return "line, L corner (valence 4 and 3), T junction with grounded tower, 2x2 block, six-cell house, lone block, diagonal contact, beside keep, roof room and upper house wing, gate gap, courtyard terrace, bridge arch with support removal, wall to tower, stable color";
        }

        private static void ValidateLongHouseConnection(GridData grid, QuadTopology topology,
            TilePieceCatalog catalog)
        {
            List<int> line = CastleLayouts.FindLine(grid, topology, 7, 0);
            List<int> footprint = null, farCore = null;
            foreach (int firstVertex in topology.GetCorners(line[0]))
            {
                IReadOnlyList<int> near = topology.GetVertexQuads(firstVertex);
                if (near.Count < 4) continue;
                foreach (int lastVertex in topology.GetCorners(line[line.Count - 1]))
                {
                    IReadOnlyList<int> far = topology.GetVertexQuads(lastVertex);
                    if (far.Count < 4 || near.Contains(line[3]) || far.Contains(line[3])) continue;
                    var occupied = new HashSet<int>(line);
                    foreach (int quad in near) occupied.Add(quad);
                    foreach (int quad in far) occupied.Add(quad);
                    Func<CellAddress, CellOccupant> contents = cell =>
                        cell.HeightStep == 0 && occupied.Contains(cell.QuadIndex) ?
                            CellOccupant.Block : CellOccupant.Empty;
                    var middle = new CellAddress(line[3], 0);
                    if (CellClassifier.Classify(topology, contents, middle) != CellShape.House)
                        continue;
                    var removable = new List<int>();
                    foreach (int quad in far)
                        if (!line.Contains(quad) && !near.Contains(quad))
                        { occupied.Remove(quad); removable.Add(quad); }
                    if (CellClassifier.Classify(topology, contents, middle) != CellShape.Wall)
                        continue;
                    foreach (int quad in removable) occupied.Add(quad);
                    footprint = new List<int>(occupied);
                    farCore = removable;
                    break;
                }
                if (footprint != null) break;
            }
            if (footprint == null) throw new InvalidOperationException("No long house link fixture.");

            RunLayout(grid, catalog, "long house connection", Ground(footprint), null,
                (state, solver) =>
                {
                    var middle = new CellAddress(line[3], 0);
                    CastleLayouts.Expect(state, middle, CellShape.House, "linked house cores");
                    foreach (int quad in farCore)
                        if (!state.TryRemove(new CellAddress(quad, 0)))
                            throw new InvalidOperationException("Could not remove the far house core.");
                    Drain(solver);
                    CastleLayouts.Expect(state, middle, CellShape.Wall,
                        "dead-end wall after removing the far core");
                    CheckSolverAgrees(grid, state, solver, "long house connection removed");
                });
        }

        /// <summary>Completing a 2x2 from an L turns three walls into houses incrementally; undo/redo restore the same pieces.</summary>
        private static void ValidateIncremental(GridData grid, TilePieceCatalog catalog, List<int> block)
        {
            var state = new CastleState(grid, CastleLayouts.Keep, 0);
            var settings = new TileSolverSettings { MillisecondsPerFrame = 0.01f };
            using (var solver = new TileSolverModel(grid, state, catalog, settings))
            {
                for (int i = 0; i < 3; i++) state.TryPlace(new CellAddress(block[i], 0), Building);
                Drain(solver);
                for (int i = 0; i < 3; i++)
                    CastleLayouts.Expect(state, new CellAddress(block[i], 0), CellShape.Wall, "three of a 2x2");
                string walls = PieceSnapshot(grid, solver);

                state.TryPlace(new CellAddress(block[3], 0), Building);
                int queued = solver.PendingCount;
                if (queued == 0 || solver.ProcessFrame() < 1 || solver.PendingCount == 0)
                    throw new InvalidOperationException("Completing a 2x2 was not spread over frames by the budget.");
                if (queued > 3 * 64)
                    throw new InvalidOperationException("An edit queued " + queued + " cells, more than its local neighbourhood.");
                Drain(solver);
                CheckSolverAgrees(grid, state, solver, "completed 2x2");
                foreach (int q in block)
                    if (!solver.TryGetTile(new CellAddress(q, 0), out ResolvedTile tile) || tile.Shape != CellShape.House)
                        throw new InvalidOperationException("Incremental update did not reclassify walls into a house.");
                string houses = PieceSnapshot(grid, solver);

                if (!state.Undo()) throw new InvalidOperationException("Undo failed.");
                Drain(solver);
                if (PieceSnapshot(grid, solver) != walls) throw new InvalidOperationException("Undo did not restore the same wall pieces.");
                if (!state.Redo()) throw new InvalidOperationException("Redo failed.");
                Drain(solver);
                if (PieceSnapshot(grid, solver) != houses) throw new InvalidOperationException("Redo did not restore the same house pieces.");
            }
        }

        private const string OverhangLogPath =
            "production/qa/evidence/story-013-overhangs-auto-columns/validation.log";
        // Story 013 budgets: story 003c's measured 8.9 ms place and 4.4 ms solve, plus 50%.
        private const double StrokePlaceBudgetMs = 14.0;
        private const double StrokeSolveBudgetMs = 7.0;

        /// <summary>
        /// Story 013: the reach rule and its columns. An overhang at N and N + 1, a 2N and a 2N + 1 bridge, a house in the
        /// air, a 3-tier aqueduct, a column broken in the siege causing a cascade fall, undo/redo of each, and a
        /// 100-cell stroke in the air with its columns, timed. Writes the results to the story's validation.log.
        /// </summary>
        private static void ValidateOverhangs(GridData grid, TilePieceCatalog catalog, string groundStroke)
        {
            var topology = new QuadTopology(grid);
            var log = new List<string> { "Story 013 overhangs and auto-columns: ValidateSolver() " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
            int n = new BuildSettings().MaxOverhang;
            log.Add("MaxOverhang N = " + n + ", levels = " + new BuildSettings().HeightStepCount);

            // Overhang at N, then N + 1: no column, then exactly one under the (N + 1)th cell.
            List<int> line = CastleLayouts.FindLine(grid, topology, 2 * n + 3, 0);
            WithCastle(grid, catalog, (state, solver) =>
            {
                Place(state, line[0], 0);
                for (int i = 0; i <= n; i++) Place(state, line[i], 1);
                ExpectColumns(state, "", "overhang at N");
                string atN = Snapshot(state);
                Place(state, line[n + 1], 1);
                ExpectColumns(state, line[n + 1] + ":0", "overhang at N+1");
                string atN1 = Snapshot(state);
                ExpectUndoRedo(state, atN, atN1, "overhang at N+1");
                Drain(solver);
                CheckSolverAgrees(grid, state, solver, "overhang");
                log.Add("PASS overhang at N: no column; at N+1: one column under cell N+1; undo/redo restores both");
            });

            // A 2N bridge needs no column; a 2N + 1 bridge gets one, in the middle. Both are arched spans.
            foreach (int run in new[] { 2 * n, 2 * n + 1 })
            {
                List<int> bridge = CastleLayouts.FindLine(grid, topology, run + 2, 0);
                WithCastle(grid, catalog, (state, solver) =>
                {
                    Place(state, bridge[0], 0);
                    Place(state, bridge[run + 1], 0);
                    Place(state, bridge[0], 1);
                    Place(state, bridge[run + 1], 1);
                    string before = Snapshot(state);
                    for (int i = 1; i <= run; i++) Place(state, bridge[i], 1);
                    string middle = run == 2 * n ? "" : bridge[n + 1] + ":0";
                    ExpectColumns(state, middle, run + "-cell bridge");
                    var span = new List<CellAddress>();
                    if (!state.TryGetSpan(new CellAddress(bridge[1], 1), span, out _, out _, out _, out _) ||
                        span.Count != (run == 2 * n ? run : n))
                        throw new InvalidOperationException(run + "-cell bridge: wrong span length " + span.Count);
                    string after = Snapshot(state);
                    for (int i = 0; i < run; i++) state.Undo();
                    if (Snapshot(state) != before) throw new InvalidOperationException(run + "-cell bridge: undo failed");
                    for (int i = 0; i < run; i++) state.Redo();
                    if (Snapshot(state) != after) throw new InvalidOperationException(run + "-cell bridge: redo failed");
                    Drain(solver);
                    CheckSolverAgrees(grid, state, solver, run + "-cell bridge");
                    log.Add("PASS " + run + "-cell bridge (" + (run == 2 * n ? "2N" : "2N+1") + "): columns [" +
                        middle + "], span length " + span.Count + ", undo/redo exact");
                });
            }

            // A house in the air: a 2x2 floor on level 1 beside one held block, classified as a house.
            List<int> block = CastleLayouts.FindBlock(grid, topology, 0);
            WithCastle(grid, catalog, (state, solver) =>
            {
                Place(state, block[0], 0);
                foreach (int quad in block) Place(state, quad, 1);
                int air = 0;
                foreach (int quad in block)
                {
                    var cell = new CellAddress(quad, 1);
                    if (state.Classify(cell) != CellShape.House)
                        throw new InvalidOperationException("Air house cell " + quad + " is " + state.Classify(cell));
                    if (state.IsAir(cell)) air++;
                }
                if (air != 3) throw new InvalidOperationException("Air house: expected 3 cells in the air, got " + air);
                string after = Snapshot(state);
                ExpectUndoRedo(state, null, after, "air house");
                Drain(solver);
                CheckSolverAgrees(grid, state, solver, "air house");
                log.Add("PASS house in the air: 2x2 on level 1, 3 cells in the air, all House, columns [" +
                    ColumnList(state) + "], undo/redo exact");
            });

            // Tiers: decks on levels 1, 3 and 5 between two towers. Each tier's piers stand on the deck below.
            List<int> aqueduct = CastleLayouts.FindLine(grid, topology, 7, 0);
            WithCastle(grid, catalog, (state, solver) =>
            {
                int top = state.MaximumHeightSteps - 1;
                for (int level = 0; level <= top; level++)
                {
                    Place(state, aqueduct[0], level);
                    Place(state, aqueduct[6], level);
                }
                for (int deck = 1; deck <= top; deck += 2)
                    for (int i = 1; i <= 5; i++) Place(state, aqueduct[i], deck);
                foreach (CellAddress column in state.Columns)
                {
                    int deckAbove = column.HeightStep + 1;
                    while (state.IsColumn(new CellAddress(column.QuadIndex, deckAbove))) deckAbove++;
                    if (deckAbove % 2 != 1) throw new InvalidOperationException("Aqueduct column under a non-deck level.");
                    var below = new CellAddress(column.QuadIndex, column.HeightStep - 1);
                    if (column.HeightStep > 0 && !state.IsColumn(below) && !state.TryGetBlock(below, out _))
                        throw new InvalidOperationException("Aqueduct column floats.");
                    if (deckAbove > 1 && column.HeightStep != deckAbove - 1)
                        throw new InvalidOperationException("Aqueduct upper pier did not stop on the deck below.");
                }
                foreach (KeyValuePair<CellAddress, BlockRecord> placed in state.Blocks)
                    if (state.IsAir(placed.Key) && !state.IsBridge(placed.Key))
                        throw new InvalidOperationException("Aqueduct has an air block that is not part of a span: " +
                            placed.Key.QuadIndex + ":" + placed.Key.HeightStep);
                EnemyPathCheck(state, aqueduct, log);
                Drain(solver);
                CheckSolverAgrees(grid, state, solver, "aqueduct");
                log.Add("PASS 3-tier aqueduct (decks 1, 3, " + top + "): columns [" + ColumnList(state) +
                    "]; upper piers stop on the deck below; every air block is in an arched span");
            });

            // Siege: freeze, break the last column of a long overhang, and everything beyond reach falls, repeatedly.
            List<int> reach = CastleLayouts.FindLine(grid, topology, 3 * n + 3, 0);
            WithCastle(grid, catalog, (state, solver) =>
            {
                Place(state, reach[0], 0);
                for (int i = 0; i < reach.Count; i++) Place(state, reach[i], 1);
                int last = reach.Count - 1;
                Place(state, reach[last], 2);
                CastleSnapshot snapshot = state.Capture();
                string built = Snapshot(state);
                string columns = ColumnList(state);
                var lastColumn = new CellAddress(reach[2 * n + 2], 0);
                if (!state.IsColumn(lastColumn))
                    throw new InvalidOperationException("Siege: no column at cell 2N+2; columns [" + columns + "]");
                state.FreezeColumns();
                if (!state.TryBreakColumn(lastColumn)) throw new InvalidOperationException("Siege: column did not break.");
                for (int i = 2 * n + 2; i <= last; i++)
                    if (state.TryGetBlock(new CellAddress(reach[i], 1), out _))
                        throw new InvalidOperationException("Siege: block " + i + " beyond reach did not fall.");
                if (state.TryGetBlock(new CellAddress(reach[last], 2), out _))
                    throw new InvalidOperationException("Siege: the stacked block did not fall in the cascade.");
                for (int i = 0; i < 2 * n + 2; i++)
                    if (!state.TryGetBlock(new CellAddress(reach[i], 1), out _))
                        throw new InvalidOperationException("Siege: block " + i + " within reach fell.");
                foreach (CellAddress column in state.Columns)
                    if (column.QuadIndex == reach[2 * n + 2])
                        throw new InvalidOperationException("Siege: a column was regenerated during the Test phase.");
                string fallenColumns = ColumnList(state);
                if (!state.Restore(snapshot) || Snapshot(state) != built)
                    throw new InvalidOperationException("Siege: restoring the snapshot did not bring back the castle and columns.");
                if (!state.Undo() || Snapshot(state) == built || !state.Redo() || Snapshot(state) != built)
                    throw new InvalidOperationException("Siege: restore was not one undoable step.");
                Drain(solver);
                CheckSolverAgrees(grid, state, solver, "siege restore");
                log.Add("PASS siege cascade: columns before [" + columns + "], after break [" + fallenColumns +
                    "]; cells 2N+2..end and the block stacked on the end fell; no column regenerated while frozen; " +
                    "Restore brought back castle and columns as one undoable step");
            });

            // The same through the siege's own path: HealthModel damage breaks the column (the demo layout).
            List<int> demo = CastleLayouts.FindLine(grid, topology, 3 * n + 5, 0);
            WithCastle(grid, catalog, (state, solver) =>
            {
                Place(state, demo[0], 0);
                for (int i = 0; i < demo.Count; i++) Place(state, demo[i], 1);
                int last = demo.Count - 1;
                Place(state, demo[last], 2);
                Place(state, demo[last - 1], 2);
                var column = new CellAddress(demo[3 * n + 3], 0);
                if (!state.IsColumn(column))
                    throw new InvalidOperationException("Health siege: no column at 3N+3; columns [" + ColumnList(state) + "]");
                var health = new CastleArchitect.Siege.HealthModel(state,
                    new CastleArchitect.Siege.HealthSettings(25f, 60f, 80f, 100f, 150f, 70f, 0.8f, 0.4f));
                state.FreezeColumns();
                if (!health.Damage(column, health.MaxHealthOf(column)))
                    throw new InvalidOperationException("Health siege: full damage did not destroy the column.");
                var left = new List<string>();
                for (int i = 3 * n + 3; i <= last; i++)
                    for (int level = 1; level <= 2; level++)
                        if (state.TryGetBlock(new CellAddress(demo[i], level), out _)) left.Add(i + ":" + level);
                health.Dispose();
                if (left.Count > 0)
                    throw new InvalidOperationException("Health siege: blocks beyond reach still stand: " +
                        string.Join(",", left) + "; columns [" + ColumnList(state) + "]");
                log.Add("PASS siege through HealthModel: destroying the column at 3N+3 dropped every block beyond reach, " +
                    "including the two stacked on the end");
            });

            // A 100-cell connected stroke on level 1, from one held block: the columns come with it.
            var interior = new HashSet<int>(CastleLayouts.InteriorQuads(grid, topology));
            int start = -1;
            foreach (int quad in interior) { start = quad; break; }
            var chosen = new HashSet<int> { start };
            var frontier = new Queue<int>();
            frontier.Enqueue(start);
            var stroke = new List<int>();
            while (frontier.Count > 0 && stroke.Count < 100)
            {
                int quad = frontier.Dequeue();
                stroke.Add(quad);
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = topology.GetNeighbor(quad, side);
                    if (interior.Contains(neighbor) && chosen.Add(neighbor)) frontier.Enqueue(neighbor);
                }
            }
            WithCastle(grid, catalog, (state, solver) =>
            {
                Place(state, stroke[0], 0);
                Drain(solver);
                // Warm up first so the timing measures the work, not first-call compilation.
                state.BeginStroke();
                Place(state, stroke[0], 1);
                Place(state, stroke[1], 1);
                state.EndStroke();
                state.Undo();
                Drain(solver);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                state.BeginStroke();
                foreach (int quad in stroke) Place(state, quad, 1);
                state.EndStroke();
                double placeMs = watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                Drain(solver);
                double solveMs = watch.Elapsed.TotalMilliseconds;
                int columnCells = state.Columns.Count;
                CheckSolverAgrees(grid, state, solver, "air stroke");
                if (!state.Undo() || state.Columns.Count != 0)
                    throw new InvalidOperationException("Air stroke: one undo did not remove the stroke and its columns.");
                log.Add((placeMs <= StrokePlaceBudgetMs && solveMs <= StrokeSolveBudgetMs ? "PASS" : "OVER BUDGET") +
                    " 100-cell connected stroke on level 1, " + columnCells + " column cells: place " +
                    placeMs.ToString("F1") + " ms (budget " + StrokePlaceBudgetMs + "), solve " + solveMs.ToString("F1") +
                    " ms (budget " + StrokeSolveBudgetMs + "); one undo removed stroke and columns");
            });

            log.Add("     same run, ground-level baseline (no air, no columns): " + groundStroke);
            log.Add("     code optimization: " + UnityEditor.Compilation.CompilationPipeline.codeOptimization);
            string path = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), OverhangLogPath);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllLines(path, log);
            Debug.Log(string.Join("\n", log));
        }

        // Enemies walk under the lowest tier: the ground under the arches is open, a ground column is a wall to the path.
        private static void EnemyPathCheck(CastleState state, List<int> line, List<string> log)
        {
            int open = 0, walls = 0;
            for (int i = 1; i < line.Count - 1; i++)
            {
                var ground = new CellAddress(line[i], 0);
                if (state.IsColumn(ground)) walls++;
                else if (state.Classify(ground) == CellShape.Empty) open++;
            }
            EnemyPath path = EnemyPathfinder.FindPath(state, new PathfindingSettings());
            foreach (PathStep step in path.Steps)
                if (state.IsColumn(new CellAddress(step.QuadIndex, 0)) && step.Kind != PathCellKind.Wall)
                    throw new InvalidOperationException("A ground column is not a wall to the enemy path.");
            if (open == 0) throw new InvalidOperationException("Aqueduct: no open ground under the lowest arches.");
            log.Add("     aqueduct ground under the lowest tier: " + open + " open cells (walkable), " + walls +
                " column cells (walls to the pathfinder)");
        }

        private static void WithCastle(GridData grid, TilePieceCatalog catalog, Action<CastleState, TileSolverModel> check)
        {
            var state = new CastleState(grid, CastleLayouts.Keep, 0);
            using (var solver = new TileSolverModel(grid, state, catalog, new TileSolverSettings())) check(state, solver);
        }

        private static void Place(CastleState state, int quad, int level)
        {
            if (!state.TryPlace(new CellAddress(quad, level), Building))
                throw new InvalidOperationException("Could not place " + quad + ":" + level);
        }

        private static string ColumnList(CastleState state)
        {
            var cells = new List<string>();
            foreach (CellAddress column in state.Columns) cells.Add(column.QuadIndex + ":" + column.HeightStep);
            cells.Sort(StringComparer.Ordinal);
            return string.Join(",", cells);
        }

        private static void ExpectColumns(CastleState state, string expected, string name)
        {
            if (ColumnList(state) != expected)
                throw new InvalidOperationException(name + ": columns [" + ColumnList(state) + "], expected [" + expected + "]");
        }

        private static string Snapshot(CastleState state)
        {
            var cells = new List<string>();
            foreach (KeyValuePair<CellAddress, BlockRecord> block in state.Blocks)
                cells.Add(block.Key.QuadIndex + ":" + block.Key.HeightStep);
            cells.Sort(StringComparer.Ordinal);
            return string.Join(",", cells) + " | " + ColumnList(state);
        }

        // One undo returns to `before` (when given), one redo to `after`; columns are part of both snapshots.
        private static void ExpectUndoRedo(CastleState state, string before, string after, string name)
        {
            if (!state.Undo() || (before != null && Snapshot(state) != before))
                throw new InvalidOperationException(name + ": undo did not restore blocks and columns");
            if (!state.Redo() || Snapshot(state) != after)
                throw new InvalidOperationException(name + ": redo did not restore blocks and columns");
        }

        /// <summary>Measure a connected paint stroke and verify its final solved state and undo.</summary>
        private static string ProfileLongStroke(GridData grid, TilePieceCatalog catalog)
        {
            var topology = new QuadTopology(grid);
            var interior = new HashSet<int>(CastleLayouts.InteriorQuads(grid, topology));
            int start = -1;
            foreach (int quad in interior) { start = quad; break; }
            if (start < 0) throw new InvalidOperationException("No interior cell for stroke profile.");
            var chosen = new HashSet<int> { start };
            var frontier = new Queue<int>();
            frontier.Enqueue(start);
            var stroke = new List<int>();
            while (frontier.Count > 0 && stroke.Count < 100)
            {
                int quad = frontier.Dequeue();
                stroke.Add(quad);
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = topology.GetNeighbor(quad, side);
                    if (interior.Contains(neighbor) && chosen.Add(neighbor)) frontier.Enqueue(neighbor);
                }
            }
            if (stroke.Count < 100) throw new InvalidOperationException("Grid has fewer than 100 connected interior cells.");

            var state = new CastleState(grid, CastleLayouts.Keep, 0);
            using (var solver = new TileSolverModel(grid, state, catalog, new TileSolverSettings()))
            {
                Drain(solver);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                state.BeginStroke();
                foreach (int quad in stroke)
                    if (!state.TryPlace(new CellAddress(quad, 0), Building))
                        throw new InvalidOperationException("Long stroke could not place " + quad);
                state.EndStroke();
                double paintMs = watch.Elapsed.TotalMilliseconds;
                int pending = solver.PendingCount;
                watch.Restart();
                Drain(solver);
                double solveMs = watch.Elapsed.TotalMilliseconds;
                CheckSolverAgrees(grid, state, solver, "long stroke");
                if (!state.Undo()) throw new InvalidOperationException("Long stroke could not undo.");
                Drain(solver);
                CheckSolverAgrees(grid, state, solver, "long stroke undo");
                string result = "100-cell connected stroke: paint " + paintMs.ToString("F1") +
                    " ms, solve " + solveMs.ToString("F1") + " ms, queued " + pending +
                    " cells; one undo restored the original state.";
                Debug.Log(result);
                return result;
            }
        }

        private static void ValidateBuildingContext(GridData grid, TilePieceCatalog catalog)
        {
            var topology = new QuadTopology(grid);
            List<int> compact = CastleLayouts.FindBlock(grid, topology, 0);
            var compactSet = new HashSet<int>(compact);
            RunLayout(grid, catalog, "shared house context", Ground(compact), null, (state, solver) =>
            {
                var owners = new Dictionary<int, int>();
                foreach (int quad in compact)
                {
                    BuildingCellContext context = BuildingCellContext.Build(state, new CellAddress(quad, 0));
                    if (!context.HasRoof) throw new InvalidOperationException("Compact house has no roof context.");
                    for (int side = 0; side < 4; side++)
                    {
                        int neighbor = topology.GetNeighbor(quad, side);
                        bool shared = compactSet.Contains(neighbor);
                        if (context.Edge(side).JoinsHouse != shared || context.Edge(side).SharesRoof != shared)
                            throw new InvalidOperationException("A shared house edge has inconsistent context.");
                    }
                    for (int corner = 0; corner < 4; corner++)
                    {
                        if (!context.OwnsExteriorCorner(corner)) continue;
                        int vertex = topology.GetCorners(quad)[corner];
                        owners.TryGetValue(vertex, out int count);
                        owners[vertex] = count + 1;
                    }
                }
                if (owners.Count == 0) throw new InvalidOperationException("No exterior house corner has an owner.");
                foreach (int count in owners.Values)
                    if (count != 1) throw new InvalidOperationException("A house corner has duplicate owners.");
            });

            List<int> six = FindSixCellHouse(grid, topology);
            int[] upper = FindGalleryUpperBlock(six, topology);
            var upperCells = new List<CellAddress>();
            foreach (int quad in upper) upperCells.Add(new CellAddress(quad, 1));
            RunLayout(grid, catalog, "stepped house context", Ground(six), upperCells, (state, solver) =>
            {
                bool touchesLowerRoof = false, roofMeetsUpperWall = false;
                foreach (int quad in upper)
                {
                    BuildingCellContext context = BuildingCellContext.Build(state, new CellAddress(quad, 1));
                    for (int side = 0; side < 4; side++)
                        touchesLowerRoof |= context.Edge(side).TouchesLowerRoof;
                }
                foreach (int quad in six)
                {
                    BuildingCellContext context = BuildingCellContext.Build(state, new CellAddress(quad, 0));
                    if (!context.HasRoof) continue;
                    for (int side = 0; side < 4; side++)
                        roofMeetsUpperWall |= context.Edge(side).NeighborAboveShape == CellShape.House;
                }
                if (!touchesLowerRoof || !roofMeetsUpperWall)
                    throw new InvalidOperationException("Stepped house did not expose both sides of its roof junction.");
            });

            int wall = FindGalleryWallNeighbor(six, topology, grid.Quads.Count - 1);
            var mixed = new List<int>(six) { wall };
            RunLayout(grid, catalog, "house and wall context", Ground(mixed), null, (state, solver) =>
            {
                bool foundJoin = false;
                foreach (int quad in six)
                {
                    BuildingCellContext context = BuildingCellContext.Build(state, new CellAddress(quad, 0));
                    for (int side = 0; side < 4; side++)
                        if (topology.GetNeighbor(quad, side) == wall)
                            foundJoin |= context.Edge(side).TouchesFortification;
                }
                if (!foundJoin)
                    throw new InvalidOperationException("House-to-wall edge was not classified as a fortification join.");
            });
        }

        private static void RunLayout(GridData grid, TilePieceCatalog catalog, string name, IEnumerable<CellAddress> ground,
            IEnumerable<CellAddress> upper, Action<CastleState, TileSolverModel> check)
        {
            var state = new CastleState(grid, CastleLayouts.Keep, 0);
            using (var solver = new TileSolverModel(grid, state, catalog, new TileSolverSettings()))
            {
                foreach (CellAddress cell in ground)
                    if (!state.TryPlace(cell, Building)) throw new InvalidOperationException(name + ": could not place " + cell.QuadIndex);
                if (upper != null)
                    foreach (CellAddress cell in upper)
                        if (!state.TryPlace(cell, Building)) throw new InvalidOperationException(name + ": could not stack " + cell.QuadIndex);
                Drain(solver);
                CheckSolverAgrees(grid, state, solver, name);
                check(state, solver);
            }
        }

        private static IEnumerable<CellAddress> Ground(IEnumerable<int> quads)
        {
            foreach (int q in quads) yield return new CellAddress(q, 0);
        }

        private static IEnumerable<CellAddress> Upper(IEnumerable<int> quads)
        {
            foreach (int q in quads) yield return new CellAddress(q, 1);
        }

        private static void Drain(TileSolverModel solver)
        {
            int safety = 100000;
            while (solver.PendingCount > 0 && safety-- > 0) solver.ProcessFrame();
            if (safety <= 0) throw new InvalidOperationException("Dirty queue did not converge.");
        }

        /// <summary>Every resolved cell matches a from-scratch classification and the solid-neighbour profiles.</summary>
        private static void CheckSolverAgrees(GridData grid, CastleState state, TileSolverModel solver, string name)
        {
            for (int level = 0; level < state.MaximumHeightSteps; level++)
                for (int q = 0; q < grid.Quads.Count; q++)
                {
                    var cell = new CellAddress(q, level);
                    CellShape shape = state.Classify(cell);
                    if (!solver.TryGetTile(cell, out ResolvedTile tile))
                    {
                        if (shape != CellShape.Empty)
                            throw new InvalidOperationException(name + ": " + shape + " at " + q + ":" + level + " was never resolved.");
                        continue;
                    }
                    if (tile.Shape != shape || tile.BlockTypeId != TileSolverModel.ShapeKey(shape))
                        throw new InvalidOperationException(name + ": solver has " + tile.Shape + " at " + q + ":" + level +
                            ", classifier says " + shape);
                    if (shape == CellShape.Empty) continue;
                    if (!KindMatches(shape, tile.Piece.Kind))
                        throw new InvalidOperationException(name + ": " + shape + " drawn as " + tile.Piece.Kind);
                    for (int side = 0; side < 4; side++)
                    {
                        int n = state.Topology.GetNeighbor(q, side);
                        int expected = n >= 0 && state.IsSolid(new CellAddress(n, level)) ? 1 : 0;
                        if (tile.Piece.Profile(side) != expected)
                            throw new InvalidOperationException(name + ": side " + side + " of " + q + ":" + level + " is not joined correctly.");
                    }
                    int top = state.IsSolid(new CellAddress(q, level + 1)) ? 1 : 0;
                    if (tile.Piece.TopProfile != top)
                        throw new InvalidOperationException(name + ": top of " + q + ":" + level + " is not resolved.");
                }
        }

        private static bool KindMatches(CellShape shape, TilePieceKind kind)
        {
            switch (shape)
            {
                case CellShape.House: return kind == TilePieceKind.House;
                case CellShape.Tower: return kind == TilePieceKind.Tower;
                case CellShape.Wall: return kind == TilePieceKind.Wall || kind == TilePieceKind.Corner;
                case CellShape.Gate: return kind == TilePieceKind.Gate;
                case CellShape.Keep: return kind == TilePieceKind.Keep;
                default: return false;
            }
        }

        /// <summary>The top level gets a finish (roof, cap, walkway) exactly when nothing solid sits above it.</summary>
        private static void ExpectFinish(TileSolverModel solver, CellAddress cell, TilePieceKind kind, bool finished, string name)
        {
            if (!solver.TryGetTile(cell, out ResolvedTile tile) || tile.Piece.Kind != kind ||
                (tile.Piece.TopProfile == 0) != finished)
                throw new InvalidOperationException(name + ": " + cell.QuadIndex + ":" + cell.HeightStep +
                    " expected " + kind + (finished ? " with" : " without") + " a top finish.");
        }

        private static string PieceSnapshot(GridData grid, TileSolverModel solver)
        {
            var builder = new StringBuilder();
            for (int level = 0; level < 3; level++)
                for (int q = 0; q < grid.Quads.Count; q++)
                    if (solver.TryGetTile(new CellAddress(q, level), out ResolvedTile tile) && tile.BlockTypeId != null)
                        builder.Append(q).Append(':').Append(level).Append('=').Append(tile.Piece.Id).Append(';');
            return builder.ToString();
        }

        /// <summary>Two valence-4 interior vertices joined by an edge: the six quads around them.</summary>
        internal static List<int> FindSixCellHouse(GridData grid, QuadTopology topology)
        {
            foreach (int quad in CastleLayouts.InteriorQuads(grid, topology))
            {
                int[] corners = topology.GetCorners(quad);
                for (int i = 0; i < 4; i++)
                {
                    int v = corners[i], w = corners[(i + 1) % 4];
                    if (topology.IsBorderVertex(v) || topology.IsBorderVertex(w) ||
                        topology.GetVertexQuads(v).Count != 4 || topology.GetVertexQuads(w).Count != 4) continue;
                    var union = new List<int>(topology.GetVertexQuads(v));
                    foreach (int q in topology.GetVertexQuads(w)) if (!union.Contains(q)) union.Add(q);
                    bool interior = union.Count == 6;
                    var interiorSet = new HashSet<int>(CastleLayouts.InteriorQuads(grid, topology));
                    foreach (int q in union) interior &= interiorSet.Contains(q);
                    if (interior) return union;
                }
            }
            throw new InvalidOperationException("No six-cell house layout.");
        }

        /// <summary>Two quads that share a valence-4 corner but no side.</summary>
        private static int[] FindDiagonalPair(GridData grid, QuadTopology topology)
        {
            var interior = new HashSet<int>(CastleLayouts.InteriorQuads(grid, topology));
            foreach (int quad in CastleLayouts.InteriorQuads(grid, topology))
                foreach (int vertex in topology.GetCorners(quad))
                {
                    if (topology.GetVertexQuads(vertex).Count != 4) continue;
                    foreach (int other in topology.GetVertexQuads(vertex))
                        if (other != quad && interior.Contains(other) && CastleLayouts.SideToward(topology, quad, other) < 0)
                            return new[] { quad, other };
                }
            throw new InvalidOperationException("No diagonal-only pair.");
        }

        private static int FirstNeighbor(QuadTopology topology, int quad)
        {
            for (int side = 0; side < 4; side++)
                if (topology.GetNeighbor(quad, side) >= 0) return topology.GetNeighbor(quad, side);
            throw new InvalidOperationException("The keep quad has no neighbour.");
        }

        /// <summary>Generate the saved piece catalog and a preview scene using Unity Editor APIs.</summary>
        [MenuItem("Castle Architect/Tile Solver/Create Preview Scene")]
        public static void CreatePreviewScene()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scripts/Building/BlockPlacementPreview.unity", OpenSceneMode.Single);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit shader unavailable.");
            Material ground = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scripts/Grid/GridGround.mat");
            if (ground == null) throw new InvalidOperationException("Saved ground material unavailable.");
            ground.shader = shader;
            ground.SetFloat("_Smoothness", 0.04f);
            ground.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(ground);

            Material fallback = EnsureMaterial("FallbackPreview.mat", shader, new Color(0.48f, 0.52f, 0.53f));
            Material wall = EnsureMaterial("WallPiecePreview.mat", shader, new Color(0.72f, 0.72f, 0.68f));
            // Story 003c reuses the former corner material for houses; corners are walls and share the wall colour.
            Material house = EnsureMaterial("CornerPiecePreview.mat", shader, new Color(0.84f, 0.76f, 0.60f));
            Material tower = EnsureMaterial("TowerPiecePreview.mat", shader, new Color(0.49f, 0.63f, 0.68f));
            Material gate = EnsureMaterial("GatePiecePreview.mat", shader, new Color(0.66f, 0.37f, 0.26f));
            Material keep = EnsureMaterial("KeepPiecePreview.mat", shader, new Color(0.91f, 0.76f, 0.40f));
            TilePieceCatalog catalog = AssetDatabase.LoadAssetAtPath<TilePieceCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<TilePieceCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.SetDefinitions(BuildDefinitions(fallback, wall, house, tower, gate, keep));
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();

            GridRenderer grid = UnityEngine.Object.FindFirstObjectByType<GridRenderer>();
            BlockPlacementController placement = UnityEngine.Object.FindFirstObjectByType<BlockPlacementController>();
            OrbitCamera orbit = UnityEngine.Object.FindFirstObjectByType<OrbitCamera>();
            if (grid == null || placement == null || orbit == null)
                throw new InvalidOperationException("Story 002 preview needs a grid, placement controller and orbit camera.");
            grid.SetPresentation(new Color(0.70f, 0.75f, 0.67f),
                new Color(0.59f, 0.65f, 0.58f), 0.012f);
            orbit.SetView(28f, 55f, 11.5f);
            ConfigureVisualEnvironment(orbit.GetComponent<UnityEngine.Camera>());
            var solverObject = new GameObject("Incremental Tile Solver");
            var view = solverObject.AddComponent<TileSolverView>();
            view.Configure(grid, placement, catalog, true);
            CastleArchitect.View.Editor.StateLightingBuild.AddController("build"); // story 009
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save tile solver preview scene.");
            Debug.Log("Tile solver preview scene saved: " + ScenePath);
        }

        private static void ConfigureVisualEnvironment(UnityEngine.Camera camera)
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.73f, 0.79f, 0.79f);
            camera.fieldOfView = 39f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.69f, 0.72f, 0.73f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.60f, 0.60f);
            RenderSettings.ambientGroundColor = new Color(0.39f, 0.44f, 0.41f);
            Light sun = UnityEngine.Object.FindFirstObjectByType<Light>();
            if (sun == null) return;
            sun.color = new Color(1f, 0.91f, 0.82f);
            sun.intensity = 0.82f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.55f;
            sun.transform.rotation = Quaternion.Euler(51f, -32f, 0f);
            RenderSettings.sun = sun;
        }

        /// <summary>Create a repeatable visual gallery without changing the regular preview scene.</summary>
        [MenuItem("Castle Architect/Tile Solver/Create Building Gallery")]
        public static void CreateBuildingGallery()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GridRenderer grid = UnityEngine.Object.FindFirstObjectByType<GridRenderer>();
            BlockPlacementController placement = UnityEngine.Object.FindFirstObjectByType<BlockPlacementController>();
            TileSolverView view = UnityEngine.Object.FindFirstObjectByType<TileSolverView>();
            OrbitCamera orbit = UnityEngine.Object.FindFirstObjectByType<OrbitCamera>();
            TilePieceCatalog catalog = AssetDatabase.LoadAssetAtPath<TilePieceCatalog>(CatalogPath);
            if (grid != null && grid.Data == null) grid.Rebuild();
            if (grid == null || grid.Data == null || placement == null || view == null ||
                orbit == null || catalog == null)
                throw new InvalidOperationException("Gallery prerequisite missing: grid=" + (grid != null) +
                    ", data=" + (grid != null && grid.Data != null) + ", placement=" + (placement != null) +
                    ", view=" + (view != null) + ", orbit=" + (orbit != null) +
                    ", catalog=" + (catalog != null));
            placement.Configure(grid, placement.Palette, orbit.GetComponent<UnityEngine.Camera>(), false);
            view.Configure(grid, placement, catalog, false);
            grid.SetGridVisible(false);

            var galleryObject = new GameObject("Building Gallery");
            var gallery = galleryObject.AddComponent<BuildingGalleryPreview>();
            gallery.Configure(grid, placement, orbit, BuildGalleryFixtures(grid.Data));
            CastleArchitect.View.Editor.StateLightingBuild.AddController("menu"); // story 009: gallery is the Menu state
            if (!EditorSceneManager.SaveScene(scene, GalleryScenePath))
                throw new InvalidOperationException("Could not save building gallery scene.");
            Debug.Log("Building gallery saved: " + GalleryScenePath);
        }

        private static BuildingGalleryPreview.Fixture[] BuildGalleryFixtures(GridData grid)
        {
            var topology = new QuadTopology(grid);
            List<int> line = CastleLayouts.FindLine(grid, topology, 5, 0);
            int[] corner = CastleLayouts.FindCorner(grid, topology, 4);
            int[] junction = CastleLayouts.FindJunction(grid, topology);
            List<int> compact = CastleLayouts.FindBlock(grid, topology, 0);
            int roofWingNeighbor = -1;
            foreach (int candidate in compact)
                if (candidate != compact[0] &&
                    CastleLayouts.SideToward(topology, compact[0], candidate) >= 0)
                { roofWingNeighbor = candidate; break; }
            if (roofWingNeighbor < 0) throw new InvalidOperationException("Gallery house has no upper wing edge.");
            List<int> six = FindSixCellHouse(grid, topology);
            int[] upper = FindGalleryUpperBlock(six, topology);
            int[] wallRun = FindGalleryWallRun(grid, topology, six);
            int[] courtyard = FindGalleryCourtyard(grid, topology, out int courtyardHole);
            int[] terraceUpper = FindGalleryTerraceUpper(grid, topology, courtyard, courtyardHole);
            var terraceGround = new HashSet<int>(courtyard);
            foreach (int q in terraceUpper) terraceGround.Add(q);
            var gate = new List<int>(line);
            gate.RemoveAt(line.Count / 2);
            int[] lHouse = FindGalleryLHouse(grid, topology);
            int[] irregularHouse = CastleLayouts.FindCorner(grid, topology, 3);
            var junctionHouse = new List<int>(six);
            junctionHouse.AddRange(wallRun);
            int tower = wallRun[wallRun.Length - 1];
            return new[]
            {
                new BuildingGalleryPreview.Fixture("Wall line", line.ToArray()),
                new BuildingGalleryPreview.Fixture("Wall corner", new[] { corner[0], corner[1], corner[2] }),
                new BuildingGalleryPreview.Fixture("Wall T junction", junction),
                new BuildingGalleryPreview.Fixture("Compact house", compact.ToArray(), colorIndex: 2),
                new BuildingGalleryPreview.Fixture("L-shaped house", lHouse, colorIndex: 3),
                new BuildingGalleryPreview.Fixture("Courtyard hole", courtyard, colorIndex: 1),
                new BuildingGalleryPreview.Fixture("Stepped house roof", six.ToArray(), upper),
                new BuildingGalleryPreview.Fixture("House, wall and tower", junctionHouse.ToArray(),
                    new[] { tower }, new[] { tower }),
                new BuildingGalleryPreview.Fixture("Gate in wall", gate.ToArray()),
                new BuildingGalleryPreview.Fixture("Supported bridge arch",
                    new[] { line[1], line[3] },
                    new[] { line[1], line[3], line[2] }),
                new BuildingGalleryPreview.Fixture("Courtyard terrace stairs",
                    new List<int>(terraceGround).ToArray(), terraceUpper),
                new BuildingGalleryPreview.Fixture("Single roof room",
                    compact.ToArray(), new[] { compact[0] }, colorIndex: 2),
                new BuildingGalleryPreview.Fixture("Short upper house wing",
                    compact.ToArray(), new[] { compact[0], roofWingNeighbor }, colorIndex: 2),
                new BuildingGalleryPreview.Fixture("Long house", six.ToArray(), colorIndex: 1),
                new BuildingGalleryPreview.Fixture("Irregular three-cell house",
                    new[] { irregularHouse[0], irregularHouse[1], irregularHouse[2] }, colorIndex: 2)
            };
        }

        private static int[] FindGalleryUpperBlock(List<int> footprint, QuadTopology topology)
        {
            var footprintSet = new HashSet<int>(footprint);
            foreach (int quad in footprint)
                foreach (int vertex in topology.GetCorners(quad))
                {
                    IReadOnlyList<int> around = topology.GetVertexQuads(vertex);
                    if (around.Count != 4) continue;
                    bool included = true;
                    foreach (int candidate in around) included &= footprintSet.Contains(candidate);
                    if (included) return new List<int>(around).ToArray();
                }
            throw new InvalidOperationException("Gallery cannot find a supported upper house.");
        }

        private static int[] FindGalleryTerraceUpper(GridData grid, QuadTopology topology,
            int[] courtyard, int hole)
        {
            var ring = new HashSet<int>(courtyard);
            var interior = new HashSet<int>(CastleLayouts.InteriorQuads(grid, topology));
            foreach (int quad in courtyard)
                foreach (int vertex in topology.GetCorners(quad))
                {
                    IReadOnlyList<int> around = topology.GetVertexQuads(vertex);
                    if (around.Count != 4) continue;
                    var upper = new HashSet<int>(around);
                    bool suitable = false, extendsOutside = false;
                    foreach (int member in upper)
                    {
                        if (member == hole || !interior.Contains(member)) { suitable = false; break; }
                        extendsOutside |= !ring.Contains(member);
                        if (!ring.Contains(member)) continue;
                        for (int side = 0; side < 4; side++)
                        {
                            int neighbor = topology.GetNeighbor(member, side);
                            suitable |= ring.Contains(neighbor) && !upper.Contains(neighbor);
                        }
                    }
                    if (suitable && extendsOutside) return new List<int>(upper).ToArray();
                }
            throw new InvalidOperationException("Gallery cannot find a terrace stair mass.");
        }

        private static int FindGalleryWallNeighbor(List<int> footprint, QuadTopology topology, int keepQuad)
        {
            var footprintSet = new HashSet<int>(footprint);
            foreach (int quad in footprint)
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = topology.GetNeighbor(quad, side);
                    if (neighbor > 0 && neighbor != keepQuad && !footprintSet.Contains(neighbor))
                        return neighbor;
                }
            throw new InvalidOperationException("Gallery cannot find an exterior wall neighbor.");
        }

        private static int[] FindGalleryWallRun(GridData grid, QuadTopology topology, List<int> footprint)
        {
            var excluded = new HashSet<int>(footprint) { grid.Quads.Count - 1 };
            var interior = new HashSet<int>(CastleLayouts.InteriorQuads(grid, topology));
            foreach (int house in footprint)
                for (int side = 0; side < 4; side++)
                {
                    int first = topology.GetNeighbor(house, side);
                    if (!interior.Contains(first) || excluded.Contains(first)) continue;
                    var run = new List<int> { first };
                    int previous = house;
                    int current = first;
                    while (run.Count < 3)
                    {
                        int entrySide = CastleLayouts.SideToward(topology, current, previous);
                        if (entrySide < 0) break;
                        int next = topology.GetNeighbor(current, (entrySide + 2) % 4);
                        if (!interior.Contains(next) || excluded.Contains(next) || run.Contains(next)) break;
                        run.Add(next);
                        previous = current;
                        current = next;
                    }
                    if (run.Count == 3) return run.ToArray();
                }
            throw new InvalidOperationException("Gallery cannot find a wall run from house to tower.");
        }

        private static int[] FindGalleryLHouse(GridData grid, QuadTopology topology)
        {
            List<int> candidates = CastleLayouts.InteriorQuads(grid, topology);
            var interior = new HashSet<int>(candidates);
            foreach (int quad in candidates)
            {
                int[] corners = topology.GetCorners(quad);
                for (int side = 0; side < 4; side++)
                {
                    int[] vertices = { corners[side], corners[(side + 1) % 4],
                        corners[(side + 2) % 4] };
                    var union = new HashSet<int>();
                    bool suitable = true;
                    foreach (int vertex in vertices)
                    {
                        IReadOnlyList<int> around = topology.GetVertexQuads(vertex);
                        if (topology.IsBorderVertex(vertex) || around.Count != 4)
                        {
                            suitable = false;
                            break;
                        }
                        foreach (int member in around)
                        {
                            suitable &= interior.Contains(member);
                            union.Add(member);
                        }
                    }
                    if (!suitable || union.Count < 7 || union.Count > 9) continue;
                    var result = new List<int>(union);
                    result.Sort();
                    return result.ToArray();
                }
            }
            throw new InvalidOperationException("Gallery cannot find an L-shaped house footprint.");
        }

        private static int[] FindGalleryCourtyard(GridData grid, QuadTopology topology, out int hole)
        {
            foreach (int centre in CastleLayouts.InteriorQuads(grid, topology))
            {
                var distance = new Dictionary<int, int> { [centre] = 0 };
                var queue = new Queue<int>();
                queue.Enqueue(centre);
                while (queue.Count > 0)
                {
                    int quad = queue.Dequeue();
                    if (distance[quad] == 2) continue;
                    for (int side = 0; side < 4; side++)
                    {
                        int neighbor = topology.GetNeighbor(quad, side);
                        if (neighbor < 0 || distance.ContainsKey(neighbor)) continue;
                        distance.Add(neighbor, distance[quad] + 1);
                        queue.Enqueue(neighbor);
                    }
                }
                if (distance.Count < 10 || distance.ContainsKey(grid.Quads.Count - 1)) continue;
                var ring = new List<int>();
                foreach (KeyValuePair<int, int> entry in distance)
                    if (entry.Key != centre) ring.Add(entry.Key);
                ring.Sort();
                hole = centre;
                return ring.ToArray();
            }
            throw new InvalidOperationException("Gallery cannot find a courtyard fixture.");
        }

        private static Material EnsureMaterial(string name, Shader shader, Color color)
        {
            string path = "Assets/Scripts/TileSolver/" + name;
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static List<TilePieceDefinition> BuildDefinitions(Material fallback, Material wall,
            Material house, Material tower, Material gate, Material keep)
        {
            var definitions = new List<TilePieceDefinition>();
            for (byte sides = 0; sides < 16; sides++)
            for (byte vertical = 0; vertical < 4; vertical++)
            {
                byte bottom = (byte)(vertical & 1);
                byte top = (byte)(vertical >> 1);
                string suffix = "_" + sides + "_" + bottom + "_" + top;
                definitions.Add(new TilePieceDefinition("fallback" + suffix, "*", TilePieceKind.Fallback,
                    0, 0, sides, bottom, top, 10f, fallback));
                bool turns = sides == 3 || sides == 6 || sides == 9 || sides == 12;
                definitions.Add(new TilePieceDefinition("wall" + suffix, "wall",
                    turns ? TilePieceKind.Corner : TilePieceKind.Wall, 255, 0, sides, bottom, top, 1f, wall));
                if (sides == 5 || sides == 10)
                    definitions.Add(new TilePieceDefinition("wall_alt" + suffix, "wall", TilePieceKind.Wall,
                        255, 0, sides, bottom, top, 1f, wall));
                definitions.Add(new TilePieceDefinition("house" + suffix, "house", TilePieceKind.House,
                    255, 0, sides, bottom, top, 1f, house));
                definitions.Add(new TilePieceDefinition("tower" + suffix, "tower", TilePieceKind.Tower,
                    255, 0, sides, bottom, top, 1f, tower));
                definitions.Add(new TilePieceDefinition("gate" + suffix, "gate", TilePieceKind.Gate,
                    255, 0, sides, bottom, top, 1f, gate));
                definitions.Add(new TilePieceDefinition("keep" + suffix, "keep", TilePieceKind.Keep,
                    255, 0, sides, bottom, top, 1f, keep));
            }
            return definitions;
        }

        /// <summary>Validate, create the preview assets, and build a windowed Windows player.</summary>
        [MenuItem("Castle Architect/Tile Solver/Build Preview Player")]
        public static void BuildPreviewPlayer()
        {
            ValidateSolver();
            CreatePreviewScene();
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = PlayerPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Tile solver preview build failed: " + report.summary.result);
            Debug.Log("Tile solver preview player built: " + PlayerPath);
        }
    }
}
