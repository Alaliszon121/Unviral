using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System;

namespace InvestigationGame.Editor
{
    /// <summary>Simple designer entry point to Unity Prefab Mode.</summary>
    public sealed class UiDesignBrowser : EditorWindow
    {
        private Vector2 _scroll;
        [MenuItem("Tools/UNVIRAL/UI/Design Browser")]
        private static void Open()
        {
            var window = GetWindow<UiDesignBrowser>("UI Design");
            window.minSize = new Vector2(330, 380);
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("UNVIRAL — UI Design", EditorStyles.largeLabel);
            EditorGUILayout.HelpBox("Open a layout in Prefab Mode. Edit it using the Scene view and Inspector. Example rows are populated with game data at runtime.", MessageType.Info);
            bool busy = EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating;
            using (new EditorGUI.DisabledScope(busy))
            {
                EditorGUILayout.LabelField("Screens", EditorStyles.boldLabel);
                DrawLayout("MainMenu", "Main menu", "Title, background, case list");
                DrawLayout("Dialogue", "Dialogue and choices", "Speaker, subtitles, responses");
                DrawLayout("InvestigationHUD", "Investigation HUD", "Crosshair, clues, inventory and pause");
                DrawLayout("CinematicControls", "Cinematic controls", "Skip, continue and recovery buttons");
                DrawLayout("CinematicOverlay", "Cinematic overlay", "Video surface and fallback artwork");

                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField("Reusable components", EditorStyles.boldLabel);
                DrawLayout("SharedButton", "Shared button", "Inherited button appearance");
                DrawLayout("InventoryRow", "Inventory row", "Item icon and name");
                DrawLayout("TeacherClueBanner", "Teacher clue banner", "World-space background and hint text");

                EditorGUILayout.Space(8);
                if (EditableUiSetup.HasMissing())
                {
                    EditorGUILayout.HelpBox("Some default layouts are missing. Restore only those missing assets; existing designs will not be overwritten.", MessageType.Warning);
                    using (new EditorGUI.DisabledScope(PrefabStageUtility.GetCurrentPrefabStage() != null))
                        if (GUILayout.Button("Restore missing layouts"))
                        {
                            try { EditableUiSetup.CreateMissing(); }
                            catch (Exception e) { Debug.LogError(e.Message); }
                        }
                }
                if (GUILayout.Button("Show prefabs in Project"))
                {
                    var folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(EditableUiSetup.Folder);
                    if (folder != null) { Selection.activeObject = folder; EditorGUIUtility.PingObject(folder); }
                }
                if (GUILayout.Button("Validate UI bindings"))
                {
                    try { EditableUiSetup.ValidateFromMenu(); }
                    catch (Exception e) { Debug.LogError(e.Message); }
                }
            }
            EditorGUILayout.EndScrollView();
        }

        private static void DrawLayout(string name, string label, string description)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(EditableUiSetup.PathFor(name));
            using (new EditorGUI.DisabledScope(asset == null))
                if (GUILayout.Button("Edit " + label, GUILayout.Height(28))) AssetDatabase.OpenAsset(asset);
            EditorGUILayout.LabelField(asset != null ? description : description + " (missing)", EditorStyles.wordWrappedMiniLabel);
        }
    }
}
