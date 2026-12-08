using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace InvestigationGame.Editor
{
    /// <summary>Creates self-contained case-local prefabs using existing runtime components.</summary>
    public static class ScenarioPrefabFactory
    {
        public static string CaseFolder(LevelDefinition level)
        {
            if (level == null || !EditorUtility.IsPersistent(level) || ScenarioGenerator.IsUnconfigured(level))
                throw new InvalidOperationException("Select a configured LevelDefinition first.");
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(level))?.Replace('\\', '/');
            if (string.IsNullOrEmpty(folder) || !folder.StartsWith(ScenarioPaths.ContentRoot + "/", StringComparison.Ordinal) ||
                folder.Substring(ScenarioPaths.ContentRoot.Length + 1).Contains("/"))
                throw new InvalidOperationException("The LevelDefinition must be directly inside its own Content/<Case> folder.");
            var definitions = AssetDatabase.FindAssets("t:LevelDefinition", new[] { folder });
            if (definitions.Length != 1)
                throw new InvalidOperationException("The case folder must contain exactly one LevelDefinition.");
            return folder;
        }

        public static GameObject CreateClue(LevelDefinition level, string name, string examination, bool qualifies, bool physical)
        {
            ScenarioGenerator.RequireEditMode();
            string folder = CaseFolder(level);
            string stem = Stem(name);
            if (string.IsNullOrWhiteSpace(examination)) throw new ArgumentException("Write an examination line.");
            using var tx = new ScenarioAssetTransaction(level);
            EnsureFolders(tx, folder, "Clues", "Dialogues", "Prefabs");
            var node = ScenarioStarterContent.Node(tx, folder + "/Dialogues/Clue_" + stem + "_Examination.asset", "Investigator", examination);
            var clue = ScenarioStarterContent.Clue(tx, folder, stem, name.Trim(), qualifies, node);
            var prefab = CluePrefab(tx, folder, stem, clue, physical, new Vector3(.3f, .06f, .22f));
            tx.Commit();
            return prefab;
        }

        public static GameObject CreateItem(LevelDefinition level, string name, Sprite icon)
        {
            ScenarioGenerator.RequireEditMode();
            string folder = CaseFolder(level);
            string stem = Stem(name);
            using var tx = new ScenarioAssetTransaction(level);
            EnsureFolders(tx, folder, "Items", "Prefabs");
            var item = tx.Create<ItemDefinition>(folder + "/Items/Item_" + stem + ".asset", asset =>
                ScenarioStarterContent.Edit(asset, data =>
                {
                    data.FindProperty("displayName").stringValue = name.Trim();
                    data.FindProperty("icon").objectReferenceValue = icon;
                }));
            var prefab = ItemPrefab(tx, folder, stem, item);
            tx.Commit();
            return prefab;
        }

        public static GameObject CreateDoor(LevelDefinition level, string name, ItemDefinition key,
            float width, float height, float angle, float duration)
        {
            ScenarioGenerator.RequireEditMode();
            string folder = CaseFolder(level);
            string stem = Stem(name);
            if (key != null && !AssetDatabase.GetAssetPath(key).StartsWith(folder + "/Items/", StringComparison.Ordinal))
                throw new ArgumentException("Choose an item from this scenario's Items folder.");
            if (!Finite(width) || !Finite(height) || !Finite(angle) || !Finite(duration) ||
                width < .2f || height < .2f || Mathf.Abs(angle) < 1f || Mathf.Abs(angle) > 180f || duration < 0f)
                throw new ArgumentException("Door size must be at least 0.2 m, angle 1–180 degrees, duration non-negative.");
            using var tx = new ScenarioAssetTransaction(level);
            EnsureFolders(tx, folder, "Items", "Prefabs");
            var prefab = DoorPrefab(tx, folder, stem, key, width, height, angle, duration);
            tx.Commit();
            return prefab;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static void EnsureFolders(ScenarioAssetTransaction tx, string folder, params string[] names)
        { foreach (string name in names) tx.EnsureFolder(folder + "/" + name); }

        internal static string Stem(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Enter a name.");
            string stem = new string(name.Trim().Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_').ToArray());
            if (stem.Length > 60 || !stem.Any(char.IsLetterOrDigit))
                throw new ArgumentException("Use a name of up to 60 characters containing letters or numbers.");
            return stem;
        }

        internal static GameObject CluePrefab(ScenarioAssetTransaction tx, string folder, string stem,
            ClueDefinition definition, bool physical, Vector3 size) =>
            Build(tx, folder + "/Prefabs/Clue_" + stem + ".prefab", "Clue - " + definition.DisplayName, root =>
            {
                var visual = ModelHolder(root.transform, Vector3.zero, size, "Starter_Evidence");
                root.AddComponent<BoxCollider>().size = size;
                var clue = root.AddComponent<ClueInteractable>();
                ScenarioStarterContent.Edit(clue, data =>
                {
                    data.FindProperty("clue").objectReferenceValue = definition;
                    data.FindProperty("physicalInspection").boolValue = physical;
                    data.FindProperty("worldVisualRoot").objectReferenceValue = visual.transform;
                    data.FindProperty("inspectionText").stringValue = definition.Dialogue.Text;
                });
            });

        internal static GameObject ItemPrefab(ScenarioAssetTransaction tx, string folder, string stem, ItemDefinition definition) =>
            Build(tx, folder + "/Prefabs/Item_" + stem + ".prefab", "Item - " + definition.DisplayName, root =>
            {
                var size = new Vector3(.25f, .12f, .12f);
                ModelHolder(root.transform, Vector3.zero, size, "Starter_Key");
                root.AddComponent<BoxCollider>().size = size;
                ScenarioStarterContent.SetReference(root.AddComponent<ItemPickup>(), "item", definition);
            });

        internal static GameObject DoorPrefab(ScenarioAssetTransaction tx, string folder, string stem,
            ItemDefinition key, float width, float height, float angle, float duration) =>
            Build(tx, folder + "/Prefabs/Door_" + stem + ".prefab", "Door - " + stem, root =>
            {
                // The root is a floor-level hinge: its offset box collider rotates with the model.
                var center = new Vector3(width * .5f, height * .5f, 0);
                var size = new Vector3(width, height, .12f);
                ModelHolder(root.transform, center, size, "Starter_Door");
                var collider = root.AddComponent<BoxCollider>();
                collider.center = center;
                collider.size = size;
                ScenarioStarterContent.Edit(root.AddComponent<DoorInteractable>(), data =>
                {
                    data.FindProperty("requiredItem").objectReferenceValue = key;
                    data.FindProperty("hinge").objectReferenceValue = root.transform;
                    data.FindProperty("openAngle").floatValue = angle;
                    data.FindProperty("openDuration").floatValue = duration;
                });
            });

        private static GameObject ModelHolder(Transform parent, Vector3 position, Vector3 size, string material)
        {
            var holder = new GameObject("Visual");
            holder.transform.SetParent(parent, false);
            var mesh = Visual(holder.transform, position, size, material);
            mesh.name = "Editable Mesh";
            Object.DestroyImmediate(mesh.GetComponent<Collider>());
            return holder;
        }

        internal static GameObject Visual(Transform parent, Vector3 position, Vector3 size, string material)
        {
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Visual";
            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = position;
            visual.transform.localScale = size;
            var shared = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/" + material + ".mat");
            if (shared != null) visual.GetComponent<MeshRenderer>().sharedMaterial = shared;
            return visual;
        }

        private static GameObject Build(ScenarioAssetTransaction tx, string path, string name, Action<GameObject> configure)
        {
            // Open a SAVED, empty editor-only scene. Unlike NewScene(Additive), this
            // also works when the test runner or designer has an untitled scene.
            const string staging = ScenarioPaths.TemplatesRoot + "/PrefabStaging.unity";
            if (SceneManager.GetSceneByPath(staging).IsValid())
                throw new InvalidOperationException("Close the internal PrefabStaging scene before creating prefabs.");
            using var scope = new ScenarioSceneScope(staging);
            var scene = scope.Scene;
            if (scene.rootCount != 0)
                throw new InvalidOperationException("PrefabStaging must remain empty. Reimport its template.");
            if (!SceneManager.SetActiveScene(scene))
                throw new InvalidOperationException("Could not activate the prefab staging scene.");
            var root = new GameObject(name);
            try
            {
                configure(root);
                return tx.CreatePrefab(path, root);
            }
            finally
            {
                Object.DestroyImmediate(root);
                // Never save the staging scene. ScenarioSceneScope restores the prior
                // active scene and closes this temporary scene even on failure.
            }
        }

        public static GameObject PlaceInCrimeScene(LevelDefinition level, GameObject prefab, Vector3 position)
        {
            ScenarioGenerator.RequireEditMode();
            string folder = CaseFolder(level);
            if (prefab == null || !AssetDatabase.GetAssetPath(prefab).StartsWith(folder + "/Prefabs/", StringComparison.Ordinal))
                throw new ArgumentException("Choose a prefab belonging to this case.");
            var scene = SceneManager.GetSceneByPath(level.CrimeScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("Open this case's Crime Scene before placing a prefab.");
            var roots = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CrimeSceneRoot>(true)).ToArray();
            if (roots.Length != 1) throw new InvalidOperationException("Expected exactly one CrimeSceneRoot.");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            if (instance == null) throw new InvalidOperationException("Could not instantiate prefab.");
            instance.transform.SetParent(roots[0].transform, false);
            instance.transform.position = position;
            Undo.RegisterCreatedObjectUndo(instance, "Place scenario prefab");
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = instance;
            return instance;
        }
    }
}
