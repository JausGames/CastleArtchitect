using System;
using System.Collections.Generic;
using System.Text;
using CastleArchitect.View;
using CastleArchitect.Grid;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleArchitect.Building.Editor
{
    /// <summary>Validates castle state and creates a playable block-placement preview through Unity Editor APIs.</summary>
    public static class BlockPlacementPreviewBuild
    {
        private const string ScenePath = "Assets/Scripts/Building/BlockPlacementPreview.unity";
        private const string PalettePath = "Assets/Scripts/Building/PreviewBlockPalette.asset";
        private const string MaterialDirectory = "Assets/Scripts/Building/";
        private const string PlayerPath = "Builds/BlockPlacementPreview/BlockPlacementPreview.exe";
        private const string PlacementReasonsPath = "Assets/Data/Building/PlacementReasons.json";
        private const string BuildToolsPath = "Assets/Data/Building/BuildTools.json";

        /// <summary>Validate placement, corner updates, unique keep relocation, undo/redo, support and gate support.</summary>
        [MenuItem("Castle Architect/Building/Validate Placement")]
        public static void ValidatePlacement()
        {
            const string building = CastleLayouts.Building;
            GridData grid = GridGenerator.Generate(new GridSettings(), Vector2Int.zero);
            if (grid.Quads.Count < 4) throw new InvalidOperationException("Preview grid has too few quads.");
            ValidatePlacementPrediction(grid);
            ValidateStroke(grid);
            var state = new CastleState(grid, CastleLayouts.Keep, 0);
            string initial = Snapshot(state, grid);

            var first = new CellAddress(grid.Quads.Count - 1, 0);
            int neighborQuad = FindNeighborQuad(grid, first.QuadIndex);
            var neighbor = new CellAddress(neighborQuad, 0);
            byte neighborBefore = state.GetCornerMask(neighbor);
            if (!state.TryToggle(first, building)) throw new InvalidOperationException("Could not place a building block.");
            if (state.GetCornerMask(first) != 255 || state.GetCornerMask(neighbor) == neighborBefore)
                throw new InvalidOperationException("Placement did not update shared cell corners.");
            string afterFirst = Snapshot(state, grid);
            if (!state.TryToggle(first, building) || state.TryGetBlock(first, out _) ||
                Snapshot(state, grid) != initial)
                throw new InvalidOperationException("A second click did not remove the block or clear affected corners.");
            if (!state.Undo() || Snapshot(state, grid) != afterFirst)
                throw new InvalidOperationException("Undo did not restore a removed block.");

            var stacked = new CellAddress(first.QuadIndex, 1);
            if (!state.TryToggle(stacked, building)) throw new InvalidOperationException("Could not stack a block above ground.");
            string afterStack = Snapshot(state, grid);

            var newKeep = new CellAddress(grid.Quads.Count - 3, 0);
            if (!state.TryToggle(newKeep, CastleLayouts.Keep) || !state.KeepCell.Equals(newKeep))
                throw new InvalidOperationException("Could not relocate the keep.");
            if (state.TryToggle(newKeep, CastleLayouts.Keep) || CountKeeps(state) != 1)
                throw new InvalidOperationException("The unique keep was removed or duplicated.");
            string afterKeepMove = Snapshot(state, grid);

            if (!state.Undo() || Snapshot(state, grid) != afterStack ||
                !state.Undo() || Snapshot(state, grid) != afterFirst ||
                !state.Undo() || Snapshot(state, grid) != initial)
                throw new InvalidOperationException("Multi-step undo did not restore exact castle state.");
            if (!state.Redo() || Snapshot(state, grid) != afterFirst ||
                !state.Redo() || Snapshot(state, grid) != afterStack ||
                !state.Redo() || Snapshot(state, grid) != afterKeepMove)
                throw new InvalidOperationException("Multi-step redo did not restore exact castle state.");

            var mouseState = new CastleState(grid, CastleLayouts.Keep, 0);
            var cell = new CellAddress(grid.Quads.Count - 1, 0);
            if (mouseState.TryRemove(mouseState.KeepCell))
                throw new InvalidOperationException("The keep could be removed.");
            if (!mouseState.TryPlace(cell, building) || mouseState.TryPlace(cell, building) ||
                !mouseState.TryRemove(cell) || mouseState.TryGetBlock(cell, out _) ||
                !mouseState.Undo() || !mouseState.TryGetBlock(cell, out BlockRecord restored) || restored.TypeId != building)
                throw new InvalidOperationException("Build/remove undo did not restore the building block.");

            var high = new CellAddress(cell.QuadIndex, 1);
            var above = new CellAddress(cell.QuadIndex, 2);
            var tooHigh = new CellAddress(cell.QuadIndex, mouseState.MaximumHeightSteps);
            if (!mouseState.TryPlace(high, building) || !mouseState.TryPlace(above, building) ||
                mouseState.TryPlace(tooHigh, building))
                throw new InvalidOperationException("Supported stack or maximum height rule failed.");
            if (!mouseState.TryRemove(high) || !mouseState.TryGetBlock(above, out _) ||
                mouseState.TryPlace(high, building) == false)
                throw new InvalidOperationException("Removing a middle block collapsed the stack or prevented repair.");
            if (!mouseState.TryRemove(cell) || mouseState.TryPlace(cell, building) == false)
                throw new InvalidOperationException("Ground support restore failed.");
            // Story 013: an upper block needs something under it or a block beside it on its own level.
            int far = grid.Quads.Count - 2;
            while (far > 0 && (CastleLayouts.SharesVertex(mouseState.Topology, far, cell.QuadIndex) ||
                   far == mouseState.KeepCell.QuadIndex)) far--;
            var unsupported = new CellAddress(far, 1);
            if (mouseState.TryPlace(unsupported, building))
                throw new InvalidOperationException("Floating block placement was accepted.");
            int beside = -1;
            for (int side = 0; side < 4 && beside < 0; side++)
            {
                int candidate = mouseState.Topology.GetNeighbor(cell.QuadIndex, side);
                if (candidate >= 0 && candidate != mouseState.KeepCell.QuadIndex) beside = candidate;
            }
            if (beside >= 0 &&
                (!mouseState.TryPlace(new CellAddress(beside, 1), building) || mouseState.Columns.Count != 0))
                throw new InvalidOperationException("A side placement in the air within reach was refused or added a column.");

            ValidateGateSupport(grid);

            Debug.Log($"Block placement validation passed: {grid.Quads.Count} quads, shared corners, one keep, 3 undo and 3 redo steps, explicit build/remove, support, maximum height, no collapse, and gate support.");
        }

        /// <summary>The hover prediction must agree with the actual edit and must leave undo history untouched.</summary>
        private static void ValidatePlacementPrediction(GridData grid)
        {
            var state = new CastleState(grid, CastleLayouts.Keep, 0);
            var target = new CellAddress(grid.Quads.Count - 1, 0);
            var affected = new HashSet<int> { target.QuadIndex };
            foreach (int vertex in state.Topology.GetCorners(target.QuadIndex))
                foreach (int quad in state.Topology.GetVertexQuads(vertex)) affected.Add(quad);
            string before = Snapshot(state, grid);
            var predicted = new Dictionary<int, CellShape>();
            foreach (int quad in affected)
                predicted.Add(quad, state.PreviewClassify(new CellAddress(quad, 0), target,
                    CastleLayouts.Building));
            if (!state.CanPlace(target, CastleLayouts.Building) || Snapshot(state, grid) != before)
                throw new InvalidOperationException("The placement hover changed state or rejected a valid cell.");
            if (!state.TryPlace(target, CastleLayouts.Building))
                throw new InvalidOperationException("The predicted placement was rejected.");
            foreach (KeyValuePair<int, CellShape> item in predicted)
                if (state.Classify(new CellAddress(item.Key, 0)) != item.Value)
                    throw new InvalidOperationException("Hover and placed shapes disagree at quad " + item.Key);
            if (state.CanPlace(target, CastleLayouts.Building) || !state.Undo() ||
                Snapshot(state, grid) != before)
                throw new InvalidOperationException("Prediction or undo changed placement validity.");

            var unsupported = new CellAddress(target.QuadIndex, 1);
            if (state.CanPlace(unsupported, CastleLayouts.Building))
                throw new InvalidOperationException("Hover accepted an unsupported upper cell.");
            var movedKeep = new CellAddress(grid.Quads.Count - 2, 0);
            CellShape oldKeepAfter = state.PreviewClassify(state.KeepCell, movedKeep, CastleLayouts.Keep);
            if (!state.CanPlace(movedKeep, CastleLayouts.Keep) ||
                !state.TryPlace(movedKeep, CastleLayouts.Keep) ||
                state.Classify(new CellAddress(0, 0)) != oldKeepAfter)
                throw new InvalidOperationException("Keep relocation preview differs from placement.");
        }

        /// <summary>A painted run is visible immediately but has one undo and redo command.</summary>
        private static void ValidateStroke(GridData grid)
        {
            List<int> line = CastleLayouts.FindLine(grid, new QuadTopology(grid), 3, 0);
            var state = new CastleState(grid, CastleLayouts.Keep, 0);
            string empty = Snapshot(state, grid);
            state.BeginStroke();
            foreach (int quad in line)
                if (!state.TryPlace(new CellAddress(quad, 0), CastleLayouts.Building))
                    throw new InvalidOperationException("Could not paint a three-cell wall.");
            foreach (int quad in line)
                if (!state.TryGetBlock(new CellAddress(quad, 0), out _))
                    throw new InvalidOperationException("Painted cells were not visible during the stroke.");
            state.EndStroke();
            string built = Snapshot(state, grid);
            if (!state.Undo() || Snapshot(state, grid) != empty ||
                !state.Redo() || Snapshot(state, grid) != built)
                throw new InvalidOperationException("One undo or redo did not restore the whole painted wall.");

            state.BeginStroke();
            for (int i = 0; i < 2; i++)
                if (!state.TryRemove(new CellAddress(line[i], 0)))
                    throw new InvalidOperationException("Could not erase the painted wall.");
            state.EndStroke();
            string erased = Snapshot(state, grid);
            if (!state.Undo() || Snapshot(state, grid) != built)
                throw new InvalidOperationException("One undo did not restore the erased cells.");
            state.BeginStroke();
            state.EndStroke();
            if (!state.Redo() || Snapshot(state, grid) != erased)
                throw new InvalidOperationException("An empty stroke erased redo history.");

            state.BeginStroke();
            var same = new CellAddress(line[0], 0);
            if (!state.TryPlace(same, CastleLayouts.Building) || !state.TryRemove(same))
                throw new InvalidOperationException("Could not exercise a canceled stroke cell.");
            state.EndStroke();
            if (Snapshot(state, grid) != erased || !state.Undo() || Snapshot(state, grid) != built)
                throw new InvalidOperationException("A canceled cell created an undo step.");
        }

        /// <summary>A gate (one-cell gap in a straight wall) supports a block above it and disappears with a flank.</summary>
        private static void ValidateGateSupport(GridData grid)
        {
            const string building = CastleLayouts.Building;
            var topology = new QuadTopology(grid);
            List<int> line = CastleLayouts.FindLine(grid, topology, 5, 0);
            var state = new CastleState(grid, CastleLayouts.Keep, 0);
            var gate = new CellAddress(line[2], 0);
            var overGate = new CellAddress(line[2], 1);
            if (state.TryPlace(overGate, building))
                throw new InvalidOperationException("A block floated over an empty cell that is not yet a gate.");
            for (int i = 0; i < line.Count; i++)
                if (i != 2 && !state.TryPlace(new CellAddress(line[i], 0), building))
                    throw new InvalidOperationException("Could not build the gapped wall.");
            if (!state.IsGate(gate) || !state.IsSolid(gate))
                throw new InvalidOperationException("The one-cell gap in a straight wall is not a gate.");
            if (!state.TryPlace(overGate, building))
                throw new InvalidOperationException("A gate did not support a block built above it.");
            string withGate = Snapshot(state, grid);
            if (!state.TryRemove(new CellAddress(line[1], 0)) || state.IsGate(gate) || !state.TryGetBlock(overGate, out _))
                throw new InvalidOperationException("Removing a flank did not remove the gate, or collapsed the block above.");
            if (state.TryPlace(new CellAddress(line[2], 2), building) == false)
                throw new InvalidOperationException("The block over the former gate stopped supporting the next level.");
            if (!state.Undo() || !state.Undo() || Snapshot(state, grid) != withGate || !state.IsGate(gate))
                throw new InvalidOperationException("Undo did not restore the gate.");
        }

        private static int CountKeeps(CastleState state)
        {
            int count = 0;
            foreach (KeyValuePair<CellAddress, BlockRecord> item in state.Blocks)
                if (item.Value.TypeId == CastleLayouts.Keep) count++;
            return count;
        }

        private static int FindNeighborQuad(GridData grid, int quad)
        {
            foreach (int vertex in grid.Quads[quad])
                for (int candidate = 0; candidate < grid.Quads.Count; candidate++)
                {
                    if (candidate == quad) continue;
                    foreach (int otherVertex in grid.Quads[candidate])
                        if (otherVertex == vertex) return candidate;
                }
            throw new InvalidOperationException("No quad shares a corner with the validation cell.");
        }

        private static string Snapshot(CastleState state, GridData grid)
        {
            var blocks = new List<KeyValuePair<CellAddress, BlockRecord>>(state.Blocks);
            blocks.Sort((a, b) =>
            {
                int q = a.Key.QuadIndex.CompareTo(b.Key.QuadIndex);
                return q != 0 ? q : a.Key.HeightStep.CompareTo(b.Key.HeightStep);
            });
            var builder = new StringBuilder();
            foreach (KeyValuePair<CellAddress, BlockRecord> block in blocks)
                builder.Append(block.Key.QuadIndex).Append(':').Append(block.Key.HeightStep)
                    .Append('=').Append(block.Value.TypeId).Append(';');
            builder.Append("|keep=").Append(state.KeepCell.QuadIndex).Append(':').Append(state.KeepCell.HeightStep);
            for (int height = 0; height <= 2; height++)
                for (int q = 0; q < grid.Quads.Count; q++)
                    builder.Append((char)('A' + state.GetCornerMask(new CellAddress(q, height))));
            builder.Append('|').Append(CastleLayouts.ShapeSnapshot(state, grid.Quads.Count, 2));
            return builder.ToString();
        }

        /// <summary>Create the preview scene and saved palette/material assets without editing scene YAML.</summary>
        [MenuItem("Castle Architect/Building/Create Preview Scene")]
        public static void CreatePreviewScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Material ground = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scripts/Grid/GridGround.mat");
            Material lines = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scripts/Grid/GridLines.mat");
            if (ground == null || lines == null)
                throw new InvalidOperationException("Story 001 grid materials are required for the placement preview.");

            Shader blockShader = Shader.Find("Universal Render Pipeline/Lit");
            if (blockShader == null) throw new InvalidOperationException("URP Lit shader is unavailable.");
            BlockPalette palette = EnsurePalette(blockShader);
            AssetDatabase.SaveAssets();

            var gridObject = new GameObject("Castle Ground");
            GridRenderer gridRenderer = gridObject.AddComponent<GridRenderer>();
            gridRenderer.SetMaterials(ground, lines);

            var cameraObject = new GameObject("Orbit Camera") { tag = "MainCamera" };
            var view = cameraObject.AddComponent<UnityEngine.Camera>();
            view.orthographic = false;
            view.fieldOfView = 42f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.61f, 0.69f, 0.72f);
            var orbit = cameraObject.AddComponent<OrbitCamera>();
            orbit.SetTarget(gridObject.transform);
            orbit.SetView(28f, 62f, 25f);

            var lightObject = new GameObject("Sun");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.91f, 0.82f);
            light.intensity = 1.15f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.55f;
            RenderSettings.ambientSkyColor = new Color(0.65f, 0.68f, 0.75f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.48f, 0.53f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.29f, 0.32f);
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var controllerObject = new GameObject("Block Placement");
            var controller = controllerObject.AddComponent<BlockPlacementController>();
            AssetDatabase.ImportAsset(PlacementReasonsPath);
            var reasons = AssetDatabase.LoadAssetAtPath<TextAsset>(PlacementReasonsPath);
            if (reasons == null) throw new InvalidOperationException("Missing placement reasons: " + PlacementReasonsPath);
            AssetDatabase.ImportAsset(BuildToolsPath);
            var buildTools = AssetDatabase.LoadAssetAtPath<TextAsset>(BuildToolsPath);
            if (buildTools == null) throw new InvalidOperationException("Missing build tools data: " + BuildToolsPath);
            // Story 034: the castle is a VertexCastleState (created by the controller) drawn by a DualCastleView.
            var castleView = new GameObject("Dual Castle").AddComponent<CastleArchitect.DualGrid.DualCastleView>();
            controller.Configure(gridRenderer, palette, view, true, reasons, buildTools, castleView);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save placement preview scene: " + ScenePath);
            Debug.Log("Block placement preview scene saved: " + ScenePath);
        }

        private static BlockPalette EnsurePalette(Shader shader)
        {
            BlockPalette palette = AssetDatabase.LoadAssetAtPath<BlockPalette>(PalettePath);
            if (palette == null)
            {
                palette = ScriptableObject.CreateInstance<BlockPalette>();
                AssetDatabase.CreateAsset(palette, PalettePath);
            }
            // Story 003c: one building type plus the keep. The wall material is reused for the building block.
            palette.SetDefinitions(new[]
            {
                new BlockDefinition(CastleLayouts.Building, "Building", false,
                    EnsureMaterial(MaterialDirectory + "WallPreview.mat", shader, new Color(0.66f, 0.68f, 0.65f))),
                new BlockDefinition(CastleLayouts.Keep, "Keep", true,
                    EnsureMaterial(MaterialDirectory + "KeepPreview.mat", shader, new Color(0.85f, 0.72f, 0.39f)))
            });
            EditorUtility.SetDirty(palette);
            return palette;
        }

        private static Material EnsureMaterial(string path, Shader shader, Color color)
        {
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

        /// <summary>Validate state, create the scene, and build its Windows player for visual evidence.</summary>
        [MenuItem("Castle Architect/Building/Build Preview Player")]
        public static void BuildPreviewPlayer()
        {
            ValidatePlacement();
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
                throw new InvalidOperationException("Placement preview build failed: " + report.summary.result);
            Debug.Log("Block placement preview player built: " + PlayerPath);
        }
    }

    /// <summary>
    /// Editor-only layout finders shared by the placement and solver validations (story 003c). Each finder states
    /// its geometric preconditions and checks them without calling the classifier, so a layout is never chosen
    /// because it happens to classify as expected.
    /// </summary>
    internal static class CastleLayouts
    {
        /// <summary>The single building type id used by the preview palette.</summary>
        public const string Building = "building";
        /// <summary>The keep type id used by the preview palette.</summary>
        public const string Keep = "keep";

        /// <summary>Interior quads (all corners off the border, four neighbours), nearest the grid centre first.</summary>
        public static List<int> InteriorQuads(GridData grid, QuadTopology topology)
        {
            var result = new List<int>();
            for (int q = 0; q < grid.Quads.Count; q++)
                if (IsInterior(topology, q) && !NearKeep(topology, q)) result.Add(q);
            result.Sort((a, b) => Centre(grid, a).sqrMagnitude.CompareTo(Centre(grid, b).sqrMagnitude));
            return result;
        }

        /// <summary>Whether a quad has four neighbours and no border corner.</summary>
        public static bool IsInterior(QuadTopology topology, int quad)
        {
            for (int side = 0; side < 4; side++)
                if (topology.GetNeighbor(quad, side) < 0 || topology.IsBorderVertex(topology.GetCorners(quad)[side])) return false;
            return true;
        }

        /// <summary>Layouts stay two rings away from the keep, which validation seeds on quad 0.</summary>
        private static bool NearKeep(QuadTopology topology, int quad)
        {
            if (SharesVertex(topology, quad, 0)) return true;
            for (int side = 0; side < 4; side++)
            {
                int n = topology.GetNeighbor(0, side);
                if (n >= 0 && SharesVertex(topology, quad, n)) return true;
            }
            return false;
        }

        /// <summary>Whether two quads have at least one corner in common (a quad shares one with itself).</summary>
        public static bool SharesVertex(QuadTopology topology, int a, int b)
        {
            foreach (int va in topology.GetCorners(a))
                foreach (int vb in topology.GetCorners(b))
                    if (va == vb) return true;
            return false;
        }

        /// <summary>The side of a quad across which a given neighbour lies, or -1.</summary>
        public static int SideToward(QuadTopology topology, int quad, int neighbor)
        {
            for (int side = 0; side < 4; side++)
                if (topology.GetNeighbor(quad, side) == neighbor) return side;
            return -1;
        }

        /// <summary>
        /// A straight line: each step leaves through the side opposite the one it entered by (canonical i, i + 2).
        /// Preconditions: interior cells, all distinct, and no two non-consecutive cells share a vertex.
        /// </summary>
        public static List<int> FindLine(GridData grid, QuadTopology topology, int length, int skip)
        {
            int found = 0;
            foreach (int start in InteriorQuads(grid, topology))
                for (int side = 0; side < 4; side++)
                {
                    var line = new List<int> { start };
                    int exit = side;
                    while (line.Count < length)
                    {
                        int current = line[line.Count - 1];
                        int next = topology.GetNeighbor(current, exit);
                        if (next < 0 || !IsInterior(topology, next) || NearKeep(topology, next)) break;
                        line.Add(next);
                        exit = (SideToward(topology, next, current) + 2) % 4;
                    }
                    if (line.Count < length) continue;
                    bool apart = true;
                    for (int i = 0; i < line.Count && apart; i++)
                        for (int j = i + 2; j < line.Count && apart; j++)
                            apart = !SharesVertex(topology, line[i], line[j]);
                    if (apart && found++ == skip) return line;
                }
            throw new InvalidOperationException("No straight line of " + length + " interior cells.");
        }

        /// <summary>
        /// An L corner A-B-C turning at B around B's corner vertex with the requested valence. For valence 4+, A and
        /// C must not be side neighbours; around a valence-3 vertex they always are.
        /// </summary>
        public static int[] FindCorner(GridData grid, QuadTopology topology, int valence)
        {
            foreach (int b in InteriorQuads(grid, topology))
                for (int side = 0; side < 4; side++)
                {
                    int a = topology.GetNeighbor(b, side), c = topology.GetNeighbor(b, (side + 1) % 4);
                    int vertex = topology.GetCorners(b)[(side + 1) % 4];
                    int count = topology.GetVertexQuads(vertex).Count;
                    if (!IsInterior(topology, a) || !IsInterior(topology, c)) continue;
                    if (valence >= 4 ? count < 4 || SideToward(topology, a, c) >= 0 : count != valence) continue;
                    return new[] { a, b, c, vertex };
                }
            throw new InvalidOperationException("No L corner around a valence-" + valence + " vertex.");
        }

        /// <summary>A T junction: B with neighbours across sides i, i + 2 and i + 1, both turn vertices of valence 4+.</summary>
        public static int[] FindJunction(GridData grid, QuadTopology topology)
        {
            foreach (int b in InteriorQuads(grid, topology))
                for (int side = 0; side < 4; side++)
                {
                    int a = topology.GetNeighbor(b, side), c = topology.GetNeighbor(b, (side + 2) % 4);
                    int d = topology.GetNeighbor(b, (side + 1) % 4);
                    int[] corners = topology.GetCorners(b);
                    if (topology.GetVertexQuads(corners[(side + 1) % 4]).Count < 4 ||
                        topology.GetVertexQuads(corners[(side + 2) % 4]).Count < 4) continue;
                    if (!IsInterior(topology, a) || !IsInterior(topology, c) || !IsInterior(topology, d)) continue;
                    return new[] { a, b, c, d };
                }
            throw new InvalidOperationException("No T junction with valence-4 turn vertices.");
        }

        /// <summary>The four quads around an interior vertex of valence exactly 4, all interior.</summary>
        public static List<int> FindBlock(GridData grid, QuadTopology topology, int skip)
        {
            int found = 0;
            var seen = new HashSet<int>();
            foreach (int quad in InteriorQuads(grid, topology))
                foreach (int vertex in topology.GetCorners(quad))
                {
                    if (!seen.Add(vertex) || topology.IsBorderVertex(vertex)) continue;
                    IReadOnlyList<int> around = topology.GetVertexQuads(vertex);
                    if (around.Count != 4) continue;
                    bool interior = true;
                    foreach (int q in around) interior &= IsInterior(topology, q) && !NearKeep(topology, q);
                    if (interior && found++ == skip) return new List<int>(around);
                }
            throw new InvalidOperationException("No interior 2x2 block.");
        }

        /// <summary>Classification of every quad at levels 0..maxLevel, one letter per cell.</summary>
        public static string ShapeSnapshot(CastleState state, int quadCount, int maxLevel)
        {
            var builder = new StringBuilder(quadCount * (maxLevel + 1));
            for (int level = 0; level <= maxLevel; level++)
                for (int q = 0; q < quadCount; q++)
                    builder.Append(state.Classify(new CellAddress(q, level)).ToString()[0]);
            return builder.ToString();
        }

        /// <summary>Throw unless the cell classifies as expected.</summary>
        public static void Expect(CastleState state, CellAddress cell, CellShape expected, string layout)
        {
            CellShape actual = state.Classify(cell);
            if (actual != expected)
                throw new InvalidOperationException(layout + ": cell " + cell.QuadIndex + ":" + cell.HeightStep +
                    " classified " + actual + ", expected " + expected);
        }

        /// <summary>Format a quad list for the validation log.</summary>
        public static string Join(IEnumerable<int> quads) => string.Join(",", quads);

        private static Vector2 Centre(GridData grid, int quad)
        {
            Vector2 centre = Vector2.zero;
            foreach (int vertex in grid.Quads[quad]) centre += grid.Vertices[vertex];
            return centre * 0.25f;
        }
    }
}
