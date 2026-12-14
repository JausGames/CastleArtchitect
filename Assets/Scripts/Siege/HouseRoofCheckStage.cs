using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Story 022 checks in the running player, via --house-roof-check play|load|wave --house-roof-check-out (absolute folder):
    /// "play" builds, stacks, removes, undoes and redoes through queued mouse and keyboard input and saves the castle to the folder;
    /// "load", in a new process, loads that file; "wave" plays a whole wave through Houses and then restores the castle.
    /// Writes PASS/FAIL lines and screenshots to the folder, never to the player's own saves, and quits.
    /// </summary>
    public sealed class HouseRoofCheckStage : MonoBehaviour
    {
        /// <summary>Launch argument naming the folder the checks write to.</summary>
        public const string OutArgument = "--house-roof-check-out";
        private const string CastleName = "roof-check";
        private const int SettleFrames = 8;
        private const float WaveTimeout = 240f;

        private SiegeDirector _director;
        private GridRenderer _grid;
        private VertexCastleState _castle;
        private string _folder, _mode;
        private Mouse _mouse;
        private Keyboard _keyboard;
        private Camera _camera;

        /// <summary>Run the checks of <paramref name="mode"/>, writing to <paramref name="folder"/>.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid, string mode, string folder)
        {
            _director = director;
            _grid = grid;
            _castle = director.Placement.VertexState;
            _mode = mode;
            _folder = folder;
            Directory.CreateDirectory(folder);
            File.WriteAllText(LogPath, string.Empty);
            Application.runInBackground = true;
            StartCoroutine(Run());
        }

        private string LogPath => Path.Combine(_folder, _mode + ".log");

        private void Log(string line) => File.AppendAllText(LogPath, line + "\n");

        private void Check(string name, bool passed, string detail = "") =>
            Log((passed ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? ": " + detail : string.Empty));

        private IEnumerator Run()
        {
            _camera = Camera.main;
            yield return Settle();
            if (_mode == "play") yield return Play();
            else if (_mode == "load") yield return Load();
            else if (_mode == "wave") yield return Wave();
            else Log("FAIL unknown mode");
            Log("done");
            Application.Quit();
        }

        private static IEnumerator Settle()
        {
            for (int i = 0; i < SettleFrames; i++) yield return null;
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_folder, name + ".png"));
            yield return Settle();
        }

        // Every roof triangle on screen, whatever order it was built in, as one number that is the same in every process.
        private static string Signature()
        {
            var lines = new List<string>();
            foreach (MeshFilter filter in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (filter.name != "House roof" || filter.sharedMesh == null) continue;
                Vector3[] points = filter.sharedMesh.vertices;
                for (int sub = 0; sub < filter.sharedMesh.subMeshCount; sub++)
                {
                    string material = filter.GetComponent<MeshRenderer>().sharedMaterials[sub].name;
                    int[] corners = filter.sharedMesh.GetTriangles(sub);
                    for (int i = 0; i < corners.Length; i += 3)
                        lines.Add(material + ":" + string.Join("|", new[] { points[corners[i]], points[corners[i + 1]],
                            points[corners[i + 2]] }.Select(p => Mathf.RoundToInt(p.x * 1000f) + "," + Mathf.RoundToInt(p.y * 1000f) +
                            "," + Mathf.RoundToInt(p.z * 1000f)).OrderBy(p => p, StringComparer.Ordinal)));
                }
            }
            lines.Sort(StringComparer.Ordinal);
            ulong hash = 14695981039346656037UL;
            foreach (string line in lines)
                foreach (char c in line) hash = (hash ^ c) * 1099511628211UL;
            return lines.Count + "/" + hash.ToString("x16");
        }

        // ---- Input ----

        private void TakeOverInput()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (InputDevice device in InputSystem.devices.ToArray())
                if (device is Mouse || device is Keyboard) InputSystem.DisableDevice(device);
            _mouse = InputSystem.AddDevice<Mouse>("Check Mouse");
            _keyboard = InputSystem.AddDevice<Keyboard>("Check Keyboard");
            _mouse.MakeCurrent();
            _keyboard.MakeCurrent();
        }

        private IEnumerator Click(int point, float height, MouseButton button)
        {
            Vector2 flat = _grid.Data.Vertices[point];
            Vector2 at = _camera.WorldToScreenPoint(_grid.transform.TransformPoint(new Vector3(flat.x, height, flat.y)));
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = at });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = at }.WithButton(button));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = at });
            yield return Settle();
        }

        private IEnumerator Control(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.LeftCtrl));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.LeftCtrl, key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return Settle();
        }

        private void Frame(IReadOnlyList<int> points, float pitch, float distance)
        {
            Vector2 middle = Vector2.zero;
            foreach (int point in points) middle += _grid.Data.Vertices[point] / points.Count;
            var focus = new GameObject("House Roof Check Focus").transform;
            focus.position = _grid.transform.TransformPoint(new Vector3(middle.x, 0.36f, middle.y));
            var orbit = FindFirstObjectByType<OrbitCamera>();
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(1f);
            orbit.SetView(35f, pitch, distance);
        }

        // ---- Build, undo, redo, save ----

        private IEnumerator Play()
        {
            TakeOverInput();
            List<int> houses = HouseRoofDemoStage.FindPattern(_castle, "wide-hip");
            var painted = new HashSet<int>(houses);
            foreach (int point in houses) painted.UnionWith(_castle.Topology.GetVertexNeighbors(point));
            Frame(houses, 85f, 7f);
            yield return Settle();
            foreach (int point in painted) yield return Click(point, 0f, MouseButton.Left);
            int built = painted.Count(point => _castle.Contains(new VertexAddress(point, 0)));
            Check("clicks built the footprint", built == painted.Count, built + " of " + painted.Count);
            int classified = houses.Count(point => _castle.Classify(new VertexAddress(point, 0)) == CellShape.House);
            Check("all its inner points are Houses", classified == houses.Count, classified + " of " + houses.Count);

            // Each step is one click; what stands after it is what undo and redo have to bring back.
            var roofs = new List<string> { Signature() };
            float top = 0.36f;
            foreach ((int Point, float Height, MouseButton Button, string What) step in new[]
            {
                (houses[5], top, MouseButton.Left, "stack a block on a House"),
                (houses[6], top, MouseButton.Left, "stack a second one beside it"),
                (houses[0], top, MouseButton.Right, "remove a corner House"),
                (houses[11], top, MouseButton.Right, "remove the opposite corner House"),
            })
            {
                int before = _castle.Blocks.Count();
                yield return Click(step.Point, step.Height, step.Button);
                int change = _castle.Blocks.Count() - before;
                roofs.Add(Signature());
                Check(step.What, change == (step.Button == MouseButton.Left ? 1 : -1) && roofs[roofs.Count - 1] != roofs[roofs.Count - 2],
                    "blocks " + change + ", roofs " + roofs[roofs.Count - 1]);
            }
            yield return Shot("play-edited");
            for (int i = roofs.Count - 2; i >= 0; i--)
            {
                yield return Control(Key.Z);
                Check("Ctrl+Z back to step " + i, Signature() == roofs[i], Signature());
            }
            yield return Shot("play-undone");
            for (int i = 1; i < roofs.Count; i++)
            {
                yield return Control(Key.Y);
                Check("Ctrl+Y forward to step " + i, Signature() == roofs[i], Signature());
            }
            CastleSaveFile.SaveCastle(new FolderStore(_folder), _castle, GridIdentity.From(_grid.Data, null, Vector2Int.zero),
                CastleName, DateTime.UtcNow, null);
            File.WriteAllText(Path.Combine(_folder, "saved.txt"), Signature());
            File.WriteAllText(Path.Combine(_folder, "saved-points.txt"), string.Join(",", houses));
            _director.Placement.SetEditingAllowed(false);
            Frame(houses, 48f, 5f);
            yield return Settle();
            yield return Shot("play-saved");
        }

        private IEnumerator Load()
        {
            CastleLoadResult result = CastleSaveFile.LoadCastle(new FolderStore(_folder), CastleName + CastleSaveFile.JsonExtension,
                SaveLoadRules.For(_castle, _grid.Data.Vertices.Count, GridIdentity.From(_grid.Data, null, Vector2Int.zero),
                    id => _director.Placement.Palette.Find(id) != null));
            Check("the file loads", result.Success && result.SkippedBlocks == 0, result.Message);
            if (!result.Success) yield break;
            string bare = Signature();
            _castle.Restore(result.Snapshot);
            yield return Settle();
            string saved = File.ReadAllText(Path.Combine(_folder, "saved.txt"));
            Check("loaded roofs equal the saved ones", Signature() == saved, Signature() + " against " + saved);
            Check("the board had no such roofs before", bare != saved, bare);
            _director.Placement.SetEditingAllowed(false);
            Frame(File.ReadAllText(Path.Combine(_folder, "saved-points.txt")).Split(',').Select(int.Parse).ToList(), 48f, 5f);
            yield return Settle();
            yield return Shot("load-loaded");
            _castle.Undo();
            yield return Settle();
            Check("undoing the load brings the old board back", Signature() == bare, Signature());
        }

        // ---- A whole wave ----

        private IEnumerator Wave()
        {
            // A solid mass around the keep: whatever way the walkers come, they break a Wall and then Houses.
            int keep = _castle.KeepVertex.VertexIndex;
            var reached = new HashSet<int> { keep };
            for (int ring = 0; ring < 4; ring++)
                foreach (int point in reached.ToArray()) reached.UnionWith(_castle.Topology.GetVertexNeighbors(point));
            string type = _director.Placement.Palette.Definitions.First(definition => !definition.IsKeep).Id;
            _castle.ApplyEdits(reached.Where(point => point != keep && !_castle.Topology.IsBorderVertex(point) && !_castle.IsRock(point))
                .Select(point => VertexEdit.Place(new VertexAddress(point, 0), type, 0)));
            Frame(new[] { keep }, 52f, 6f);
            yield return Settle();
            string before = Signature();
            // Houses as they stood before the wave. A breach beside one makes it a Wall before the walkers reach it, so the
            // siege's own report names few or none of them.
            var roofed = new HashSet<int>(reached.Where(point => point != keep &&
                _castle.Contains(new VertexAddress(point, 0)) && _castle.Classify(new VertexAddress(point, 0)) == CellShape.House));
            yield return Shot("wave-before");
            WaveOutcome? outcome = null;
            _director.WaveEnded += result => outcome = result;
            Check("the wave starts", _director.StartWave());
            float started = Time.time;
            int seen = 0, lost = 0;
            string roofs = before;
            while (outcome == null && Time.time - started < WaveTimeout)
            {
                yield return null;
                if (_director.BreachShapes.Count == seen) continue;
                CellShape shape = _director.BreachShapes[seen];
                seen++;
                yield return Settle();
                string now = Signature();
                int gone = roofed.Count(point => !_castle.Contains(new VertexAddress(point, 0)));
                Log("breach " + seen + " at " + (Time.time - started).ToString("F1") + " s: now a " + shape + ", " + gone +
                    " of " + roofed.Count + " Houses gone, roofs " + now);
                if (gone > lost) Check("losing a House changes the roofs", now != roofs);
                lost = gone;
                roofs = now;
                yield return Shot("wave-breach-" + seen);
            }
            Check("the wave ends by itself", outcome != null, outcome + " after " + (Time.time - started).ToString("F1") + " s");
            Check("walkers broke Houses", lost > 0, lost + " in " + seen + " breaches");
            yield return Settle();
            Check("Review keeps the broken roofs", Signature() == roofs);
            yield return Shot("wave-review");
            if (_director.EndState == SiegeEndState.WaveLost) _director.AcknowledgeLoss();
            yield return Settle();
            Check("going back to Build keeps the broken roofs", Signature() == roofs);
            yield return Shot("wave-after");
            Check("restore pre-wave castle", _director.RestoreCastle());
            yield return Settle();
            Check("restored roofs equal the pre-wave ones", Signature() == before, Signature() + " against " + before);
            yield return Shot("wave-restored");
        }

        // The save format's own reader and writer, pointed at the check folder.
        private sealed class FolderStore : ISaveFileStore
        {
            private readonly string _root;
            public FolderStore(string root) => _root = root;
            private string At(string path) => Path.Combine(_root, path);
            public IReadOnlyList<string> List(string folder, string extension) =>
                Directory.Exists(At(folder)) ? Directory.GetFiles(At(folder), "*" + extension).Select(Path.GetFileName).ToList()
                    : new List<string>();
            public bool Exists(string path) => File.Exists(At(path));
            public long Length(string path) => Exists(path) ? new FileInfo(At(path)).Length : -1;
            public string ReadText(string path) => File.ReadAllText(At(path));
            public byte[] ReadBytes(string path) => File.ReadAllBytes(At(path));
            public void WriteText(string path, string text) => WriteBytes(path, System.Text.Encoding.UTF8.GetBytes(text));
            public void WriteBytes(string path, byte[] bytes)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(At(path)));
                File.WriteAllBytes(At(path), bytes);
            }
        }
    }
}
