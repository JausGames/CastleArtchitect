using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Save, load and blueprints (story 027, brief building-tool item 25). Ctrl+S names and saves the castle with a
    /// thumbnail; Ctrl+O shows the clay-tile list of saved castles and blueprints; Ctrl+B saves the box selection
    /// (story 024) as a named blueprint. Loading a castle replaces the current one as one undo step; choosing a blueprint
    /// starts a paste, exactly like Ctrl+V. A centred clay-tile modal (art bible 3.5, 4.5, 7.1): while it is up, building
    /// is paused and the phase panel ignores Enter. Only opens while building is allowed (Build or Review, no end screen).
    /// Files live under <c>Application.persistentDataPath</c> (<see cref="CastleSaveFile"/>). Story 035: saves and loads
    /// the dual-grid <see cref="BlockPlacementController.VertexState"/>; blueprints stay idle until story 038. Story 079: in
    /// Sandbox a third tab lists the scenarios (castle files with an attack setup and rewards) and saves one; loading one there
    /// takes its setup and rewards too, elsewhere only its castle, with a note.
    /// </summary>
    public sealed class SaveLoadPanel : MonoBehaviour
    {
        [SerializeField] private BlockPlacementController _placement;
        [SerializeField] private GridRenderer _gridRenderer;
        [SerializeField] private SiegeDirector _director;
        [SerializeField] private UnityEngine.Camera _thumbnailCamera;

        // Thumbnail captured at save time (16:9), and how it is drawn in the list, in 1080p pixels.
        private const int ThumbnailWidth = 320;
        private const int ThumbnailHeight = 180;
        private const float ListThumbWidth = 160f;
        private const float ListThumbHeight = 90f;
        private const int ListColumns = 2;
        private const int ListRows = 3;
        private const float NoteSeconds = 2.5f;
        private const string NameControl = "save-load-name";
        private const string ScenarioDefaultName = "My scenario";
        private const string SaveScenarioText = "Save scenario";
        private const string SiegeScenarioNote = "Rewards and attack setup are Sandbox only: castle loaded";

        private static readonly FieldInfo GridSettingsField =
            typeof(GridRenderer).GetField("_settings", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo GridRegionField =
            typeof(GridRenderer).GetField("_regionPosition", BindingFlags.Instance | BindingFlags.NonPublic);

        private enum Mode { Closed, SaveCastle, SaveBlueprint, List, SaveScenario }
        private enum Tab { Castles, Blueprints, Scenarios }

        private ClayUi _ui;
        private ISaveFileStore _store;
        private Mode _mode;
        private Tab _tab;
        private int _page;
        private int _openedFrame = -1;
        private int _closedFrame = -1;
        private bool _pausedEditing;
        private bool _resumePending;
        private string _name = string.Empty;
        private string _checkedName;
        private bool _replaces;
        private bool _focusName;
        private string _message;
        private string _note;
        private float _noteUntil;
        private ClayIcon _noteIcon = ClayIcon.Info;
        private string _lastCastleName;
        private string _lastScenarioName; // story 079: apart from the castle's, so Ctrl+S does not offer to overwrite a scenario
        private bool _replacesScenario;
        private readonly List<SavedFileInfo> _scenarios = new List<SavedFileInfo>();
        private int _blueprintCount;
        private List<BuildClipboard.Entry> _pendingBlueprint;
        private IReadOnlyList<SavedFileInfo> _castles = Array.Empty<SavedFileInfo>();
        private IReadOnlyList<SavedFileInfo> _blueprints = Array.Empty<SavedFileInfo>();
        private readonly Dictionary<string, Texture2D> _thumbnails = new Dictionary<string, Texture2D>();
        private Action _pendingAction;
        private GUIStyle _fieldStyle;
        private IDisposable _escStep; // story 060: the front end's Esc order closes the panel (step 3)
        private Action<string, int> _picker; // story 061: Title's Load castle; null outside pick mode
        private VertexCastleState _watched;   // story 061: the castle whose changes mark it unsaved
        private bool _changedSinceSave;
        private int _castleCount;

        /// <summary>
        /// Story 061: <c>--save-root &lt;folder&gt;</c> roots the save files in another folder (a capture's temp folder, so a
        /// broken castle file never goes into the player's own).
        /// </summary>
        public const string SaveRootArgument = "--save-root";

        private static SaveLoadPanel s_active;

        /// <summary>
        /// Whether a save or load panel, or the Sandbox reward list (story 079), is up, or closed this frame (so the key that
        /// closed it is not reused); the HUD then takes no key and no click.
        /// </summary>
        public static bool IsOpen => s_active != null && s_active.HoldsKeyboard || RewardListPanel.HoldsInput;

        private bool InSandbox => _director != null && _director.IsSandbox;

        /// <summary>Story 079, the attack setup's Scenarios… button: open the list on its Scenarios tab (Sandbox only).</summary>
        public void OpenScenarios()
        {
            if (InSandbox && _mode == Mode.Closed) _pendingAction = () => OpenList(Tab.Scenarios);
        }

        private bool HoldsKeyboard => _mode != Mode.Closed || Time.frameCount <= _closedFrame;

        /// <summary>
        /// Story 061: whether leaving this castle would lose work: it has a block besides the keep, and it changed since it
        /// was last saved or loaded (or since the board started).
        /// </summary>
        public bool CastleUnsaved => _changedSinceSave && HasBuiltBlocks();

        /// <summary>Story 061: whether the castle list is open for Title's Load castle.</summary>
        public bool PickingCastle => _picker != null && _mode == Mode.List;

        /// <summary>
        /// Story 061, Title's Load castle: open the castle list (castles only). Choosing a castle reads which board it was
        /// built on (<see cref="CastleSaveFile.ReadCastleSeed"/>): a file that cannot be loaded shows the refusal in the
        /// list, as any load refusal does, and changes nothing; otherwise the list closes and <paramref name="pick"/> gets
        /// the file name and its board seed.
        /// </summary>
        public void OpenCastlePicker(Action<string, int> pick)
        {
            if (pick == null) throw new ArgumentNullException(nameof(pick));
            OpenList(Tab.Castles);
            _picker = pick;
        }

        /// <summary>Story 061: close the castle list opened by <see cref="OpenCastlePicker"/> (Cancel, Esc).</summary>
        public void CloseCastlePicker()
        {
            if (PickingCastle) Close();
        }

        /// <summary>
        /// Story 061: load <c>castles/FILE</c> onto this board, as choosing it in the list does (the castle Title's Load
        /// castle started Sandbox for). Returns null when loaded, otherwise the refusal, shown as a note.
        /// </summary>
        public string LoadCastleFile(string fileName)
        {
            if (_placement == null || _placement.VertexState == null) return "There is no board to load onto.";
            LoadCastle(fileName);
            return _message;
        }

        /// <summary>
        /// Story 079: save this board as the scenario <paramref name="name"/>, as the panel's Save scenario does (Sandbox only;
        /// the staged checks). Returns null when saved, otherwise why not.
        /// </summary>
        public string SaveScenarioNamed(string name)
        {
            if (!Ready || !InSandbox) return "A scenario can only be saved in Sandbox.";
            _message = null;
            _name = name;
            ConfirmSaveScenario();
            return _message;
        }

        /// <summary>Whether the board and castle are up, so <see cref="LoadCastleFile"/> can run.</summary>
        public bool Ready => _ui != null && _placement != null && _placement.VertexState != null && CurrentBoard() != null &&
            (_director == null || _director.Ready); // story 079: a scenario's setup needs the siege to take it

        private bool HasBuiltBlocks()
        {
            VertexCastleState state = _placement != null ? _placement.VertexState : null;
            if (state == null) return false;
            foreach (var block in state.Blocks)
                if (block.Value.TypeId != state.KeepTypeId) return true;
            return false;
        }

        private void WatchCastle()
        {
            VertexCastleState state = _placement != null ? _placement.VertexState : null;
            if (state == _watched) return;
            if (_watched != null) _watched.StateChanged -= MarkChanged;
            _watched = state;
            _changedSinceSave = false;
            if (_watched != null) _watched.StateChanged += MarkChanged;
        }

        private void MarkChanged() => _changedSinceSave = true;

        /// <summary>
        /// Bind scene references when authoring a scene through Unity Editor APIs. Any null reference is found in the scene
        /// at start; <paramref name="thumbnailCamera"/> falls back to the main camera.
        /// </summary>
        public void Configure(BlockPlacementController placement, GridRenderer gridRenderer, SiegeDirector director,
            UnityEngine.Camera thumbnailCamera)
        {
            _placement = placement;
            _gridRenderer = gridRenderer;
            _director = director;
            _thumbnailCamera = thumbnailCamera;
        }

        // Every scene with a placement controller gets one panel, so no scene file or scene build script needs editing.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Attach();

        private static void Attach()
        {
            var placement = Object.FindFirstObjectByType<BlockPlacementController>();
            if (placement == null || placement.GetComponent<SaveLoadPanel>() != null) return;
            placement.gameObject.AddComponent<SaveLoadPanel>().Configure(placement, null, null, null);
        }

        private void Start()
        {
            if (_placement == null) _placement = GetComponent<BlockPlacementController>();
            if (_placement == null) _placement = FindFirstObjectByType<BlockPlacementController>();
            if (_gridRenderer == null) _gridRenderer = FindFirstObjectByType<GridRenderer>();
            if (_director == null) _director = FindFirstObjectByType<SiegeDirector>();
            _ui = new ClayUi();
            string root = SaveRoot(Environment.GetCommandLineArgs());
            _store = root != null ? new DiskSaveFileStore(root) : new DiskSaveFileStore();
            RecountCastles();
            // Story 060: with a front end in the scene, Esc reaches this panel through its Esc order (step 3).
            var frontEnd = FindFirstObjectByType<FrontEndRoot>();
            if (frontEnd != null && frontEnd.Esc != null)
                _escStep = frontEnd.Esc.Register("Save/Load", EscTier.SaveLoad, () => _mode != Mode.Closed, Close);
        }

        private void OnDisable()
        {
            if (_mode != Mode.Closed || _resumePending) Close(true);
        }

        private static string SaveRoot(string[] args)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == SaveRootArgument && !string.IsNullOrEmpty(args[i + 1])) return args[i + 1];
            return null;
        }

        private void OnDestroy()
        {
            if (_mode != Mode.Closed || _resumePending) Close(true);
            if (_watched != null) _watched.StateChanged -= MarkChanged;
            if (s_active == this) s_active = null;
            _escStep?.Dispose();
            ClearThumbnails();
            _ui?.Dispose();
        }

        // ---- Input ----

        private bool SiegeAllowsBuilding =>
            _director == null || (_director.Phases.BuildingAllowed && _director.EndState == SiegeEndState.None);

        private void Update()
        {
            if (_pendingAction != null)
            {
                // Work chosen in OnGUI (file access, camera rendering, castle edits) runs here, outside the GUI pass.
                Action action = _pendingAction;
                _pendingAction = null;
                action();
            }
            if (_placement == null || _placement.VertexState == null || _ui == null) return;
            WatchCastle();
            Keyboard keyboard = Keyboard.current;
            bool control = keyboard != null && (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed);

            if (_mode == Mode.Closed)
            {
                if (_resumePending && Time.frameCount > _closedFrame)
                {
                    // One frame late, so the Esc or Enter that closed the panel does not also reach the Build tools.
                    _resumePending = false;
                    if (SiegeAllowsBuilding) _placement.SetEditingAllowed(true);
                }
                if (keyboard == null || !control || !_placement.EditingAllowed || _placement.InputLocked ||
                    !SiegeAllowsBuilding) return;
                if (keyboard.sKey.wasPressedThisFrame) OpenSaveCastle();
                else if (keyboard.bKey.wasPressedThisFrame) OpenSaveBlueprint();
                else if (keyboard.oKey.wasPressedThisFrame) OpenList(Tab.Castles);
                return;
            }

            // The wave started (or an end screen came up) under the panel: building is no longer ours to pause.
            if (!SiegeAllowsBuilding)
            {
                Close(true);
                return;
            }
            // The siege re-applies its lock on phase changes; the panel keeps building paused while it is up.
            if (_placement.EditingAllowed) _placement.SetEditingAllowed(false);
            if (keyboard == null || Time.frameCount == _openedFrame) return;

            if (_escStep == null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }
            bool enter = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
            switch (_mode)
            {
                case Mode.SaveCastle:
                    if (enter || (control && keyboard.sKey.wasPressedThisFrame)) ConfirmSaveCastle();
                    break;
                case Mode.SaveBlueprint:
                    if (enter || (control && keyboard.bKey.wasPressedThisFrame)) ConfirmSaveBlueprint();
                    break;
                case Mode.SaveScenario:
                    if (enter || (control && keyboard.sKey.wasPressedThisFrame)) ConfirmSaveScenario();
                    break;
                case Mode.List:
                    if (control && keyboard.oKey.wasPressedThisFrame) Close();
                    else if (control && keyboard.sKey.wasPressedThisFrame && _tab == Tab.Scenarios) OpenSaveScenario();
                    else if (keyboard.tabKey.wasPressedThisFrame && _picker == null)
                        SwitchTab((Tab)(((int)_tab + 1) % (InSandbox ? 3 : 2)));
                    break;
            }
        }

        // ---- Opening and closing ----

        private void Open(Mode mode)
        {
            _mode = mode;
            _message = null;
            _openedFrame = Time.frameCount;
            s_active = this;
            if (_placement.EditingAllowed)
            {
                _pausedEditing = true;
                _placement.SetEditingAllowed(false);
            }
        }

        // Close the panel. Building resumes on the next frame, unless `resumeNow` (a blueprint paste needs editing on at
        // once; a disabled panel gets no next frame).
        private void Close() => Close(false);

        private void Close(bool resumeNow)
        {
            _mode = Mode.Closed;
            _closedFrame = Time.frameCount;
            _message = null;
            _picker = null;
            _pendingBlueprint = null;
            ClearThumbnails();
            if (_pausedEditing || _resumePending)
            {
                _resumePending = false;
                if (!resumeNow) _resumePending = true;
                else if (_placement != null && SiegeAllowsBuilding) _placement.SetEditingAllowed(true);
            }
            _pausedEditing = false;
        }

        private void OpenSaveCastle()
        {
            if (CurrentBoard() == null)
            {
                ShowNote("No board to save", ClayIcon.Refused);
                return;
            }
            _name = string.IsNullOrEmpty(_lastCastleName) ? "My castle" : _lastCastleName;
            _checkedName = null;
            _focusName = true;
            Open(Mode.SaveCastle);
        }

        // Story 079: name and save the castle with the attack setup and the rewards switched on.
        private void OpenSaveScenario()
        {
            if (!InSandbox || CurrentBoard() == null) return;
            _name = string.IsNullOrEmpty(_lastScenarioName) ? ScenarioDefaultName : _lastScenarioName;
            _checkedName = null;
            _focusName = true;
            Open(Mode.SaveScenario);
        }

        private void OpenSaveBlueprint()
        {
            if (_placement.SelectionCount == 0)
            {
                ShowNote("Nothing selected: Ctrl+drag a box first", ClayIcon.Refused);
                return;
            }
            var copy = new BuildClipboard();
            int copied = _placement.CopySelectionTo(copy);
            if (copied == 0)
            {
                ShowNote("No blocks in the selection", ClayIcon.Refused);
                return;
            }
            _pendingBlueprint = new List<BuildClipboard.Entry>(copy.Entries);
            _blueprintCount++;
            _name = "Blueprint " + _blueprintCount;
            _checkedName = null;
            _focusName = true;
            Open(Mode.SaveBlueprint);
        }

        private void OpenList(Tab tab)
        {
            Open(Mode.List);
            _castles = CastleSaveFile.ListCastles(_store);
            _castleCount = _castles.Count;
            _scenarios.Clear();
            foreach (SavedFileInfo info in _castles)
                if (info.IsScenario) _scenarios.Add(info);
            _blueprints = CastleSaveFile.ListBlueprints(_store);
            SwitchTab(tab);
        }

        private void SwitchTab(Tab tab)
        {
            _tab = tab;
            _page = 0;
            _message = null;
        }

        private void ShowNote(string text, ClayIcon icon)
        {
            _note = text;
            _noteIcon = icon;
            _noteUntil = Time.unscaledTime + NoteSeconds;
        }

        // ---- Actions ----

        // The board the castle stands on. The generator settings are private to the grid renderer, so they are read by
        // reflection; if that ever fails the save still carries the board checksum (see GridIdentity).
        private GridIdentity CurrentBoard()
        {
            if (_gridRenderer == null || _gridRenderer.Data == null) return null;
            if (_gridRenderer.Data.Quads.Count != _placement.VertexState.Topology.QuadCount) return null;
            var settings = GridSettingsField?.GetValue(_gridRenderer) as GridSettings;
            Vector2Int region = GridRegionField?.GetValue(_gridRenderer) is Vector2Int value ? value : Vector2Int.zero;
            return GridIdentity.From(_gridRenderer.Data, settings, region);
        }

        // The grid's vertex count comes from the board the castle stands on (CurrentBoard checks they match); a blueprint
        // (no board) is not checked against vertices.
        private SaveLoadRules Rules(GridIdentity board) =>
            SaveLoadRules.For(_placement.VertexState, board != null ? _gridRenderer.Data.Vertices.Count : 0, board,
                id => _placement.Palette != null && _placement.Palette.Find(id) != null);

        private void ConfirmSaveCastle() => ConfirmSave(null);

        private void ConfirmSaveScenario()
        {
            CastleScenario scenario = _director != null ? _director.CaptureScenario() : null;
            if (scenario == null) _message = "The scenario could not be saved: Sandbox is not ready.";
            else ConfirmSave(scenario);
        }

        private void ConfirmSave(CastleScenario scenario)
        {
            GridIdentity board = CurrentBoard();
            if (board == null)
            {
                _message = "There is no board to save.";
                return;
            }
            string name = CastleSaveFile.SanitizeName(_name);
            try
            {
                CastleSaveFile.SaveCastle(_store, _placement.VertexState, board, name, DateTime.UtcNow, CaptureThumbnail(),
                    scenario);
            }
            catch (Exception exception) when (IsFileError(exception))
            {
                _message = (scenario == null ? "The castle could not be saved: " : "The scenario could not be saved: ") +
                    exception.Message;
                return;
            }
            RecountCastles(); // the save frame is already a long one (thumbnail); Title reads the count, never the disk
            if (scenario == null) _lastCastleName = name;
            else _lastScenarioName = name;
            _changedSinceSave = false;
            Close();
            ShowNote("Saved \"" + name + "\"", ClayIcon.Info);
        }

        private void ConfirmSaveBlueprint()
        {
            if (_pendingBlueprint == null || _pendingBlueprint.Count == 0)
            {
                Close();
                return;
            }
            string name = CastleSaveFile.SanitizeName(_name, "Blueprint");
            try
            {
                CastleSaveFile.SaveBlueprint(_store, name, _pendingBlueprint, DateTime.UtcNow);
            }
            catch (Exception exception) when (IsFileError(exception))
            {
                _message = "The blueprint could not be saved: " + exception.Message;
                return;
            }
            int count = _pendingBlueprint.Count;
            Close();
            ShowNote("Blueprint \"" + name + "\" saved (" + count + " blocks)", ClayIcon.Info);
        }

        private void LoadCastle(string fileName)
        {
            _message = null;
            GridIdentity board = CurrentBoard();
            if (board == null)
            {
                _message = "There is no board to load onto.";
                return;
            }
            CastleLoadResult result = CastleSaveFile.LoadCastle(_store, fileName, Rules(board));
            if (!result.Success)
            {
                _message = result.Message; // refused (older format, other board...): the panel says why, the castle is untouched
                if (_mode == Mode.Closed) ShowNote(_message, ClayIcon.Refused);
                return;
            }
            bool changed = _placement.VertexState.Restore(result.Snapshot); // one undo step; the view redraws the changed cells
            // Story 079: a scenario also brings its setup and rewards, in Sandbox only; a plain castle leaves both as they are.
            int skipped = 0;
            bool applied = result.Scenario != null && _director != null && _director.TryApplyScenario(result.Scenario, out skipped);
            if (applied) _lastScenarioName = result.Name;
            else if (result.Scenario == null) _lastCastleName = result.Name;
            _changedSinceSave = false;
            Close();
            string text = applied ? "Loaded scenario \"" + result.Name + "\"" + (changed ? "  •  Ctrl+Z undoes the castle" : "")
                : changed ? "Loaded \"" + result.Name + "\"  •  Ctrl+Z undoes" : "\"" + result.Name + "\" is already built";
            string problem = result.Message;
            if (applied)
            {
                skipped += result.SkippedScenarioEntries;
                if (skipped > 0)
                    problem = (problem + " " + skipped + (skipped == 1 ? " attack or reward entry" : " attack or reward entries") +
                        " could not be loaded.").Trim();
            }
            else if (result.Scenario != null) text += "  •  " + SiegeScenarioNote;
            if (!string.IsNullOrEmpty(problem)) text += "  •  " + problem;
            Debug.Log("[save-load] " + text);
            ShowNote(text, string.IsNullOrEmpty(problem) ? ClayIcon.Info : ClayIcon.Refused);
        }

        // Story 061: a castle that cannot be loaded is refused here (the list says why); a readable one goes to Title.
        private void PickCastle(SavedFileInfo info)
        {
            Action<string, int> pick = _picker;
            if (pick == null) return;
            string refusal = CastleSaveFile.ReadCastleSeed(_store, info.FileName, out int seed);
            if (refusal != null)
            {
                _message = refusal;
                Debug.Log("[title] Load castle refused \"" + info.FileName + "\": " + refusal);
                return;
            }
            Close();
            pick(info.FileName, seed);
        }

        /// <summary>
        /// Story 061: how many castles are saved (Title disables Load castle when there are none), or -1 before the panel
        /// has started and opened its save folder.
        /// </summary>
        public int SavedCastleCount() => _store == null ? -1 : _castleCount;

        // Story 061: counted when the panel starts and after each castle save, so opening Title reads no folder (the listing
        // cost ~5 ms on the frame it opened, against its 16.6 ms budget).
        private void RecountCastles()
        {
            try { _castleCount = CastleSaveFile.ListCastles(_store).Count; }
            catch (Exception exception) when (IsFileError(exception)) { _castleCount = 0; }
        }

        private void PasteBlueprint(SavedFileInfo info)
        {
            BlueprintLoadResult result = CastleSaveFile.LoadBlueprint(_store, info.FileName, Rules(null),
                _placement.ToolSettings.ClipboardMaxCells);
            if (!result.Success)
            {
                _message = result.Message;
                return;
            }
            Close(true); // building resumes first: a paste needs editing on
            if (!_placement.PasteBlueprint(result.Entries))
            {
                ShowNote("The blueprint cannot be pasted now", ClayIcon.Refused);
                return;
            }
            string text = "Blueprint \"" + result.Name + "\": click to place, Esc cancels";
            if (!string.IsNullOrEmpty(result.Message)) text += "  •  " + result.Message;
            ShowNote(text, ClayIcon.Info);
        }

        private static bool IsFileError(Exception exception) =>
            exception is System.IO.IOException || exception is UnauthorizedAccessException ||
            exception is ArgumentException || exception is NotSupportedException;

        // Render the view camera into a small texture (no IMGUI, and the hover ghosts are hidden while the panel is up).
        private byte[] CaptureThumbnail()
        {
            UnityEngine.Camera camera = _thumbnailCamera != null ? _thumbnailCamera : UnityEngine.Camera.main;
            if (camera == null) return null;
            RenderTexture target = RenderTexture.GetTemporary(ThumbnailWidth, ThumbnailHeight, 24);
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            var texture = new Texture2D(ThumbnailWidth, ThumbnailHeight, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0f, 0f, ThumbnailWidth, ThumbnailHeight), 0, 0);
                texture.Apply();
                return texture.EncodeToPNG();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Castle thumbnail capture failed; saving without one. " + exception.Message);
                return null;
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                Destroy(texture);
            }
        }

        private Texture2D Thumbnail(SavedFileInfo info)
        {
            if (info.ThumbnailPath == null) return null;
            if (_thumbnails.TryGetValue(info.ThumbnailPath, out Texture2D cached)) return cached;
            Texture2D texture = null;
            byte[] bytes = CastleSaveFile.LoadThumbnail(_store, info);
            if (bytes != null)
            {
                texture = new Texture2D(2, 2, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave };
                if (!texture.LoadImage(bytes) || texture.width > ThumbnailWidth * 4 || texture.height > ThumbnailHeight * 4)
                {
                    Destroy(texture);
                    texture = null;
                }
            }
            _thumbnails[info.ThumbnailPath] = texture; // a missing or bad thumbnail is remembered as null
            return texture;
        }

        private void ClearThumbnails()
        {
            foreach (Texture2D texture in _thumbnails.Values)
                if (texture != null) Destroy(texture);
            _thumbnails.Clear();
        }

        // ---- Drawing ----

        private void OnGUI()
        {
            if (_ui == null) return;
            GUI.depth = -50; // over the HUD column, which a large UI scale brings under the modal
            if (_mode == Mode.SaveCastle || _mode == Mode.SaveBlueprint || _mode == Mode.SaveScenario) DrawSaveDialog();
            else if (_mode == Mode.List) DrawList();
            if (!string.IsNullOrEmpty(_note) && Time.unscaledTime < _noteUntil) DrawNote();
        }

        private void DrawSaveDialog()
        {
            bool blueprint = _mode == Mode.SaveBlueprint;
            bool scenario = _mode == Mode.SaveScenario;
            if (_checkedName != _name)
            {
                // Checked when the name changes, not every frame: saving under an existing name replaces that file.
                _checkedName = _name;
                string fileName = CastleSaveFile.SanitizeName(_name, blueprint ? "Blueprint" : "Castle") +
                    CastleSaveFile.JsonExtension;
                string folder = blueprint ? CastleSaveFile.BlueprintFolder : CastleSaveFile.CastleFolder;
                try { _replaces = _store.Exists(folder + "/" + fileName); }
                catch (Exception exception) when (IsFileError(exception)) { _replaces = false; }
                _replacesScenario = false;
                if (_replaces && !blueprint)
                    foreach (SavedFileInfo info in CastleSaveFile.ListCastles(_store))
                        if (info.IsScenario && string.Equals(info.FileName, fileName, StringComparison.OrdinalIgnoreCase))
                            _replacesScenario = true;
            }

            // In 1080p pixels: padding, title row, a label line, the name field, a status line, the message, the buttons.
            float height = ClayUi.Tuning.Pad * 2f + ClayUi.Tuning.TitleRowHeight + ClayUi.Tuning.Gap +
                ClayUi.Tuning.BodyLine + ClayUi.Tuning.ButtonHeight + ClayUi.Tuning.Gap + ClayUi.Tuning.BodyLine * 2f +
                ClayUi.Tuning.Gap + ClayUi.Tuning.ButtonHeight;
            Rect box = Modal(ClayUi.Tuning.ModalWidth, height, blueprint ? "save-blueprint" : "save-castle");
            float pad = ClayUi.S(ClayUi.Tuning.Pad);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float x = box.x + pad;
            float inner = box.width - pad * 2f;
            float y = Title(box, blueprint ? "Save blueprint" : scenario ? SaveScenarioText : "Save castle");

            float bodyLine = ClayUi.S(ClayUi.Tuning.BodyLine);
            _ui.Label(new Rect(x, y, inner, bodyLine), "Name", ClayText.Strong, ClayUi.Tuning.KilnInk);
            y += bodyLine;

            float fieldHeight = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            var field = new Rect(x, y, inner, fieldHeight);
            _ui.Tile(field, ClayUi.Tuning.Chalk);
            _ui.FocusRing(field);
            if (_fieldStyle == null)
            {
                _fieldStyle = new GUIStyle(GUI.skin.textField)
                {
                    alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(12, 12, 4, 4),
                    border = new RectOffset(0, 0, 0, 0)
                };
                foreach (GUIStyleState state in new[] { _fieldStyle.normal, _fieldStyle.focused, _fieldStyle.hover,
                             _fieldStyle.active, _fieldStyle.onNormal, _fieldStyle.onFocused })
                {
                    state.background = null;
                    state.textColor = ClayUi.Tuning.KilnInk;
                }
            }
            _fieldStyle.fontSize = ClayUi.FontPx(ClayUi.Tuning.BodyPx);
            Color cursor = GUI.skin.settings.cursorColor;
            GUI.skin.settings.cursorColor = ClayUi.Tuning.KilnInk;
            GUI.SetNextControlName(NameControl);
            _name = GUI.TextField(field, _name ?? string.Empty, CastleSaveFile.MaxNameLength, _fieldStyle);
            GUI.skin.settings.cursorColor = cursor;
            if (_focusName)
            {
                GUI.FocusControl(NameControl);
                _focusName = false;
            }
            y += fieldHeight + gap;

            string status = blueprint
                ? (_pendingBlueprint != null ? _pendingBlueprint.Count : 0) + " blocks from the selection"
                : scenario ? "Saves the castle, the attack and the rewards"
                : "Saves every block, the keep and a thumbnail";
            if (_replacesScenario && !scenario) status += "  •  replaces a scenario: its attack and rewards are lost";
            else if (_replaces) status += "  •  replaces the saved one";
            float statusHeight = bodyLine * 2f;
            DrawStatus(new Rect(x, y, inner, statusHeight), _message ?? status, _message != null);
            y += statusHeight + gap;

            float buttonHeight = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            float half = (inner - gap) * 0.5f;
            if (_ui.Button(new Rect(x, y, half, buttonHeight), "save-cancel", "Cancel", "Esc", false))
                _pendingAction = Close;
            if (_ui.Button(new Rect(x + half + gap, y, half, buttonHeight), "save-confirm", "Save", "Enter", true))
                _pendingAction = blueprint ? (Action)ConfirmSaveBlueprint : scenario ? (Action)ConfirmSaveScenario : ConfirmSaveCastle;
        }

        private void DrawList()
        {
            IReadOnlyList<SavedFileInfo> files = _tab == Tab.Castles ? _castles
                : _tab == Tab.Scenarios ? _scenarios : _blueprints;
            int perPage = ListColumns * ListRows;
            int pages = Mathf.Max(1, (files.Count + perPage - 1) / perPage);
            _page = Mathf.Clamp(_page, 0, pages - 1);

            float tileHeight = ListThumbHeight + ClayUi.Tuning.Pad;
            float width = ClayUi.Tuning.ModalWidth * 1.5f;
            float height = ClayUi.Tuning.Pad * 2f + ClayUi.Tuning.TitleRowHeight + ClayUi.Tuning.Gap +
                ClayUi.Tuning.ButtonHeight + ClayUi.Tuning.Gap + ListRows * (tileHeight + ClayUi.Tuning.Gap) +
                ClayUi.Tuning.BodyLine * 2f + ClayUi.Tuning.Gap + ClayUi.Tuning.ButtonHeight;
            Rect box = Modal(width, height, "list");
            float pad = ClayUi.S(ClayUi.Tuning.Pad);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float x = box.x + pad;
            float inner = box.width - pad * 2f;
            bool picking = _picker != null;
            float y = Title(box, picking ? TitleStrings.LoadCastle : _tab == Tab.Scenarios ? "Scenarios" : "Load");

            // Tabs: the chosen one is the terracotta primary context. Title's Load castle lists castles only.
            float buttonHeight = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            int tabs = picking ? 1 : InSandbox ? 3 : 2;
            float tabWidth = (inner - gap * (tabs - 1)) / tabs;
            if (_ui.Button(new Rect(x, y, tabWidth, buttonHeight), "tab-castles",
                    "Castles (" + _castles.Count + ")", _tab == Tab.Castles || picking ? null : "Tab", _tab == Tab.Castles))
                SwitchTab(Tab.Castles);
            if (tabs > 1 && _ui.Button(new Rect(x + tabWidth + gap, y, tabWidth, buttonHeight), "tab-blueprints",
                    "Blueprints (" + _blueprints.Count + ")", _tab == Tab.Blueprints ? null : "Tab",
                    _tab == Tab.Blueprints))
                SwitchTab(Tab.Blueprints);
            if (tabs > 2 && _ui.Button(new Rect(x + (tabWidth + gap) * 2f, y, tabWidth, buttonHeight), "tab-scenarios",
                    "Scenarios (" + _scenarios.Count + ")", _tab == Tab.Scenarios ? null : "Tab", _tab == Tab.Scenarios))
                SwitchTab(Tab.Scenarios);
            y += buttonHeight + gap;

            float tileH = ClayUi.S(tileHeight);
            float tileW = (inner - gap * (ListColumns - 1)) / ListColumns;
            float gridHeight = ListRows * (tileH + gap);
            if (files.Count == 0)
            {
                string empty = picking ? TitleStrings.NoSavedCastles
                    : _tab == Tab.Scenarios
                    ? "No scenarios yet. Save scenario keeps this castle with its attack and rewards."
                    : _tab == Tab.Castles
                    ? "No saved castles yet. Ctrl+S saves the castle."
                    : "No blueprints yet. Ctrl+drag a box, then Ctrl+B saves it.";
                _ui.Label(new Rect(x, y, inner, gridHeight), empty, ClayText.Body, ClayUi.Tuning.KilnInk,
                    TextAnchor.MiddleCenter, true);
            }
            for (int slot = 0; slot < perPage; slot++)
            {
                int index = _page * perPage + slot;
                if (index >= files.Count) break;
                var tile = new Rect(x + (slot % ListColumns) * (tileW + gap), y + (slot / ListColumns) * (tileH + gap),
                    tileW, tileH);
                if (DrawFileTile(tile, files[index], "file-" + index))
                {
                    SavedFileInfo chosen = files[index];
                    _pendingAction = _picker != null ? () => PickCastle(chosen)
                        : _tab != Tab.Blueprints ? (Action)(() => LoadCastle(chosen.FileName)) : () => PasteBlueprint(chosen);
                }
            }
            y += gridHeight;

            float statusHeight = ClayUi.S(ClayUi.Tuning.BodyLine * 2f);
            string hint = picking ? TitleStrings.LoadCastleHint
                : _tab == Tab.Scenarios ? "Loading replaces the castle, the attack and the rewards"
                : _tab == Tab.Castles
                ? "Loading replaces the castle (Ctrl+Z undoes it)"
                : "Choose a blueprint, then click the board to place it";
            DrawStatus(new Rect(x, y, inner, statusHeight), _message ?? hint, _message != null);
            y += statusHeight + gap;

            float third = (inner - gap * 2f) / 3f;
            if (_tab == Tab.Scenarios && !picking)
            {
                // Story 079: Save scenario takes the first quarter of the footer.
                third = (inner - gap * 3f) / 4f;
                if (_ui.Button(new Rect(x, y, third, buttonHeight), "save-scenario", SaveScenarioText, null, false))
                    _pendingAction = OpenSaveScenario;
                x += third + gap;
            }
            if (_page > 0 && _ui.Button(new Rect(x, y, third, buttonHeight), "page-prev", "Previous", null, false))
                _page--;
            if (_page < pages - 1 &&
                _ui.Button(new Rect(x + third + gap, y, third, buttonHeight), "page-next", "Next", null, false))
                _page++;
            if (_ui.Button(new Rect(x + (third + gap) * 2f, y, third, buttonHeight), "list-close", "Close", "Esc", true))
                _pendingAction = Close;
        }

        // One saved castle or blueprint: thumbnail (or an info stamp), name, date and block count. True when clicked.
        private bool DrawFileTile(Rect tile, SavedFileInfo info, string id)
        {
            _ui.Tile(tile, ClayUi.Tuning.PanelShade);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            var thumb = new Rect(tile.x + gap, tile.y + gap, ClayUi.S(ListThumbWidth), ClayUi.S(ListThumbHeight));
            Texture2D picture = _tab != Tab.Blueprints ? Thumbnail(info) : null;
            if (picture != null && Event.current.type == EventType.Repaint)
                GUI.DrawTexture(thumb, picture, ScaleMode.ScaleAndCrop);
            else
            {
                _ui.Tile(thumb, ClayUi.Tuning.GlazeCream);
                float icon = ClayUi.S(ClayUi.Tuning.IconSize);
                _ui.Icon(new Rect(thumb.center.x - icon * 0.5f, thumb.center.y - icon * 0.5f, icon, icon),
                    info.Unreadable ? ClayIcon.Refused : _tab != Tab.Blueprints ? ClayIcon.Info : ClayIcon.Action,
                    info.Unreadable ? ClayUi.Tuning.InvalidGrey : ClayUi.Tuning.FiredTerracotta);
            }

            float textX = thumb.xMax + gap;
            float textW = tile.xMax - textX - gap;
            float bodyLine = ClayUi.S(ClayUi.Tuning.BodyLine);
            float smallLine = ClayUi.S(ClayUi.Tuning.SmallLine);
            float y = tile.y + gap;
            _ui.Label(new Rect(textX, y, textW, bodyLine), info.Name, ClayText.Strong, ClayUi.Tuning.KilnInk);
            y += bodyLine;
            string date = info.SavedUtc == DateTime.MinValue ? "Date unknown"
                : info.SavedUtc.ToLocalTime().ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
            _ui.Label(new Rect(textX, y, textW, smallLine), info.Unreadable ? "Cannot be read" : date, ClayText.Small,
                ClayUi.Tuning.KilnInk);
            y += smallLine;
            if (!info.Unreadable)
                _ui.Label(new Rect(textX, y, textW, smallLine),
                    info.BlockCount + " blocks" + (info.IsScenario ? "  •  scenario" : ""), ClayText.Small,
                    ClayUi.Tuning.KilnInk);

            if (tile.Contains(Event.current.mousePosition)) _ui.FocusRing(tile);
            return GUI.Button(tile, GUIContent.none, GUIStyle.none);
        }

        // A centred Glaze Cream modal that slides down on open (the end screens' grammar). Sizes in 1080p pixels.
        private Rect Modal(float width1080, float height1080, string key)
        {
            float width = ClayUi.S(width1080);
            float height = ClayUi.S(height1080);
            var home = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            Rect box = _ui.SlideIn("save-load", key, home, new Vector2(0f, -home.yMax));
            _ui.Tile(box, ClayUi.Tuning.GlazeCream);
            return box;
        }

        // The title row (arch frame = the primary context) at the top of a modal; returns the y below it.
        private float Title(Rect box, string title)
        {
            float pad = ClayUi.S(ClayUi.Tuning.Pad);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float icon = ClayUi.S(ClayUi.Tuning.IconSize);
            float titleRow = ClayUi.S(ClayUi.Tuning.TitleRowHeight);
            float x = box.x + pad;
            float y = box.y + pad;
            _ui.Icon(new Rect(x, y + (titleRow - icon) * 0.5f, icon, icon), ClayIcon.Selected,
                ClayUi.Tuning.FiredTerracotta);
            _ui.Label(new Rect(x + icon + gap, y, box.width - pad * 2f - icon - gap, titleRow), title, ClayText.Heading,
                ClayUi.Tuning.KilnInk);
            return y + titleRow + gap;
        }

        // A status line with its stamp: the X stamp for a refusal, the circle for information (colour plus icon).
        private void DrawStatus(Rect rect, string text, bool refused)
        {
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float icon = ClayUi.S(ClayUi.Tuning.IconSize);
            float line = ClayUi.S(ClayUi.Tuning.BodyLine);
            _ui.Icon(new Rect(rect.x, rect.y + (line - icon) * 0.5f, icon, icon), refused ? ClayIcon.Refused : ClayIcon.Info,
                refused ? ClayUi.Tuning.InvalidGrey : ClayUi.Tuning.InnerLine);
            _ui.Label(new Rect(rect.x + icon + gap, rect.y, rect.width - icon - gap, rect.height), text, ClayText.Body,
                ClayUi.Tuning.KilnInk, TextAnchor.UpperLeft, true);
        }

        // The one-line result note, bottom centre, after the panel closes.
        private void DrawNote()
        {
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float size = ClayUi.S(ClayUi.Tuning.IconSize);
            float height = ClayUi.S(ClayUi.Tuning.ChipHeight);
            float width = Mathf.Min(_ui.Measure(_note, ClayText.Body) + size + gap * 4f, Screen.width - gap * 2f);
            var rect = new Rect((Screen.width - width) * 0.5f,
                Screen.height - height - ClayUi.S(ClayUi.Tuning.Margin), width, height);
            _ui.Tile(rect, ClayUi.Tuning.GlazeCream);
            _ui.Icon(new Rect(rect.x + gap, rect.y + (height - size) * 0.5f, size, size), _noteIcon,
                _noteIcon == ClayIcon.Refused ? ClayUi.Tuning.InvalidGrey : ClayUi.Tuning.InnerLine);
            _ui.Label(new Rect(rect.x + gap * 2f + size, rect.y, rect.width - size - gap * 3f, height), _note,
                ClayText.Body, ClayUi.Tuning.KilnInk);
        }
    }
}
