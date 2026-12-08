using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InvestigationGame.Editor
{
    public sealed class ScenarioPrefabWindow : EditorWindow
    {
        private enum Kind { Clue, Item, Door }
        [SerializeField] private LevelDefinition level;
        [SerializeField] private Kind kind;
        [SerializeField] private string displayName = "";
        [SerializeField] private string examination = "";
        [SerializeField] private bool qualifies = true;
        [SerializeField] private bool physical = true;
        [SerializeField] private Sprite icon;
        [SerializeField] private ItemDefinition key;
        [SerializeField] private float width = 1.8f, height = 2.2f, angle = -90f, duration = .55f;
        [SerializeField] private GameObject lastCreated;
        [SerializeField] private Vector3 placement = new Vector3(0, 1, -1);
        private string _message;
        private MessageType _type;
        private Vector2 _scroll;

        [MenuItem("Tools/UNVIRAL/Scenarios/Create Clue, Item or Door")]
        private static void OpenMenu() => Open(Selection.activeObject as LevelDefinition);

        public static void Open(LevelDefinition selected)
        {
            var window = GetWindow<ScenarioPrefabWindow>("Scenario Prefabs");
            window.minSize = new Vector2(350, 400);
            if (selected != null && selected != window.level)
            {
                window.level = selected;
                window.key = null;
                window.lastCreated = null;
                window._message = null;
            }
            window.Show();
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("Create investigation content", EditorStyles.largeLabel);
            EditorGUILayout.HelpBox("Create a case-local asset and a ready-to-place prefab. Nothing existing is overwritten. Drag the new prefab into the crime scene, or place it below.", MessageType.Info);
            var selected = (LevelDefinition)EditorGUILayout.ObjectField("Scenario", level, typeof(LevelDefinition), false);
            if (selected != level) { level = selected; key = null; lastCreated = null; _message = null; }
            string folder = null, error = null;
            try { folder = ScenarioPrefabFactory.CaseFolder(level); }
            catch (Exception exception) { error = exception.Message; }
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Warning);
            else EditorGUILayout.LabelField(folder + "/Prefabs", EditorStyles.wordWrappedMiniLabel);

            kind = (Kind)EditorGUILayout.EnumPopup("Create", kind);
            displayName = EditorGUILayout.TextField("Name", displayName);
            switch (kind)
            {
                case Kind.Clue:
                    EditorGUILayout.LabelField("Examination text");
                    examination = EditorGUILayout.TextArea(examination, GUILayout.MinHeight(65));
                    qualifies = EditorGUILayout.ToggleLeft("Counts toward leaving the crime scene", qualifies);
                    physical = EditorGUILayout.ToggleLeft("Allow rotating the object during inspection", physical);
                    EditorGUILayout.HelpBox("Creates a ClueDefinition, an examination DialogueNode, and a prefab. Turn off Counts Toward Exit for a decoy; it is still recorded and can unlock dialogue.", MessageType.Info);
                    break;
                case Kind.Item:
                    icon = (Sprite)EditorGUILayout.ObjectField("Inventory icon (optional)", icon, typeof(Sprite), false);
                    EditorGUILayout.HelpBox("Creates an ItemDefinition and pickup prefab. Use that exact definition when creating a locked door.", MessageType.Info);
                    break;
                case Kind.Door:
                    if (folder != null)
                    {
                        var items = AssetDatabase.IsValidFolder(folder + "/Items")
                            ? AssetDatabase.FindAssets("t:ItemDefinition", new[] { folder + "/Items" })
                                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ItemDefinition>)
                                .Where(item => item != null).OrderBy(item => item.DisplayName).ToArray()
                            : Array.Empty<ItemDefinition>();
                        int index = key == null ? 0 : Array.IndexOf(items, key) + 1;
                        int next = EditorGUILayout.Popup("Required item", index,
                            new[] { "None (unlocked)" }.Concat(items.Select(item => item.DisplayName + " [" + item.name + "]")).ToArray());
                        key = next == 0 ? null : items[next - 1];
                    }
                    width = EditorGUILayout.FloatField("Width (m)", width);
                    height = EditorGUILayout.FloatField("Height (m)", height);
                    angle = EditorGUILayout.FloatField("Opening angle", angle);
                    duration = EditorGUILayout.FloatField("Open time (seconds)", duration);
                    EditorGUILayout.HelpBox("The prefab root is the hinge at floor level. Keep the hinge and root BoxCollider; customize the Visual child. Use positive or negative angles for opposite opening directions.", MessageType.Info);
                    break;
            }
            bool busy = EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating;
            using (new EditorGUI.DisabledScope(error != null || busy))
                if (GUILayout.Button("Create prefab + content", GUILayout.Height(34))) Create();

            if (lastCreated != null)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Last created", EditorStyles.boldLabel);
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.ObjectField(lastCreated, typeof(GameObject), false);
                if (GUILayout.Button("Find prefab in Project")) { Selection.activeObject = lastCreated; EditorGUIUtility.PingObject(lastCreated); }
                placement = EditorGUILayout.Vector3Field("World position", placement);
                bool loaded = level != null && SceneManager.GetSceneByPath(level.CrimeScenePath ?? "").isLoaded;
                using (new EditorGUI.DisabledScope(!loaded || busy || error != null))
                    if (GUILayout.Button("Place in open Crime Scene")) Place();
                if (!loaded) EditorGUILayout.HelpBox("Open this scenario's Crime Scene to place the prefab. You can also drag it from Project into Scene view.", MessageType.Info);
            }
            if (!string.IsNullOrEmpty(_message)) EditorGUILayout.HelpBox(_message, _type);
            EditorGUILayout.EndScrollView();
        }

        private void Create()
        {
            try
            {
                lastCreated = kind switch
                {
                    Kind.Clue => ScenarioPrefabFactory.CreateClue(level, displayName, examination, qualifies, physical),
                    Kind.Item => ScenarioPrefabFactory.CreateItem(level, displayName, icon),
                    _ => ScenarioPrefabFactory.CreateDoor(level, displayName, key, width, height, angle, duration)
                };
                Selection.activeObject = lastCreated;
                EditorGUIUtility.PingObject(lastCreated);
                _message = "Prefab created. Place it, adjust its position and visuals, then save the scene and validate the case.";
                _type = MessageType.Info;
            }
            catch (Exception exception) { _message = exception.Message; _type = MessageType.Error; }
        }

        private void Place()
        {
            try
            {
                ScenarioPrefabFactory.PlaceInCrimeScene(level, lastCreated, placement);
                _message = "Placed in the Crime Scene. Move it into position and save the scene (Ctrl+S).";
                _type = MessageType.Info;
            }
            catch (Exception exception) { _message = exception.Message; _type = MessageType.Error; }
        }
    }
}
