using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace InvestigationGame.Editor
{
    public static class ProjectValidation
    {
        private const string MenuPath = "Assets/_Game/Scenes/MainMenu.unity";

        [MenuItem("Tools/UNVIRAL/Validation/Validate Project")]
        private static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                PrefabStageUtility.GetCurrentPrefabStage() != null)
            {
                Debug.LogWarning("Exit Play Mode and Prefab Mode before validating.");
                return;
            }
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogWarning("Save your open scenes before validating. Validation reads saved assets.");
                    return;
                }
            Validate().Log();
        }

        public static LevelValidationReport Validate()
        {
            var report = new LevelValidationReport();
            try { EditableUiSetup.ValidateAssets(); }
            catch (Exception exception) { report.Error("UI_LAYOUT", EditableUiSetup.Folder, exception.Message); }
            var buildScenes = EditorBuildSettings.scenes.Where(scene => scene.enabled)
                .Select(scene => scene.path).ToArray();
            if (buildScenes.FirstOrDefault() != MenuPath)
                report.Error("BUILD_FIRST_SCENE", MenuPath, "Enable MainMenu as the first scene in the active Build Profile.");

            var levels = new List<LevelDefinition>();
            VisitScene(MenuPath, report, scene =>
            {
                CheckPresentation(scene, report, 1);
                var menu = Single<LevelMenuController>(scene, report);
                if (menu == null) return;
                ValidateServices(menu, report);
                var view = Single<MainMenuView>(scene, report);
                if (view != null && Reference<LevelMenuController>(view, "menu", report) != menu)
                    report.Error("MENU_VIEW", Place(view), "Menu view must reference the scene's controller.");
                foreach (var level in menu.Levels)
                {
                    if (level == null) report.Error("MENU_NULL_LEVEL", Place(menu), "Remove or fill the empty level slot.");
                    else if (levels.Contains(level)) report.Error("MENU_DUPLICATE_LEVEL", Place(menu), "Duplicate level: " + level.name);
                    else levels.Add(level);
                }
                if (levels.Count == 0)
                    report.Error("MENU_NO_LEVELS", Place(menu), "No playable levels registered.");
            });

            foreach (var guid in AssetDatabase.FindAssets("t:LevelDefinition", new[] { "Assets/_Game" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);
                if (level != null && !levels.Contains(level))
                    report.Warning("LEVEL_NOT_REGISTERED", path, "Not in MainMenu; ignored as work in progress.");
            }
            foreach (var group in levels.GroupBy(level => level.ApartmentScenePath))
                if (group.Count() > 1)
                    report.Error("APARTMENT_SHARED", group.Key ?? "(empty)", "Each playable level needs its own apartment director and scene.");

            foreach (var level in levels)
            {
                string apartment = level.ApartmentScenePath, crime = level.CrimeScenePath;
                if (apartment == crime || apartment == MenuPath || crime == MenuPath)
                    report.Error("LEVEL_SCENE_COLLISION", level.name, "Menu, apartment and crime must be distinct scenes.");
                foreach (string path in new[] { apartment, crime })
                    if (!buildScenes.Contains(path))
                        report.Error("BUILD_SCENE_DISABLED", level.name, "Enable scene in the active Build Profile: " + path);
                if (level.IntroVideo == null || level.OutroVideo == null)
                    report.Warning("VIDEO_MISSING", level.name, "Missing intro/outro clip; the game will display a fallback.");

                ValidateCaseScenes(level, report);
            }
            return report;
        }

        /// <summary>Validate one saved case regardless of registration or active Build Profile.</summary>
        public static LevelValidationReport ValidateLevelContent(LevelDefinition level)
        {
            var report = new LevelValidationReport();
            if (level == null)
            {
                report.Error("LEVEL_MISSING", "Level", "Assign a LevelDefinition.");
                return report;
            }
            if (level.ApartmentScenePath == level.CrimeScenePath ||
                level.ApartmentScenePath == MenuPath || level.CrimeScenePath == MenuPath)
                report.Error("LEVEL_SCENE_COLLISION", level.name, "Menu, apartment and crime must be distinct scenes.");
            if (level.IntroVideo == null || level.OutroVideo == null)
                report.Warning("VIDEO_MISSING", level.name, "Missing intro/outro clip; the game will display a fallback.");
            ValidateCaseScenes(level, report);
            return report;
        }

        private static void ValidateCaseScenes(LevelDefinition level, LevelValidationReport report)
        {
            VisitScene(level.ApartmentScenePath, report, scene => ValidateApartment(scene, level, report));
            VisitScene(level.CrimeScenePath, report, scene =>
            {
                ValidateCrime(scene, report);
                var placed = LevelContentValidation.ValidateWorld(level, Find<ClueInteractable>(scene),
                    Find<ItemPickup>(scene), Find<DoorInteractable>(scene), Find<ExitInteractable>(scene), report);
                LevelContentValidation.ValidateNarrative(level, placed, report);
            });
        }

        private static void ValidateApartment(Scene scene, LevelDefinition level, LevelValidationReport report)
        {
            CheckPresentation(scene, report, 1);
            var director = Single<LevelDirector>(scene, report);
            if (director == null) return;
            if (Reference<LevelDefinition>(director, "level", report) != level)
                report.Error("DIRECTOR_LEVEL", Place(director), "Assign the LevelDefinition registered in MainMenu.");
            using (var data = new SerializedObject(director))
                if (data.FindProperty("menuScenePath").stringValue != MenuPath)
                    report.Error("DIRECTOR_MENU", Place(director), "Set Menu Scene Path to " + MenuPath);
            var content = Reference<GameObject>(director, "apartmentContent", report);
            ValidateServices(director, report, content);
            var dialogue = Reference<DialogueRunner>(director, "dialogue", report);
            var cine = Reference<CinematicPresentation>(director, "cinematics", report);
            if (dialogue != null)
            {
                if (!dialogue.IsConfigured)
                    report.Error("DIALOGUE_WIRING", Place(dialogue), "DialogueRunner is not configured.");
                CheckResident(Reference<DialogueView>(dialogue, "view", report), content, report);
                CheckResident(Reference<AudioSource>(dialogue, "voiceSource", report), content, report);
            }
            if (cine != null && (!cine.IsConfigured || !cine.IsBoundTo(content)))
                report.Error("CINEMATIC_WIRING", Place(cine), "Video player must be resident; camera, both poses and tablet must be inside apartment content.");
            if (content != null)
            {
                if (content.scene != scene || !content.activeInHierarchy || director.transform.IsChildOf(content.transform))
                    report.Error("APARTMENT_CONTENT", Place(director), "Apartment content must be active, in this scene and separate from the director.");
                foreach (var listener in Find<AudioListener>(scene).Where(value => value.enabled && value.gameObject.activeInHierarchy))
                    if (!listener.transform.IsChildOf(content.transform))
                        report.Error("APARTMENT_LISTENER", Place(listener), "Put the active listener inside apartment content.");
                foreach (var camera in Find<Camera>(scene).Where(value => value.enabled && value.gameObject.activeInHierarchy))
                    if (!camera.transform.IsChildOf(content.transform) || (cine != null && cine.ApartmentCamera != camera))
                        report.Error("APARTMENT_CAMERA", Place(camera), "Active camera must be the assigned cinematic camera inside apartment content.");
            }
            CheckResident(dialogue, content, report);
            CheckResident(cine, content, report);
            var view = Single<CinematicControlsView>(scene, report);
            if (view != null && Reference<LevelDirector>(view, "director", report) != director)
                report.Error("LEVEL_VIEW", Place(view), "Assign this apartment's director.");
            CheckResident(view, content, report);
        }

        private static void ValidateCrime(Scene scene, LevelValidationReport report)
        {
            CheckPresentation(scene, report, 0);
            var root = Single<CrimeSceneRoot>(scene, report);
            if (root == null) return;
            if (root.transform.parent != null)
                report.Error("CRIME_ROOT", Place(root), "CrimeSceneRoot must be on a root GameObject.");
            var player = Reference<FirstPersonController>(root, "player", report);
            var interactor = Reference<PlayerInteractor>(root, "interactor", report);
            Reference<InvestigationHud>(root, "hud", report);
            Reference<InspectionPresenter>(root, "inspection", report);
            if (player != null && (player.ViewCamera == null || !player.ViewCamera.transform.IsChildOf(player.transform)))
                report.Error("PLAYER_CAMERA", Place(player), "FPS controller needs an assigned child camera.");
            if (interactor != null && (interactor.ViewCamera == null || (player != null && interactor.ViewCamera != player.ViewCamera)))
                report.Error("INTERACTOR_CAMERA", Place(interactor), "Use the same camera as the FPS controller.");
            if (player != null && player.ViewCamera != null && (!player.ViewCamera.enabled || !player.ViewCamera.gameObject.activeInHierarchy))
                report.Error("PLAYER_CAMERA_DISABLED", Place(player), "Enable the assigned gameplay camera.");
            int mask = ~0;
            if (interactor != null)
            {
                using var data = new SerializedObject(interactor);
                mask = data.FindProperty("interactionMask").intValue;
            }
            foreach (var target in Find<Interactable>(scene))
                if (!target.GetComponentsInChildren<Collider>(true).Any(collider => !collider.isTrigger &&
                    collider.GetComponentInParent<Interactable>(true) == target &&
                    (mask & (1 << collider.gameObject.layer)) != 0))
                    report.Error("INTERACTION_COLLIDER", Place(target), "Add a non-trigger collider on a layer included in the interaction mask.");
        }

        private static void ValidateServices(Component owner, LevelValidationReport report, GameObject content = null)
        {
            var input = Reference<InputModeRouter>(owner, "input", report);
            var fade = Reference<FadeOverlay>(owner, "fade", report);
            if (fade != null)
            {
                if (!fade.IsConfigured)
                    report.Error("FADE_WIRING", Place(fade), "Assign the fade CanvasGroup.");
                CheckResident(Reference<CanvasGroup>(fade, "group", report), content, report);
            }
            CheckResident(input, content, report);
            CheckResident(fade, content, report);
            if (input == null) return;
            var controls = Reference<InputActionAsset>(input, "controls", report);
            var module = Reference<InputSystemUIInputModule>(input, "uiModule", report, requireActive: false);
            CheckResident(module, content, report, requireEnabled: false);
            if (module != null && (module.GetComponent<EventSystem>() == null || !module.gameObject.activeInHierarchy))
                report.Error("INPUT_UI_MODULE", Place(module), "UI module must be on an active EventSystem object.");
            if (controls == null) return;
            var required = new Dictionary<string, string[]>
            {
                ["Exploration"] = new[] { "Move", "Look", "Interact", "Pause" },
                ["Dialogue"] = new[] { "Advance", "Cancel" },
                ["Cinematic"] = new[] { "Skip" },
                ["Inspection"] = new[] { "Rotate", "RotateHold", "Advance", "Close" },
                ["UI"] = new[] { "Point", "Click", "Navigate", "Submit", "ScrollWheel" }
            };
            foreach (var pair in required)
            {
                var map = controls.FindActionMap(pair.Key);
                if (map == null)
                    report.Error("INPUT_MAP", controls.name, "Missing action map: " + pair.Key);
                else foreach (var action in pair.Value)
                    if (map.FindAction(action) == null)
                        report.Error("INPUT_ACTION", controls.name, "Missing action: " + pair.Key + "/" + action);
            }
        }

        private static void CheckResident(Component component, GameObject content, LevelValidationReport report, bool requireEnabled = true)
        {
            if (component == null) return;
            if (content != null && component.transform.IsChildOf(content.transform))
                report.Error("RESIDENT_SERVICE", Place(component), "Must remain resident when apartment content is hidden.");
            if (!component.gameObject.activeInHierarchy || (requireEnabled && component is Behaviour behaviour && !behaviour.enabled))
                report.Error("SERVICE_INACTIVE", Place(component), "Enable this service.");
        }

        private static void CheckPresentation(Scene scene, LevelValidationReport report, int expectedEventSystems)
        {
            Count<Camera>(scene, report, 1);
            Count<AudioListener>(scene, report, 1);
            Count<EventSystem>(scene, report, expectedEventSystems);
        }

        private static void Count<T>(Scene scene, LevelValidationReport report, int expected) where T : Behaviour
        {
            int actual = Find<T>(scene).Count(value => value.enabled && value.gameObject.activeInHierarchy);
            if (actual != expected)
                report.Error("PRESENTATION_COUNT", scene.path, $"Expected {expected} active {typeof(T).Name}, found {actual}.");
        }

        private static T Single<T>(Scene scene, LevelValidationReport report) where T : Behaviour
        {
            var values = Find<T>(scene);
            if (values.Length != 1 || !values[0].enabled || !values[0].gameObject.activeInHierarchy)
            {
                report.Error("SCENE_COMPONENT", scene.path, $"Expected exactly one active {typeof(T).Name}, found {values.Length} total.");
                return null;
            }
            return values[0];
        }

        private static T[] Find<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static T Reference<T>(Component owner, string field, LevelValidationReport report, bool requireActive = true) where T : Object
        {
            using var data = new SerializedObject(owner);
            var result = data.FindProperty(field)?.objectReferenceValue as T;
            if (result == null)
                report.Error("REFERENCE_MISSING", Place(owner), "Assign " + field + ".");
            else if (result is Component component &&
                (component.gameObject.scene != owner.gameObject.scene ||
                 (requireActive && (!component.gameObject.activeInHierarchy ||
                 (component is Behaviour behaviour && !behaviour.enabled)))))
                report.Error("REFERENCE_INACTIVE", Place(owner), field + " must reference an active component in this scene.");
            return result;
        }

        private static string Place(Component component) => component.gameObject.scene.path + " / " +
            string.Join("/", Ancestors(component.transform).Reverse()) + " (" + component.GetType().Name + ")";

        private static IEnumerable<string> Ancestors(Transform transform)
        {
            for (var current = transform; current != null; current = current.parent)
                yield return current.name;
        }

        private static void VisitScene(string path, LevelValidationReport report, Action<Scene> inspect)
        {
            if (string.IsNullOrWhiteSpace(path) || AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                report.Error("SCENE_MISSING", path ?? "(null)", "Scene asset not found.");
                return;
            }
            Scene scene = default;
            try
            {
                scene = EditorSceneManager.OpenPreviewScene(path);
                foreach (var transform in Find<Transform>(scene))
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) > 0)
                        report.Error("MISSING_SCRIPT", Place(transform), "Remove or restore missing MonoBehaviour scripts.");
                inspect(scene);
            }
            catch (Exception exception)
            {
                report.Error("SCENE_READ", path, exception.GetType().Name + ": " + exception.Message);
            }
            finally
            {
                if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
