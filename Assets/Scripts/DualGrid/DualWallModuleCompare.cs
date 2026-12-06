using System;
using System.Collections.Generic;
using CastleArchitect.View;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// Story 041 preview aid in <c>DualGridPreview.unity</c>: shows authored (left) and procedural (right) wall quarters side
    /// by side for a straight wall, an outer corner, an inner corner and a stacked wall, on a regular quad (front row) and a
    /// warped quad (back row). Hidden until <c>M</c> is pressed or the player is started with <c>--module-compare</c>
    /// (use with <c>ScreenshotOnArg</c>: <c>--scene DualGridPreview --module-compare 1 --screenshot C:/abs/shot.png</c>).
    /// </summary>
    public sealed class DualWallModuleCompare : MonoBehaviour
    {
        private const string Argument = "--module-compare";
        private const string ShapeArgument = "--module-compare-shape";
        private const string QuadArgument = "--module-compare-quad";
        private const string YawArgument = "--module-compare-yaw";
        private const string DistanceArgument = "--module-compare-distance";
        private static readonly string[] ShapeNames = { "straight", "outer", "inner", "stacked" };
        private const float PairSpacing = 1.4f;
        private const float ShapeSpacing = 2.6f;
        private const float RowSpacing = 1.9f;

        [SerializeField] private DualWallModuleSet _modules;
        [SerializeField] private Material _material;
        [SerializeField] private float _levelHeight = 0.36f;

        private static readonly Vector2[] Regular = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        private static readonly Vector2[] Warped = { new Vector2(0f, 0f), new Vector2(1.1f, 0.15f), new Vector2(0.85f, 1f), new Vector2(-0.2f, 0.9f) };

        // Each shape lists its levels as (level, here, above, below).
        private static readonly (string Name, (int Level, byte Here, byte Above, byte Below)[] Cells)[] Shapes =
        {
            ("straight wall", new[] { (0, (byte)0b0011, (byte)0, (byte)0) }),
            ("outer corner", new[] { (0, (byte)0b0001, (byte)0, (byte)0) }),
            ("inner corner", new[] { (0, (byte)0b0111, (byte)0, (byte)0) }),
            ("stacked wall", new[] { (0, (byte)0b0011, (byte)0b0011, (byte)0), (1, (byte)0b0011, (byte)0, (byte)0b0011) })
        };

        private GameObject _root;
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector3> _meshNormals = new List<Vector3>();
        private readonly List<int> _triangles = new List<int>();

        private void Start()
        {
            if (Arg(Argument) != null) Show();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.mKey.wasPressedThisFrame) return;
            if (_root == null) Show();
            else _root.SetActive(!_root.activeSelf);
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in _meshes) Destroy(mesh);
        }

        // With --module-compare-shape (straight, outer, inner or stacked) and --module-compare-quad (regular or warped) only
        // that pair is drawn and the camera is framed close on it; --module-compare-yaw and --module-compare-distance adjust.
        private void Show()
        {
            // The placement hover box would sit in the shot.
            DualGridPlacementController placement = FindFirstObjectByType<DualGridPlacementController>();
            if (placement != null) placement.enabled = false;
            int only = Array.IndexOf(ShapeNames, Arg(ShapeArgument));
            if (only >= 0) { ShowOne(only, Arg(QuadArgument) == "warped"); return; }

            _root = new GameObject("Module Compare");
            _root.transform.SetParent(transform, false);
            _root.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            for (int row = 0; row < 2; row++)
                for (int shape = 0; shape < Shapes.Length; shape++)
                {
                    var origin = new Vector3(shape * ShapeSpacing, 0f, row * RowSpacing);
                    Vector2[] corners = row == 0 ? Regular : Warped;
                    Spawn(Shapes[shape].Name + (row == 0 ? " regular authored" : " warped authored"), origin, corners, Shapes[shape].Cells, _modules);
                    Spawn(Shapes[shape].Name + (row == 0 ? " regular procedural" : " warped procedural"),
                        origin + new Vector3(PairSpacing, 0f, 0f), corners, Shapes[shape].Cells, null);
                }

            OrbitCamera orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            var focus = new GameObject("Module Compare Focus").transform;
            focus.SetParent(_root.transform, false);
            focus.localPosition = new Vector3((Shapes.Length - 1) * ShapeSpacing * 0.5f + PairSpacing * 0.5f, 0f, RowSpacing * 0.5f);
            orbit.SetMinimumDistance(1f);
            orbit.SetTarget(focus);
            orbit.SetView(0f, 35f, 9.5f);
        }

        private void ShowOne(int shape, bool warped)
        {
            _root = new GameObject("Module Compare");
            _root.transform.SetParent(transform, false);
            _root.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            Vector2[] corners = warped ? Warped : Regular;
            string quad = warped ? " warped" : " regular";
            Spawn(Shapes[shape].Name + quad + " authored", Vector3.zero, corners, Shapes[shape].Cells, _modules);
            Spawn(Shapes[shape].Name + quad + " procedural", new Vector3(PairSpacing, 0f, 0f), corners, Shapes[shape].Cells, null);

            OrbitCamera orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            var focus = new GameObject("Module Compare Focus").transform;
            focus.SetParent(_root.transform, false);
            focus.localPosition = new Vector3(PairSpacing * 0.5f + 0.4f, _levelHeight * 0.5f, 0.5f);
            float.TryParse(Arg(YawArgument), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float yaw);
            if (!float.TryParse(Arg(DistanceArgument), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float distance)) distance = 3.2f;
            orbit.SetMinimumDistance(1f);
            orbit.SetTarget(focus);
            orbit.SetView(yaw, 30f, distance);
        }

        private void Spawn(string label, Vector3 origin, Vector2[] corners,
            (int Level, byte Here, byte Above, byte Below)[] cells, DualWallModuleSet modules)
        {
            _vertices.Clear();
            _normals.Clear();
            _triangles.Clear();
            // The cell stands alone, so all four quad edges are grid borders: they get border walls, as at a real grid
            // edge. With no border bits the quad-edge sides stay open (they belong to neighbouring cells).
            foreach ((int level, byte here, byte above, byte below) in cells)
                DualCellMeshBuilder.Build(corners, new DualCellMask(here, above, below), 0xF, _levelHeight, level, null,
                    _vertices, new[] { _triangles, _triangles, _triangles, _triangles }, modules, 0xF, _normals);

            var mesh = new Mesh { name = label };
            mesh.SetVertices(_vertices);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateNormals();
            if (_normals.Count > 0)
            {
                mesh.GetNormals(_meshNormals);
                for (int i = 0; i < _normals.Count; i++)
                    if (_normals[i] != Vector3.zero) _meshNormals[i] = _normals[i];
                mesh.SetNormals(_meshNormals);
            }
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            Debug.Log($"EVIDENCE {label}: bounds size {mesh.bounds.size}, triangles {_triangles.Count / 3}");

            var child = new GameObject(label);
            child.transform.SetParent(_root.transform, false);
            child.transform.localPosition = origin;
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            child.AddComponent<MeshRenderer>().sharedMaterial = _material;
        }

        private static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
