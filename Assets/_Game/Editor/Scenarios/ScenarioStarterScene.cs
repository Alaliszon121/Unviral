using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace InvestigationGame.Editor
{
    internal static class ScenarioStarterScene
    {
        public static void Populate(ScenarioSceneScope crime, ScenarioPaths paths,
            ScenarioAssetTransaction tx, ScenarioStarterContent content)
        {
            // Only modify the freshly copied template. Existing scenarios are never touched.
            var parent = crime.RequireOne<CrimeSceneRoot>().transform;
            Object.DestroyImmediate(crime.RequireOne<ClueInteractable>().gameObject);
            Object.DestroyImmediate(crime.RequireOne<ItemPickup>().gameObject);
            Object.DestroyImmediate(crime.RequireOne<DoorInteractable>().gameObject);
            var clue1 = ScenarioPrefabFactory.CluePrefab(tx, paths.Folder, "01", content.Clue1, true, new Vector3(.32f, .04f, .22f));
            var clue2 = ScenarioPrefabFactory.CluePrefab(tx, paths.Folder, "02", content.Clue2, true, new Vector3(.28f, .025f, .19f));
            var clue3 = ScenarioPrefabFactory.CluePrefab(tx, paths.Folder, "03", content.Clue3, false, new Vector3(.3f, .07f, .25f));
            var clue4 = ScenarioPrefabFactory.CluePrefab(tx, paths.Folder, "04", content.Clue4, true, new Vector3(.35f, .1f, .26f));
            var key = ScenarioPrefabFactory.ItemPrefab(tx, paths.Folder, "01", content.Item1);
            var door = ScenarioPrefabFactory.DoorPrefab(tx, paths.Folder, "01", content.Item1, 2f, 2.2f, -90f, .55f);

            var previous = SceneManager.GetActiveScene();
            try
            {
                if (!SceneManager.SetActiveScene(crime.Scene)) throw new InvalidOperationException("Could not activate cloned crime scene.");
                var props = new GameObject("Editable Clues and Items");
                props.transform.SetParent(parent, false);
                var table = ScenarioPrefabFactory.Visual(props.transform, new Vector3(-2.6f, .85f, -1.25f), new Vector3(1.55f, .15f, .85f), "");
                table.name = "Clue Table 1";
                var shelf = ScenarioPrefabFactory.Visual(props.transform, new Vector3(2.65f, .85f, -1.05f), new Vector3(1.4f, .15f, .85f), "");
                shelf.name = "Clue Table 2";
                Place(clue1, props.transform, new Vector3(-2.95f, .95f, -1.25f));
                Place(clue2, props.transform, new Vector3(-2.25f, .94f, -1.25f));
                Place(clue3, props.transform, new Vector3(2.4f, .96f, -1.05f));
                Place(key, props.transform, new Vector3(2.95f, 1f, -1.05f));
                Place(clue4, props.transform, new Vector3(-2f, .98f, 2.5f));
                Place(door, props.transform, new Vector3(-1f, 0f, 1f));
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        private static void Place(GameObject prefab, Transform parent, Vector3 position)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
            if (instance == null) throw new InvalidOperationException("Could not place " + prefab.name);
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
        }
    }
}
