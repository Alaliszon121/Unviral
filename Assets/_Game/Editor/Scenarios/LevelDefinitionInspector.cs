using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace InvestigationGame.Editor
{
    [CustomEditor(typeof(LevelDefinition))]
    public sealed class LevelDefinitionInspector : UnityEditor.Editor
    {
        private bool _register = true;
        private bool _advanced;
        private string _message;
        private MessageType _messageType = MessageType.Info;
        private LevelValidationReport _validation;

        [MenuItem("Tools/UNVIRAL/Scenarios/New Scenario")]
        private static void CreateDefinition()
        {
            try
            {
                ScenarioGenerator.RequireEditMode();
                string path = EditorUtility.SaveFilePanelInProject("New Unviral scenario", "Level_New", "asset",
                    "Choose a name for the new LevelDefinition.", ScenarioPaths.ContentRoot);
                if (string.IsNullOrEmpty(path)) return;
                // Never replace an existing definition even if the save panel offers it.
                if (ScenarioPaths.Exists(path))
                {
                    EditorUtility.DisplayDialog("File already exists", "Choose a new name. Existing assets are never overwritten.", "OK");
                    return;
                }
                var level = CreateInstance<LevelDefinition>();
                level.name = Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(level, path);
                AssetDatabase.SaveAssetIfDirty(level);
                Selection.activeObject = level;
                EditorGUIUtility.PingObject(level);
            }
            catch (Exception e) { Debug.LogError("Could not create LevelDefinition: " + e.Message); }
        }

        public override void OnInspectorGUI()
        {
            var level = (LevelDefinition)target;
            if (level == null) return;
            serializedObject.Update();
            EditorGUILayout.LabelField("UNVIRAL — Scenario", EditorStyles.largeLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("displayName"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("minimumClues"));
            if (serializedObject.ApplyModifiedProperties()) _validation = null;

            EditorGUILayout.Space();
            if (ScenarioGenerator.IsUnconfigured(level)) DrawGenerate(level);
            else DrawConfigured(level);

            if (!string.IsNullOrEmpty(_message))
                EditorGUILayout.HelpBox(_message, _messageType);
            if (_validation != null)
            {
                EditorGUILayout.LabelField($"Case validation: {_validation.ErrorCount} errors / {_validation.WarningCount} warnings", EditorStyles.boldLabel);
                foreach (var issue in _validation.Issues)
                    EditorGUILayout.HelpBox(issue.ToString(), issue.Severity == ValidationSeverity.Error ? MessageType.Error : MessageType.Warning);
            }

            EditorGUILayout.Space();
            serializedObject.Update();
            EditorGUILayout.LabelField("Cinematics", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("introVideo"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("outroVideo"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("introFallbackArt"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("outroFallbackArt"));
            EditorGUILayout.HelpBox("Assign a still image if a clip is missing or still being prepared. Clear the clip to use the still instead.", MessageType.Info);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Narrative", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("friendConversation"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("endings"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("fallbackEnding"));
            EditorGUILayout.LabelField("Fallback dialogue", EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("fallbackFriendSpeaker"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("fallbackFriendText"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("fallbackEndingSpeaker"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("fallbackEndingText"));

            _advanced = EditorGUILayout.Foldout(_advanced, "Advanced: scene paths", true);
            if (_advanced)
            {
                EditorGUILayout.HelpBox("Only edit paths if manually reconfiguring an existing case. Moving a scene requires updating its path and active Build Profile.", MessageType.Warning);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("apartmentScenePath"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("crimeScenePath"));
            }
            if (serializedObject.ApplyModifiedProperties()) _validation = null;
        }

        private void DrawGenerate(LevelDefinition level)
        {
            EditorGUILayout.HelpBox("Create an editable, story-neutral scenario: Clue 1–4, Item 1, Door 1, generic dialogue choices and four endings. Clue 2 is a decoy. Videos and item icon are left empty unless assigned.", MessageType.Info);
            string problem = ScenarioGenerator.ReadinessError(level);
            ScenarioPaths plan = null;
            if (problem == null)
            {
                try { plan = ScenarioGenerator.Plan(level); }
                catch (Exception exception) { problem = exception.Message; }
            }
            if (plan != null)
            {
                EditorGUILayout.LabelField("Case folder", EditorStyles.boldLabel);
                EditorGUILayout.SelectableLabel(plan.Folder, EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));
                if (plan.NeedsMove)
                    EditorGUILayout.LabelField("The definition will move into this folder (GUID preserved).", EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.LabelField("Clues • Dialogues • Endings • Items • Prefabs • Scenes • Art • Audio • Video", EditorStyles.wordWrappedMiniLabel);
            }
            if (!string.IsNullOrEmpty(problem)) EditorGUILayout.HelpBox(problem, MessageType.Warning);
            _register = EditorGUILayout.ToggleLeft("Add to MainMenu and active Build Profile", _register);
            using (new EditorGUI.DisabledScope(problem != null || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating))
                if (GUILayout.Button("Generate Scenario", GUILayout.Height(36)))
                {
                    bool proceed = EditorUtility.DisplayDialog("Generate scenario",
                        "Create a new starter case under:\n" + plan.Folder +
                        (plan.NeedsMove ? "\n\nMove this definition into that folder without changing its GUID." : "") +
                        (_register ? "\n\nAppend the case to MainMenu and enable its scenes in the active Build Profile." : "\n\nKeep this case unregistered for now.") +
                        "\n\nExisting gameplay assets will not be overwritten.", "Generate", "Cancel");
                    if (proceed) Generate(level);
                }
        }

        private void Generate(LevelDefinition level)
        {
            try
            {
                var result = ScenarioGenerator.Generate(level);
                _validation = result.Validation;
                _messageType = MessageType.Info;
                _message = "Scenario generated and validated. Open either scene or edit its narrative below.";
                if (_register)
                {
                    if (ScenarioRegistration.TryRegister(level, out string error))
                        _message += " Added to MainMenu and the active Build Profile.";
                    else
                    {
                        _messageType = MessageType.Warning;
                        _message += "\nRegistration could not finish: " + error + "\nUse Register / Enable Case after fixing this. Your generated case is safe.";
                    }
                }
                else _message += " Kept unregistered as a work in progress.";
                Debug.Log(_message, level);
                Selection.activeObject = level;
                EditorGUIUtility.PingObject(level);
                serializedObject.Update();
                GUIUtility.ExitGUI();
            }
            catch (ExitGUIException) { throw; }
            catch (Exception exception)
            {
                _message = "Generation stopped: " + exception.Message;
                _messageType = MessageType.Error;
                Debug.LogError(_message, level);
            }
        }

        private void DrawConfigured(LevelDefinition level)
        {
            bool apartment = !string.IsNullOrWhiteSpace(level.ApartmentScenePath) &&
                AssetDatabase.LoadAssetAtPath<SceneAsset>(level.ApartmentScenePath) != null;
            bool crime = !string.IsNullOrWhiteSpace(level.CrimeScenePath) &&
                AssetDatabase.LoadAssetAtPath<SceneAsset>(level.CrimeScenePath) != null;
            EditorGUILayout.LabelField("Scenario workspace", EditorStyles.boldLabel);
            if (!apartment || !crime)
                EditorGUILayout.HelpBox("A scene path is missing or invalid. Generation is disabled for configured levels to protect existing work. Correct the paths in Advanced or create a new LevelDefinition.", MessageType.Warning);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!apartment))
                        if (GUILayout.Button("Open Apartment", GUILayout.Height(30))) OpenScene(level.ApartmentScenePath);
                    using (new EditorGUI.DisabledScope(!crime))
                        if (GUILayout.Button("Open Crime Scene", GUILayout.Height(30))) OpenScene(level.CrimeScenePath);
                }
                using (new EditorGUI.DisabledScope(level.FriendConversation == null))
                    if (GUILayout.Button("Open Friend Narrative Graph", GUILayout.Height(26)))
                    {
                        Selection.activeObject = level;
                        EditorApplication.ExecuteMenuItem("Tools/UNVIRAL/Narrative/Open Narrative Graph");
                        GUIUtility.ExitGUI();
                    }
                if (GUILayout.Button("Create Clue / Item / Door Prefab", GUILayout.Height(30)))
                    ScenarioPrefabWindow.Open(level);
                EditorGUILayout.HelpBox("Customize dialogue text, voice clips, choices and evidence requirements. For props, edit visuals/colliders in the case-local prefabs. Keep the runtime systems and scene roots intact.", MessageType.Info);
                string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(level))?.Replace('\\', '/');
                EditorGUILayout.LabelField("Content folders", EditorStyles.miniBoldLabel);
                foreach (var group in new[] { new[] { "Clues", "Dialogues" }, new[] { "Endings", "Items" }, new[] { "Art", "Audio" }, new[] { "Video", "Scenes" }, new[] { "Prefabs" } })
                {
                    using (new EditorGUILayout.HorizontalScope())
                        foreach (var child in group)
                        {
                            string path = folder + "/" + child;
                            using (new EditorGUI.DisabledScope(!AssetDatabase.IsValidFolder(path)))
                                if (GUILayout.Button(child))
                                {
                                    Selection.activeObject = AssetDatabase.LoadAssetAtPath<DefaultAsset>(path);
                                    EditorGUIUtility.PingObject(Selection.activeObject);
                                    GUIUtility.ExitGUI();
                                }
                        }
                }
                if (GUILayout.Button("Validate This Case"))
                {
                    try
                    {
                        ScenarioGenerator.RequireEditMode();
                        ScenarioRegistration.RequireSavedCaseScenes(level);
                        _validation = ProjectValidation.ValidateLevelContent(level);
                        _message = "Validation reads the saved scenes. Full project validation also checks registration.";
                        _messageType = MessageType.Info;
                    }
                    catch (Exception e) { _message = e.Message; _messageType = MessageType.Warning; }
                }
                using (new EditorGUI.DisabledScope(!apartment || !crime))
                    if (GUILayout.Button("Register / Enable Case in MainMenu", GUILayout.Height(26)))
                    {
                        if (ScenarioRegistration.TryRegister(level, out string error))
                        {
                            _message = "Case registered in MainMenu and enabled in the active Build Profile.";
                            _messageType = MessageType.Info;
                        }
                        else { _message = error; _messageType = MessageType.Warning; }
                    }
                if (GUILayout.Button("Open UI Design Browser"))
                    EditorApplication.ExecuteMenuItem("Tools/UNVIRAL/UI/Design Browser");
                if (GUILayout.Button("Open MainMenu to Playtest")) OpenScene(ScenarioPaths.MenuPath);
            }
        }

        private void OpenScene(string path)
        {
            try
            {
                ScenarioGenerator.RequireEditMode();
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                GUIUtility.ExitGUI();
            }
            catch (ExitGUIException) { throw; }
            catch (Exception e) { _message = e.Message; _messageType = MessageType.Error; }
        }
    }
}
