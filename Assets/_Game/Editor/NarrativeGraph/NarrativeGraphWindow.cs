using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace InvestigationGame.Editor
{
    public sealed partial class NarrativeGraphWindow : EditorWindow
    {
        private const string LayoutDirectory = "Assets/_Game/Editor/NarrativeGraph/Layouts";
        private static readonly Color Accurate = new(.39f, .78f, .57f);
        private static readonly Color Inaccurate = new(.93f, .43f, .43f);
        private static readonly Color Uncertain = new(.9f, .73f, .35f);
        private static readonly Color Linear = new(.62f, .72f, .84f);
        private static readonly Color Fallback = new(.74f, .61f, .91f);
        private static readonly Color Active = new(.42f, .68f, .98f);
        private static readonly Color White = new(.94f, .95f, .97f);
        private static readonly Color Muted = new(.69f, .72f, .78f);

        [SerializeField] private NarrativeGraphLayout layout;
        [SerializeField] private LevelDefinition level;
        [SerializeField] private DialogueNode rootPicker;
        [SerializeField] private DialogueNode selected;
        [SerializeField] private Vector2 pan = new(42, 42);
        [SerializeField] private float zoom = 1f;
        [SerializeField] private int inspectorTab;
        [SerializeField] private string newNodeName = "New dialogue";
        private Vector2 _sidebarScroll;
        private DialogueNode _existingPicker;
        private LevelValidationReport _validation;
        private NarrativeGraphPreview _preview;
        private readonly HashSet<ClueDefinition> _evidence = new();
        private readonly HashSet<DialogueNode> _edited = new();
        private List<ClueDefinition> _clueCache = new();
        private bool _cluesDirty = true;
        private string _status = "";
        private int _captureId;
        private bool _panning;
        private DialogueNode _dragNode;
        private Vector2 _dragPosition;
        private bool _dragMoved;
        private DialogueNode _linkSource;
        private int _linkSlot;
        private Vector2 _linkPointer;
        private Rect _lastCanvas;
        private bool _fitRequested;

        [MenuItem("Tools/UNVIRAL/Narrative/Open Narrative Graph")]
        private static void OpenWindow()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Exit Play Mode before opening the narrative authoring tool.");
                return;
            }
            var window = GetWindow<NarrativeGraphWindow>("Narrative Graph");
            window.minSize = new Vector2(720, 430);
            if (Selection.activeObject is DialogueNode node)
                window.OpenRoot(node);
            else if (Selection.activeObject is LevelDefinition definition)
            {
                window.SetLevel(definition);
                if (definition.FriendConversation != null) window.OpenRoot(definition.FriendConversation);
            }
            else if (window.layout == null)
            {
                var first = AssetDatabase.FindAssets("t:LevelDefinition", new[] { "Assets/_Game" })
                    .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path)
                    .Select(AssetDatabase.LoadAssetAtPath<LevelDefinition>).FirstOrDefault(asset => asset != null);
                if (first != null)
                {
                    window.SetLevel(first);
                    if (first.FriendConversation != null) window.OpenRoot(first.FriendConversation);
                }
            }
            window.Show();
        }

        [MenuItem("Assets/UNVIRAL/Open Narrative Graph", true)]
        private static bool CanOpenSelected() => !EditorApplication.isPlayingOrWillChangePlaymode &&
            (Selection.activeObject is DialogueNode || Selection.activeObject is LevelDefinition);

        [MenuItem("Assets/UNVIRAL/Open Narrative Graph")]
        private static void OpenSelected() => OpenWindow();

        private void OnEnable()
        {
            minSize = new Vector2(720, 430);
            zoom = Mathf.Clamp(zoom, .2f, 1.5f);
            Undo.undoRedoPerformed += OnUndoRedo;
            EditorApplication.projectChanged += OnProjectChanged;
            Undo.postprocessModifications += OnUndoModifications;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            EditorApplication.projectChanged -= OnProjectChanged;
            Undo.postprocessModifications -= OnUndoModifications;
            ClearInteraction();
        }

        private void OnLostFocus() => ClearInteraction();

        private void OnInspectorUpdate()
        {
            // Normal Inspector edits are reflected in our live asset projection.
            Repaint();
        }

        private void OnProjectChanged()
        {
            _cluesDirty = true;
            _validation = null;
            InvalidatePreview();
            Repaint();
        }

        private UndoPropertyModification[] OnUndoModifications(UndoPropertyModification[] modifications)
        {
            if (modifications.Any(modification =>
                modification.currentValue?.target is DialogueNode ||
                modification.currentValue?.target is ClueDefinition ||
                modification.currentValue?.target is LevelDefinition ||
                modification.currentValue?.target is EndingDefinition))
            {
                _cluesDirty = true;
                _validation = null;
                InvalidatePreview();
                Repaint();
            }
            return modifications;
        }

        private void OnUndoRedo()
        {
            ClearInteraction();
            InvalidatePreview();
            _validation = null;
            _cluesDirty = true;
            Repaint();
        }

        private void SetLevel(LevelDefinition value)
        {
            if (level == value) return;
            level = value;
            _evidence.Clear();
            InvalidatePreview();
            _cluesDirty = true;
        }

        private void OpenRoot(DialogueNode root)
        {
            if (root == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (layout != null && layout.Root == root)
            {
                rootPicker = root;
                return;
            }
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(root, out string guid, out long localId))
            {
                _status = "Save the selected DialogueNode as an asset first.";
                return;
            }

            try
            {
                SaveCurrent();
                if (!AssetDatabase.IsValidFolder(LayoutDirectory))
                    AssetDatabase.CreateFolder("Assets/_Game/Editor/NarrativeGraph", "Layouts");
                string path = $"{LayoutDirectory}/Layout_{guid}_{localId}.asset";
                var found = AssetDatabase.LoadAssetAtPath<NarrativeGraphLayout>(path);
                if (found == null)
                {
                    if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                        throw new InvalidOperationException("The layout path is occupied by another asset.");
                    found = CreateInstance<NarrativeGraphLayout>();
                    found.Initialize(root);
                    AssetDatabase.CreateAsset(found, path);
                    AssetDatabase.SaveAssetIfDirty(found);
                }
                if (found.Root != root)
                    throw new InvalidOperationException("This layout belongs to another dialogue root.");

                layout = found;
                if (level == null)
                {
                    string rootPath = AssetDatabase.GetAssetPath(root);
                    var inferred = AssetDatabase.FindAssets("t:LevelDefinition", new[] { "Assets/_Game" })
                        .Select(AssetDatabase.GUIDToAssetPath)
                        .Where(candidate =>
                        {
                            string folder = Path.GetDirectoryName(candidate)?.Replace('\\', '/');
                            return !string.IsNullOrEmpty(folder) && rootPath.StartsWith(folder + "/", StringComparison.Ordinal);
                        })
                        .OrderByDescending(candidate => candidate.Length)
                        .Select(AssetDatabase.LoadAssetAtPath<LevelDefinition>).FirstOrDefault(candidate => candidate != null);
                    if (inferred != null) SetLevel(inferred);
                }
                rootPicker = root;
                selected = root;
                _sidebarScroll = Vector2.zero;
                _validation = null;
                _cluesDirty = true;
                InvalidatePreview();
                ClearInteraction();
                _fitRequested = true;
                _status = "Opened " + root.name;
            }
            catch (Exception exception)
            {
                _status = "Could not open graph: " + exception.Message;
                Debug.LogException(exception);
            }
        }

        private void SaveCurrent()
        {
            if (layout == null || layout.Root == null) return;
            layout.RememberVisibleNodes();
            AssetDatabase.SaveAssetIfDirty(layout);
            foreach (var node in layout.Positions().Keys.Concat(_edited).Distinct())
                if (node != null && EditorUtility.IsPersistent(node))
                    AssetDatabase.SaveAssetIfDirty(node);
            _edited.Clear();
            _status = "Graph and dialogue assets saved.";
        }

        private void Changed(DialogueNode node = null)
        {
            if (node != null) _edited.Add(node);
            _validation = null;
            _cluesDirty = true;
            InvalidatePreview();
            Repaint();
        }

        private void InvalidatePreview() => _preview = null;

        private void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Narrative editing and preview are disabled in Play Mode.", MessageType.Info);
                return;
            }
            DrawToolbar();
            if (layout == null || layout.Root == null)
            {
                EditorGUILayout.HelpBox("Choose a DialogueNode and click Open. Or select a LevelDefinition and use its conversation menu.", MessageType.Info);
                DrawStatus();
                return;
            }

            if (selected != null && !layout.Positions().ContainsKey(selected)) selected = null;
            using (new EditorGUILayout.HorizontalScope())
            {
                var canvas = GUILayoutUtility.GetRect(100, 100, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                DrawCanvas(canvas);
                float width = Mathf.Clamp(position.width * .32f, 285f, 400f);
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(width), GUILayout.ExpandHeight(true)))
                {
                    inspectorTab = GUILayout.Toolbar(inspectorTab, new[] { "Node", "Preview", "Issues" });
                    _sidebarScroll = EditorGUILayout.BeginScrollView(_sidebarScroll);
                    switch (inspectorTab)
                    {
                        case 0: DrawNodeInspector(); break;
                        case 1: DrawPreview(); break;
                        case 2: DrawValidation(); break;
                    }
                    EditorGUILayout.EndScrollView();
                }
            }
            DrawStatus();
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUILayout.LabelField("Case", GUILayout.Width(30));
                var value = (LevelDefinition)EditorGUILayout.ObjectField(level, typeof(LevelDefinition), false, GUILayout.Width(145));
                if (value != level) SetLevel(value);
                using (new EditorGUI.DisabledScope(level == null))
                    if (GUILayout.Button("Conversations ▾", EditorStyles.toolbarDropDown, GUILayout.Width(125))) ShowRootsMenu();
                EditorGUILayout.LabelField("Root", GUILayout.Width(32));
                rootPicker = (DialogueNode)EditorGUILayout.ObjectField(rootPicker, typeof(DialogueNode), false, GUILayout.MinWidth(80));
                using (new EditorGUI.DisabledScope(rootPicker == null))
                    if (GUILayout.Button("Open", EditorStyles.toolbarButton, GUILayout.Width(45))) OpenRoot(rootPicker);
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            using (new EditorGUI.DisabledScope(layout == null || layout.Root == null))
            {
                GUILayout.Label("Name", GUILayout.Width(34));
                newNodeName = GUILayout.TextField(newNodeName, GUILayout.Width(125));
                if (GUILayout.Button("+ Node", EditorStyles.toolbarButton, GUILayout.Width(58))) CreateNode();
                if (GUILayout.Button("Auto layout", EditorStyles.toolbarButton, GUILayout.Width(85)))
                {
                    layout.Arrange();
                    _fitRequested = true;
                }
                if (GUILayout.Button("Fit", EditorStyles.toolbarButton, GUILayout.Width(35))) _fitRequested = true;
                if (GUILayout.Button("Validate", EditorStyles.toolbarButton, GUILayout.Width(66)))
                {
                    ValidateGraph();
                    inspectorTab = 2;
                    _sidebarScroll = Vector2.zero;
                }
                if (GUILayout.Button("Save", EditorStyles.toolbarButton, GUILayout.Width(45))) SaveCurrent();
                GUILayout.FlexibleSpace();
                GUILayout.Label($"{zoom * 100:0}%", EditorStyles.miniLabel, GUILayout.Width(43));
            }
        }

        private void DrawStatus()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(string.IsNullOrEmpty(_status) ? "Drag an output to a card. Middle mouse / empty drag pans; wheel zooms." : _status,
                    EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (layout != null && layout.Root != null)
                {
                    bool dirty = EditorUtility.IsDirty(layout) || layout.Positions().Keys.Concat(_edited).Any(node => node != null && EditorUtility.IsDirty(node));
                    GUILayout.Label(dirty ? "Unsaved changes" : "Saved", EditorStyles.miniLabel);
                }
            }
        }

        private void ShowRootsMenu()
        {
            var menu = new GenericMenu();
            AddRootMenu(menu, "Friend conversation", level.FriendConversation);
            foreach (var clue in FindCaseClues())
                if (clue.Dialogue != null) AddRootMenu(menu, "Clues/" + clue.name, clue.Dialogue);
            foreach (var ending in level.Endings)
                if (ending != null) AddRootMenu(menu, "Endings/" + ending.name, ending.Narration);
            if (level.FallbackEnding != null)
                AddRootMenu(menu, "Fallback ending", level.FallbackEnding.Narration);
            menu.ShowAsContext();
        }

        private void AddRootMenu(GenericMenu menu, string label, DialogueNode root)
        {
            if (root == null) menu.AddDisabledItem(new GUIContent(label + " (not assigned)"));
            else menu.AddItem(new GUIContent(label), layout != null && layout.Root == root, () => OpenRoot(root));
        }

        private IEnumerable<ClueDefinition> FindCaseClues()
        {
            string path = level != null ? AssetDatabase.GetAssetPath(level) : "";
            string folder = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder)) yield break;
            foreach (var guid in AssetDatabase.FindAssets("t:ClueDefinition", new[] { folder }))
            {
                var clue = AssetDatabase.LoadAssetAtPath<ClueDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (clue != null) yield return clue;
            }
        }

        private List<ClueDefinition> PreviewClues()
        {
            if (!_cluesDirty) return _clueCache;
            var clues = new HashSet<ClueDefinition>(FindCaseClues());
            var roots = new List<DialogueNode> { layout.Root };
            if (level != null)
            {
                roots.Add(level.FriendConversation);
                roots.AddRange(clues.Select(clue => clue.Dialogue));
                foreach (var ending in level.Endings.Concat(new[] { level.FallbackEnding }))
                {
                    if (ending == null) continue;
                    roots.Add(ending.Narration);
                    AddClues(clues, ending.RequiredClues);
                    AddClues(clues, ending.ForbiddenClues);
                }
            }
            foreach (var node in NarrativeGraphModel.Collect(roots.Concat(layout.Members)))
            {
                AddClues(clues, node.RequiredClues);
                foreach (var choice in node.Choices)
                    if (choice != null) AddClues(clues, choice.RequiredClues);
            }
            _clueCache = clues.OrderBy(clue => clue.DisplayName).ThenBy(clue => clue.name).ToList();
            _evidence.IntersectWith(_clueCache);
            _cluesDirty = false;
            return _clueCache;
        }

        private static void AddClues(HashSet<ClueDefinition> target, IReadOnlyList<ClueDefinition> source)
        {
            if (source == null) return;
            foreach (var clue in source)
                if (clue != null) target.Add(clue);
        }

        private void CreateNode()
        {
            try
            {
                string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(layout.Root))?.Replace('\\', '/');
                if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder) ||
                    !(folder == "Assets" || folder.StartsWith("Assets/", StringComparison.Ordinal)))
                    throw new InvalidOperationException("The root must be in a writable Assets folder.");
                string name = string.IsNullOrWhiteSpace(newNodeName) ? "New dialogue" : newNodeName.Trim();
                foreach (char character in Path.GetInvalidFileNameChars()) name = name.Replace(character, '_');
                name = name.Replace('/', '_').Replace('\\', '_').TrimEnd('.', ' ');
                if (string.IsNullOrEmpty(name)) name = "New dialogue";
                string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + name + ".asset");
                var node = CreateInstance<DialogueNode>();
                node.name = Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(node, path);
                AssetDatabase.SaveAssetIfDirty(node);
                AddExisting(node);
                _status = "Created " + node.name + ". Connect it to the conversation to make it playable.";
            }
            catch (Exception exception) { _status = "Could not create node: " + exception.Message; Debug.LogException(exception); }
        }

        private void AddExisting(DialogueNode node)
        {
            if (node == null || !EditorUtility.IsPersistent(node)) return;
            if (!layout.Positions().ContainsKey(node))
            {
                // Place visible new cards at the right edge; no overlap with prior columns.
                var positions = layout.Positions();
                float x = positions.Count == 0 ? 0 : positions.Values.Max(value => value.x) + NarrativeGraphModel.NodeWidth + 60f;
                layout.SetPosition(node, new Vector2(x, 0));
            }
            selected = node;
            inspectorTab = 0;
            _sidebarScroll = Vector2.zero;
            Center(node);
            Changed();
        }

        private void Center(DialogueNode node)
        {
            if (layout.Positions().TryGetValue(node, out var location))
                pan = _lastCanvas.size * .5f - (location + new Vector2(NarrativeGraphModel.NodeWidth, NarrativeGraphModel.Height(node)) * .5f) * zoom;
        }

        private void ValidateGraph()
        {
            _validation = new LevelValidationReport();
            var assets = AssetDatabase.FindAssets("t:ClueDefinition")
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ClueDefinition>);
            LevelContentValidation.ValidateDialogueGraph(new[] { layout.Root }.Concat(layout.Members), assets, _validation);
            var reachable = new HashSet<DialogueNode>(NarrativeGraphModel.Collect(new[] { layout.Root }));
            foreach (var node in layout.Positions().Keys)
                if (!reachable.Contains(node))
                    _validation.Warning("DRAFT_NODE", node.name, "Not structurally linked from this graph's root. Drafts are not played.");
            _status = $"Validation: {_validation.ErrorCount} error(s), {_validation.WarningCount} warning(s).";
        }

        private void DrawValidation()
        {
            EditorGUILayout.LabelField("Graph validation", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Checks this graph and draft cards. Use Tools > UNVIRAL > Validation > Validate Project for scene placement and ending rules.", MessageType.Info);
            if (GUILayout.Button("Validate this graph")) ValidateGraph();
            if (_validation == null)
            {
                EditorGUILayout.LabelField("No current report. Run validation after an edit.");
                return;
            }
            EditorGUILayout.LabelField($"{_validation.ErrorCount} errors / {_validation.WarningCount} warnings", EditorStyles.boldLabel);
            foreach (var issue in _validation.Issues)
                EditorGUILayout.HelpBox(issue.ToString(), issue.Severity == ValidationSeverity.Error ? MessageType.Error : MessageType.Warning);
            if (_validation.Issues.Count == 0) EditorGUILayout.HelpBox("No structural issues found.", MessageType.Info);
        }

        private void DrawNodeInspector()
        {
            EditorGUILayout.LabelField("Add existing dialogue", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                _existingPicker = (DialogueNode)EditorGUILayout.ObjectField(_existingPicker, typeof(DialogueNode), false);
                using (new EditorGUI.DisabledScope(_existingPicker == null))
                    if (GUILayout.Button("Add", GUILayout.Width(48))) AddExisting(_existingPicker);
            }
            if (selected == null)
            {
                EditorGUILayout.HelpBox("Select a node card to edit its dialogue and routes.", MessageType.Info);
                return;
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(selected.name, EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Ping asset")) EditorGUIUtility.PingObject(selected);
                if (GUILayout.Button("Center")) Center(selected);
                using (new EditorGUI.DisabledScope(!layout.CanForget(selected)))
                    if (GUILayout.Button("Hide card"))
                    {
                        if (layout.Forget(selected)) { selected = null; Changed(); }
                        return;
                    }
            }
            if (selected == layout.Root) EditorGUILayout.LabelField("Entry node", EditorStyles.miniBoldLabel);
            var node = selected;
            using var data = new SerializedObject(node);
            data.Update();
            foreach (var name in new[] { "speaker", "avatar", "text", "voice", "advanceMode", "noVoiceDelay", "requiredClues", "fallback", "next" })
                EditorGUILayout.PropertyField(data.FindProperty(name), true);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Answers", EditorStyles.boldLabel);
            var choices = data.FindProperty("choices");
            int remove = -1, moveFrom = -1, moveTo = -1;
            for (int i = 0; i < choices.arraySize; i++)
            {
                var choice = choices.GetArrayElementAtIndex(i);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField($"Answer {i + 1}", EditorStyles.boldLabel);
                        using (new EditorGUI.DisabledScope(i == 0))
                            if (GUILayout.Button("↑", GUILayout.Width(25))) { moveFrom = i; moveTo = i - 1; }
                        using (new EditorGUI.DisabledScope(i == choices.arraySize - 1))
                            if (GUILayout.Button("↓", GUILayout.Width(25))) { moveFrom = i; moveTo = i + 1; }
                        if (GUILayout.Button("Remove", GUILayout.Width(70))) remove = i;
                    }
                    foreach (var field in new[] { "label", "requiredClues", "next", "recordsDecision" })
                        EditorGUILayout.PropertyField(choice.FindPropertyRelative(field), true);
                    if (choice.FindPropertyRelative("recordsDecision").boolValue)
                        foreach (var field in new[] { "topicId", "choiceId", "accuracy" })
                            EditorGUILayout.PropertyField(choice.FindPropertyRelative(field));
                }
            }
            bool add = GUILayout.Button("+ Add answer");
            // Apply before modifying array size or order to avoid stale serialized properties.
            if (data.hasModifiedProperties)
            {
                layout.RememberVisibleNodes();
                if (data.ApplyModifiedProperties())
                {
                    layout.RememberVisibleNodes();
                    Changed(node);
                }
            }
            if (remove >= 0)
            {
                ClearInteraction();
                layout.RememberVisibleNodes();
                if (NarrativeGraphModel.RemoveChoice(node, remove)) Changed(node);
            }
            else if (moveFrom >= 0)
            {
                ClearInteraction();
                if (NarrativeGraphModel.MoveChoice(node, moveFrom, moveTo)) Changed(node);
            }
            else if (add && NarrativeGraphModel.AddChoice(node)) Changed(node);

            if (node.Choices.Count > 0 && node.Next != null)
                EditorGUILayout.HelpBox("Next is ignored when a node has answers. Connect each answer's port instead.", MessageType.Warning);
        }

        private void DrawPreview()
        {
            EditorGUILayout.LabelField("Conversation simulator", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Runs the real DialogueCursor in an isolated LevelSession. No scenes, audio, or gameplay state are changed.", MessageType.Info);
            if (level == null)
            {
                EditorGUILayout.HelpBox("Choose a LevelDefinition in the toolbar.", MessageType.Warning);
                return;
            }
            EditorGUILayout.LabelField("Discovered evidence", EditorStyles.boldLabel);
            foreach (var clue in PreviewClues())
            {
                bool previous = _evidence.Contains(clue);
                bool next = EditorGUILayout.ToggleLeft(clue.DisplayName + " [" + clue.name + "]", previous);
                if (next == previous) continue;
                if (next) _evidence.Add(clue); else _evidence.Remove(clue);
                InvalidatePreview();
            }
            if (GUILayout.Button("Start / restart preview"))
                _preview = new NarrativeGraphPreview(level, layout.Root, _evidence);
            if (_preview == null) return;
            EditorGUILayout.LabelField($"Departure gate: {_preview.Session.QualifiedClueCount}/{_preview.Session.MinimumClues} (preview can bypass)", EditorStyles.wordWrappedMiniLabel);
            var cursor = _preview.Cursor;
            if (!string.IsNullOrEmpty(cursor.Error)) EditorGUILayout.HelpBox(cursor.Error, MessageType.Error);
            else if (cursor.IsComplete)
            {
                EditorGUILayout.HelpBox(_preview.IsEnding ? "Ending narration complete." : "Conversation complete.", MessageType.Info);
                if (_preview.IsFriendConversation)
                {
                    EditorGUILayout.LabelField("Selected ending", EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(_preview.SelectedEnding != null ? _preview.SelectedEnding.Title : "No authored ending");
                    if (!_preview.IsEnding && _preview.SelectedEnding != null && _preview.SelectedEnding.Narration != null &&
                        GUILayout.Button("Preview ending narration")) _preview.StartEnding();
                }
            }
            else
            {
                var node = cursor.Current;
                EditorGUILayout.Space();
                EditorGUILayout.LabelField(node.Speaker, EditorStyles.boldLabel);
                EditorGUILayout.LabelField(node.Text, EditorStyles.wordWrappedLabel);
                if (node.Voice != null) EditorGUILayout.LabelField("Voice: " + node.Voice.name, EditorStyles.miniLabel);
                if (layout.Positions().ContainsKey(node) && GUILayout.Button("Locate current node")) Center(node);
                if (cursor.AvailableChoices.Count == 0)
                {
                    if (GUILayout.Button("Continue")) _preview.Advance();
                }
                else
                {
                    int picked = -1;
                    for (int i = 0; i < cursor.AvailableChoices.Count; i++)
                        if (GUILayout.Button(cursor.AvailableChoices[i].Label, new GUIStyle(GUI.skin.button) { wordWrap = true }))
                            picked = i;
                    if (picked >= 0) _preview.Choose(picked);
                }
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Recorded decisions", EditorStyles.boldLabel);
            foreach (var decision in _preview.Session.Decisions.Values)
                EditorGUILayout.LabelField($"{decision.TopicId}: {decision.ChoiceId} ({decision.Accuracy})", EditorStyles.wordWrappedLabel);
        }

    }
}
