using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace InvestigationGame.Editor
{
    /// <summary>One entry point for the team's common authoring and playtesting tasks.</summary>
    public sealed class UnviralWorkspace : EditorWindow
    {
        [SerializeField] private LevelDefinition scenario;
        private LevelDefinition[] _scenarios = Array.Empty<LevelDefinition>();
        private Vector2 _scroll;
        private LevelValidationReport _report;
        private string _message;
        private MessageType _messageType;

        [MenuItem("Tools/UNVIRAL/Workspace", false, 0)]
        public static void Open()
        {
            var window = GetWindow<UnviralWorkspace>("UNVIRAL");
            window.minSize = new Vector2(360, 420);
            window.RefreshScenarios();
            if (Selection.activeObject is LevelDefinition selected) window.SelectScenario(selected);
            window.Show();
        }

        [MenuItem("Assets/UNVIRAL/Open Scenario in Workspace", true)]
        private static bool CanOpenSelected() => Selection.activeObject is LevelDefinition;
        [MenuItem("Assets/UNVIRAL/Open Scenario in Workspace")]
        private static void OpenSelected() => Open();

        private void OnEnable()
        {
            RefreshScenarios();
            EditorApplication.projectChanged += RefreshScenarios;
        }

        private void OnDisable() => EditorApplication.projectChanged -= RefreshScenarios;

        private void RefreshScenarios()
        {
            _scenarios = AssetDatabase.FindAssets("t:LevelDefinition", new[] { ScenarioPaths.ContentRoot })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<LevelDefinition>)
                .Where(asset => asset != null)
                .OrderBy(asset => asset.DisplayName, StringComparer.OrdinalIgnoreCase).ToArray();
            if (scenario == null && _scenarios.Length > 0) SelectScenario(_scenarios[0]);
            Repaint();
        }

        private void OnSelectionChange()
        {
            if (Selection.activeObject is LevelDefinition selected && selected != scenario)
                SelectScenario(selected);
        }

        private void SelectScenario(LevelDefinition selected)
        {
            scenario = selected;
            _report = null;
            _message = null;
            Repaint();
        }

        private static bool InEditMode => !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating &&
            PrefabStageUtility.GetCurrentPrefabStage() == null;

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("UNVIRAL", EditorStyles.largeLabel);
            EditorGUILayout.LabelField("Author cases, design UI, and playtest the game.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(8);
            if (!InEditMode)
                EditorGUILayout.HelpBox("Exit Play Mode and Prefab Mode and wait for compilation before changing scenarios.", MessageType.Info);

            using (new EditorGUI.DisabledScope(!InEditMode))
            {
                Section("Scenarios");
                var options = new[] { "Select a scenario" }.Concat(_scenarios.Select(s => s.DisplayName + "  (" + s.name + ")")).ToArray();
                int index = Array.IndexOf(_scenarios, scenario) + 1;
                int chosen = EditorGUILayout.Popup("Active scenario", index, options);
                if (chosen != index) SelectScenario(chosen == 0 ? null : _scenarios[chosen - 1]);
                if (scenario != null && !_scenarios.Contains(scenario))
                    EditorGUILayout.LabelField("Selected asset: " + scenario.name, EditorStyles.wordWrappedMiniLabel);
                if (GUILayout.Button("New scenario", GUILayout.Height(30)))
                    EditorApplication.ExecuteMenuItem("Tools/UNVIRAL/Scenarios/New Scenario");

                if (scenario != null)
                {
                    bool apartment = SceneExists(scenario.ApartmentScenePath);
                    bool crime = SceneExists(scenario.CrimeScenePath);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Scenario settings")) Ping(scenario);
                        if (GUILayout.Button("Find content")) PingFolder(scenario);
                    }
                    if (ScenarioGenerator.IsUnconfigured(scenario))
                    {
                        EditorGUILayout.HelpBox("This scenario is not generated yet. Open Scenario settings and click Generate Scenario.", MessageType.Info);
                        if (GUILayout.Button("Configure and generate scenario")) Ping(scenario);
                    }
                    else
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            using (new EditorGUI.DisabledScope(!apartment))
                                if (GUILayout.Button("Open apartment")) OpenScene(scenario.ApartmentScenePath);
                            using (new EditorGUI.DisabledScope(!crime))
                                if (GUILayout.Button("Open crime scene")) OpenScene(scenario.CrimeScenePath);
                        }
                        using (new EditorGUI.DisabledScope(!crime))
                            if (GUILayout.Button("Create clue, item or door")) ScenarioPrefabWindow.Open(scenario);
                        using (new EditorGUI.DisabledScope(!apartment || !crime))
                            if (GUILayout.Button("Register / enable scenario in game")) Register();
                    }
                }

                Section("Narrative");
                using (new EditorGUI.DisabledScope(scenario == null || scenario.FriendConversation == null))
                    if (GUILayout.Button("Open scenario's narrative graph", GUILayout.Height(28)))
                    {
                        Selection.activeObject = scenario;
                        EditorApplication.ExecuteMenuItem("Tools/UNVIRAL/Narrative/Open Narrative Graph");
                    }
                EditorGUILayout.LabelField("Edit dialogue, choices, evidence conditions and endings.", EditorStyles.wordWrappedMiniLabel);

                Section("UI and art");
                if (GUILayout.Button("Open UI Design Browser", GUILayout.Height(28)))
                    EditorApplication.ExecuteMenuItem("Tools/UNVIRAL/UI/Design Browser");
                using (new EditorGUI.DisabledScope(!EditablePropTools.CanFitSelected()))
                    if (GUILayout.Button("Fit selected prop box collider"))
                    {
                        try { EditablePropTools.FitSelected(); }
                        catch (Exception e) { SetMessage(e.Message, MessageType.Error); }
                    }
                EditorGUILayout.LabelField("Select a prop or its visual child in the scene to fit its collider.", EditorStyles.wordWrappedMiniLabel);

                Section("Validation");
                using (new EditorGUI.DisabledScope(scenario == null || ScenarioGenerator.IsUnconfigured(scenario)))
                    if (GUILayout.Button("Validate active scenario")) ValidateScenario();
                if (GUILayout.Button("Validate project (including UI)"))
                    EditorApplication.ExecuteMenuItem("Tools/UNVIRAL/Validation/Validate Project");

                Section("Playtest");
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Open MainMenu")) OpenScene(ScenarioPaths.MenuPath);
                    if (GUILayout.Button("Play from MainMenu"))
                        if (OpenScene(ScenarioPaths.MenuPath)) EditorApplication.isPlaying = true;
                }
            }
            if (!string.IsNullOrEmpty(_message)) EditorGUILayout.HelpBox(_message, _messageType);
            if (_report != null)
            {
                EditorGUILayout.LabelField($"{_report.ErrorCount} errors / {_report.WarningCount} warnings", EditorStyles.boldLabel);
                foreach (var issue in _report.Issues)
                    EditorGUILayout.HelpBox(issue.ToString(), issue.Severity == ValidationSeverity.Error ? MessageType.Error : MessageType.Warning);
            }
            EditorGUILayout.EndScrollView();
        }

        private static void Section(string heading)
        {
            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField(heading, EditorStyles.boldLabel);
        }

        private static bool SceneExists(string path) =>
            !string.IsNullOrWhiteSpace(path) && AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;

        private static void Ping(UnityEngine.Object asset)
        {
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        private static void PingFolder(LevelDefinition level)
        {
            var folder = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(level))?.Replace('\\', '/');
            var asset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(folder);
            if (asset != null) Ping(asset);
        }

        private bool OpenScene(string path)
        {
            if (!InEditMode || !SceneExists(path))
            {
                SetMessage("The scene is missing or cannot be opened in the current editor mode.", MessageType.Warning);
                return false;
            }
            try
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                SetMessage("Opened " + System.IO.Path.GetFileNameWithoutExtension(path), MessageType.Info);
                return true;
            }
            catch (Exception e) { SetMessage(e.Message, MessageType.Error); return false; }
        }

        private void Register()
        {
            if (ScenarioRegistration.TryRegister(scenario, out var error))
                SetMessage("Scenario enabled in MainMenu and the active Build Profile.", MessageType.Info);
            else SetMessage(error, MessageType.Error);
        }

        private void ValidateScenario()
        {
            try
            {
                ScenarioRegistration.RequireSavedCaseScenes(scenario);
                _report = ProjectValidation.ValidateLevelContent(scenario);
                SetMessage("Validation completed for the saved scenario.", MessageType.Info);
            }
            catch (Exception e) { _report = null; SetMessage(e.Message, MessageType.Error); }
        }

        private void SetMessage(string message, MessageType type)
        {
            _message = message;
            _messageType = type;
        }
    }
}
