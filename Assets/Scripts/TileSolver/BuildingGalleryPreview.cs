using System;
using System.Collections.Generic;
using System.IO;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.UI;
using CastleArchitect.View;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.TileSolver
{
    /// <summary>Repeatable, camera-framed building layouts for visual regression checks.</summary>
    [DefaultExecutionOrder(50)]
    public sealed class BuildingGalleryPreview : MonoBehaviour
    {
        [Serializable]
        public sealed class Fixture
        {
            [SerializeField] private string _name;
            [SerializeField] private int[] _ground;
            [SerializeField] private int[] _upper;
            [SerializeField] private int[] _third;
            [SerializeField] private int _colorIndex;

            public string Name => _name;
            public int[] Ground => _ground;
            public int[] Upper => _upper;
            public int[] Third => _third;
            public int ColorIndex => _colorIndex;

            public Fixture(string name, int[] ground, int[] upper = null, int[] third = null,
                int colorIndex = 0)
            {
                _name = name;
                _ground = ground ?? Array.Empty<int>();
                _upper = upper ?? Array.Empty<int>();
                _third = third ?? Array.Empty<int>();
                _colorIndex = colorIndex;
            }
        }

        [SerializeField] private GridRenderer _grid;
        [SerializeField] private BlockPlacementController _placement;
        [SerializeField] private OrbitCamera _orbit;
        [SerializeField] private Fixture[] _fixtures;

        private Transform _cameraFocus;
        private int _current;
        private ClayUi _ui;

        public void Configure(GridRenderer grid, BlockPlacementController placement,
            OrbitCamera orbit, Fixture[] fixtures)
        {
            _grid = grid;
            _placement = placement;
            _orbit = orbit;
            _fixtures = fixtures;
        }

        private void Start()
        {
            if (_grid == null || _grid.Data == null || _placement == null ||
                _placement.State == null || _orbit == null || _fixtures == null ||
                _fixtures.Length == 0)
                throw new InvalidOperationException("Building gallery needs a grid, placement, camera and fixtures.");
            _cameraFocus = new GameObject("Gallery camera focus").transform;
            _cameraFocus.SetParent(_grid.transform, false);
            _orbit.SetTarget(_cameraFocus);
            _orbit.SetMinimumDistance(4f);
            _placement.SetAdditionalHudHitTest(position =>
                Panel.Contains(new Vector2(position.x, Screen.height - position.y)));
            Show(0);
        }

        private void OnDestroy()
        {
            if (_placement != null) _placement.SetAdditionalHudHitTest(null);
            _ui?.Dispose();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.pageDownKey.wasPressedThisFrame) Show((_current + 1) % _fixtures.Length);
            if (keyboard.pageUpKey.wasPressedThisFrame)
                Show((_current + _fixtures.Length - 1) % _fixtures.Length);
        }

        // The gallery panel in the bottom-right corner (IMGUI coordinates). In 1080p pixels: padding, title, fixture name,
        // key hint, then three buttons.
        private static Rect Panel
        {
            get
            {
                float height = ClayUi.Tuning.Pad * 2f + ClayUi.Tuning.TitleRowHeight * 0.75f + ClayUi.Tuning.BodyLine +
                    ClayUi.Tuning.SmallLine + ClayUi.Tuning.Gap * 3f + ClayUi.Tuning.ButtonHeight * 2f;
                float width = ClayUi.S(ClayUi.Tuning.PanelWidth);
                float margin = ClayUi.S(ClayUi.Tuning.Margin);
                height = ClayUi.S(height);
                return new Rect(Screen.width - margin - width, Screen.height - margin - height, width, height);
            }
        }

        private void OnGUI()
        {
            if (_fixtures == null || _fixtures.Length == 0) return;
            if (_ui == null) _ui = new ClayUi();
            Rect home = Panel;
            Rect panel = _ui.SlideIn("gallery", "gallery", home, new Vector2(home.width + ClayUi.S(ClayUi.Tuning.Margin), 0f));
            _ui.Tile(panel, ClayUi.Tuning.GlazeCream);

            float pad = ClayUi.S(ClayUi.Tuning.Pad);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float x = panel.x + pad;
            float width = panel.width - pad * 2f;
            float y = panel.y + pad;
            float titleHeight = ClayUi.S(ClayUi.Tuning.TitleRowHeight * 0.75f);
            _ui.Label(new Rect(x, y, width, titleHeight), "Building gallery " + (_current + 1) + "/" + _fixtures.Length,
                ClayText.Title, ClayUi.Tuning.KilnInk);
            y += titleHeight;
            _ui.Label(new Rect(x, y, width, ClayUi.S(ClayUi.Tuning.BodyLine)), _fixtures[_current].Name, ClayText.Body,
                ClayUi.Tuning.KilnInk);
            y += ClayUi.S(ClayUi.Tuning.BodyLine);
            _ui.Label(new Rect(x, y, width, ClayUi.S(ClayUi.Tuning.SmallLine)), "Page Up / Down: change layout",
                ClayText.Small, ClayUi.Tuning.KilnInk);
            y += ClayUi.S(ClayUi.Tuning.SmallLine) + gap;

            float buttonHeight = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            float half = (width - gap) * 0.5f;
            if (_ui.Button(new Rect(x, y, half, buttonHeight), "previous", "Previous", "PgUp", false))
                Show((_current + _fixtures.Length - 1) % _fixtures.Length);
            if (_ui.Button(new Rect(x + half + gap, y, half, buttonHeight), "next", "Next", "PgDn", false))
                Show((_current + 1) % _fixtures.Length);
            y += buttonHeight + gap;
            if (_ui.Button(new Rect(x, y, width, buttonHeight), "capture", "Capture this layout", null, true))
            {
                Show(_current);
                Capture();
            }
        }

        private void Show(int index)
        {
            _current = index;
            CastleState state = _placement.State;
            // The keep is part of the normal preview scene. Park it at the border so each
            // gallery layout can use interior quads without changing any gameplay rule.
            int keepQuad = _grid.Data.Quads.Count - 1;
            if (state.KeepCell.QuadIndex != keepQuad)
                state.TryPlace(new CellAddress(keepQuad, 0), state.KeepTypeId);
            var old = new List<CellAddress>();
            foreach (KeyValuePair<CellAddress, BlockRecord> block in state.Blocks)
                if (!block.Key.Equals(state.KeepCell)) old.Add(block.Key);
            foreach (CellAddress cell in old) state.TryRemove(cell);

            Fixture fixture = _fixtures[index];
            string building = _placement.Palette.Definitions[0].Id;
            PlaceLayer(state, fixture.Ground, 0, building, fixture.ColorIndex);
            PlaceLayer(state, fixture.Upper, 1, building, fixture.ColorIndex);
            PlaceLayer(state, fixture.Third, 2, building, fixture.ColorIndex);
            Vector2 focus = Vector2.zero;
            int count = 0;
            foreach (int quad in fixture.Ground)
            {
                foreach (int vertex in _grid.Data.Quads[quad]) focus += _grid.Data.Vertices[vertex] * 0.25f;
                count++;
            }
            if (count == 0) return;
            focus /= count;
            float extent = 0f;
            foreach (int quad in fixture.Ground)
                foreach (int vertex in _grid.Data.Quads[quad])
                    extent = Mathf.Max(extent,
                        Vector2.Distance(_grid.Data.Vertices[vertex], focus));
            _cameraFocus.localPosition = new Vector3(focus.x, _placement.BlockHeight * 0.7f, focus.y);
            _orbit.SetView(index == 9 ? 125f : 32f, index == 9 ? 43f : 55f,
                index == 9 ? 5f : Mathf.Clamp(3.8f + extent * 1.55f, 4.5f, 9f));
        }

        private static void PlaceLayer(CastleState state, int[] quads, int height, string building,
            int colorIndex)
        {
            foreach (int quad in quads)
            {
                var cell = new CellAddress(quad, height);
                if (!state.TryPlace(cell, building, colorIndex))
                    throw new InvalidOperationException("Gallery fixture contains an unsupported cell " +
                        quad + ":" + height);
            }
        }

        private void Capture()
        {
#if UNITY_EDITOR
            string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "production",
                "qa", "evidence", "building-gallery"));
#else
            string directory = Path.Combine(Application.persistentDataPath, "building-gallery");
#endif
            Directory.CreateDirectory(directory);
            string slug = _fixtures[_current].Name.ToLowerInvariant().Replace(' ', '-').Replace(',', '-');
            string file = Path.Combine(directory, (_current + 1).ToString("00") + "-" + slug + ".png");
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log("Building gallery screenshot: " + file);
        }
    }
}
