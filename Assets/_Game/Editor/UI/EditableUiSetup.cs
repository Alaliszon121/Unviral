using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static InvestigationGame.Editor.UiAuthoringPrimitives;

namespace InvestigationGame.Editor
{
    /// <summary>Creates real prefab assets once. Never regenerates existing designer work.</summary>
    public static class EditableUiSetup
    {
        public const string Folder = "Assets/_Game/Resources/GameUI";
        public static readonly string[] PrefabNames =
        {
            "SharedButton", "InventoryRow", "MainMenu", "Dialogue", "InvestigationHUD",
            "CinematicControls", "CinematicOverlay", "TeacherClueBanner"
        };

        public static bool HasMissing()
        {
            foreach (var name in PrefabNames)
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PathFor(name)) == null) return true;
            return false;
        }

        public static string PathFor(string name) => Folder + "/" + name + ".prefab";

        [MenuItem("Tools/UNVIRAL/Maintenance/Restore Missing UI Prefabs", true, 100)]
        private static bool CanRestore() => !EditorApplication.isPlayingOrWillChangePlaymode &&
            PrefabStageUtility.GetCurrentPrefabStage() == null && !EditorApplication.isCompiling &&
            !EditorApplication.isUpdating && HasMissing();

        [MenuItem("Tools/UNVIRAL/Maintenance/Restore Missing UI Prefabs", false, 100)]
        public static void CreateMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Exit Play Mode and Prefab Mode first.");
            if (!HasMissing()) { ValidateAssets(); return; }
            EnsureFolder("Assets/_Game", "Resources");
            EnsureFolder("Assets/_Game/Resources", "GameUI");

            // Use the saved, empty internal staging scene.
            // No authored game scenes are opened or saved.
            string staging = ScenarioPaths.TemplatesRoot + "/PrefabStaging.unity";
            if (SceneManager.GetSceneByPath(staging).IsValid())
                throw new InvalidOperationException("Close the internal PrefabStaging scene first.");
            using var scope = new ScenarioSceneScope(staging);
            if (scope.Scene.rootCount != 0 || !SceneManager.SetActiveScene(scope.Scene))
                throw new InvalidOperationException("Prefab staging must be empty and active.");

            SaveMissing("SharedButton", BuildSharedButton);
            SaveMissing("InventoryRow", BuildInventoryRow);
            SaveMissing("MainMenu", BuildMainMenu);
            SaveMissing("Dialogue", BuildDialogue);
            SaveMissing("InvestigationHUD", BuildHud);
            SaveMissing("CinematicControls", BuildControls);
            SaveMissing("CinematicOverlay", BuildOverlay);
            SaveMissing("TeacherClueBanner", BuildTeacherBanner);
            ValidateAssets();
            Debug.Log("Editable UI ready: " + Folder + ". Existing prefabs were preserved.");
        }

        [MenuItem("Tools/UNVIRAL/Validation/Validate UI Prefabs")]
        public static void ValidateFromMenu()
        {
            ValidateAssets();
            Debug.Log("All shared UI prefab bindings are valid.");
        }

        public static void ValidateAssets()
        {
            UiLayout Load(string name)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PathFor(name));
                var layout = asset != null ? asset.GetComponent<UiLayout>() : null;
                if (layout == null) throw new InvalidOperationException("Missing UI layout: " + PathFor(name));
                return layout;
            }
            void ButtonBindings(UiLayout row)
            {
                row.Get<Button>("button"); row.Get<Text>("label");
            }
            void ItemBindings(UiLayout row)
            {
                row.Get<Image>("icon"); row.Get<Text>("label");
            }
            void Messages(UiLayout layout, params string[] keys)
            {
                foreach (var key in keys) layout.Message(key);
            }

            ButtonBindings(Load("SharedButton"));
            ItemBindings(Load("InventoryRow"));

            var menu = Load("MainMenu");
            menu.Get<Text>("status"); menu.Get<RectTransform>("cases"); menu.Get<Button>("quit");
            menu.Get<Toggle>("teacherMode");
            ButtonBindings(menu.Get<UiLayout>("caseTemplate"));
            Messages(menu, "missingMenu", "loading", "ready");

            var banner = Load("TeacherClueBanner");
            banner.Get<Text>("hint");
            var bannerCanvas = banner.GetComponent<Canvas>();
            if (bannerCanvas == null || bannerCanvas.renderMode != RenderMode.WorldSpace)
                throw new InvalidOperationException("TeacherClueBanner needs a world-space Canvas.");

            var dialogue = Load("Dialogue");
            dialogue.Get<Text>("speaker"); dialogue.Get<Text>("line"); dialogue.Get<Text>("hint");
            dialogue.Get<RectTransform>("choices"); dialogue.Get<Button>("continue"); dialogue.Get<Button>("close");
            ButtonBindings(dialogue.Get<UiLayout>("choiceTemplate"));
            Messages(dialogue, "narration", "auto", "advance", "choose", "inspectionSuffix");

            var hud = Load("InvestigationHUD");
            hud.Get<Text>("evidence"); hud.Get<Text>("prompt"); hud.Get<Text>("feedback");
            hud.Get<GameObject>("crosshair"); hud.Get<GameObject>("inspectionHint"); hud.Get<GameObject>("pause");
            hud.Get<RectTransform>("inventory"); hud.Get<Button>("resume"); hud.Get<Button>("abort");
            ItemBindings(hud.Get<UiLayout>("itemTemplate"));
            Messages(hud, "evidence", "exitReady", "exitLocked", "close", "pause", "prompt");

            var controls = Load("CinematicControls");
            controls.Get<GameObject>("panel"); controls.Get<Text>("status"); controls.Get<Button>("advance");
            controls.Get<Text>("advanceLabel"); controls.Get<Button>("abort");
            Messages(controls, "error", "missing", "loading", "playing", "enter", "friend", "skip");

            var overlay = Load("CinematicOverlay");
            overlay.Get<CanvasGroup>("overlay"); overlay.Get<RawImage>("movie"); overlay.Get<Text>("status");
            Messages(overlay, "preparing", "missing");
            foreach (var name in new[] { "MainMenu", "Dialogue", "InvestigationHUD", "CinematicControls", "CinematicOverlay" })
                if (Load(name).GetComponent<Canvas>() == null)
                    throw new InvalidOperationException(name + " needs a Canvas on its root.");
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }

        private static void SaveMissing(string name, Func<UiLayout> build)
        {
            string path = PathFor(name);
            if (AssetDatabase.LoadMainAssetAtPath(path) != null || File.Exists(path))
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path)?.GetComponent<UiLayout>() == null)
                    throw new InvalidOperationException("Existing asset is not an editable UI layout: " + path);
                return;
            }
            var layout = build();
            layout.name = name;
            if (PrefabUtility.SaveAsPrefabAsset(layout.gameObject, path) == null)
                throw new InvalidOperationException("Could not save " + path);
            Object.DestroyImmediate(layout.gameObject);
        }

        private static UiLayout Bind(GameObject root, params (string key, Object target)[] slots)
        {
            var layout = root.AddComponent<UiLayout>();
            layout.slots = Array.ConvertAll(slots, s => new UiLayout.Slot { key = s.key, target = s.target });
            return layout;
        }

        private static UiLayout Copy(UiLayout layout, params (string key, string value)[] messages)
        {
            layout.messages = Array.ConvertAll(messages, m => new UiLayout.Copy { key = m.key, value = m.value });
            return layout;
        }

        private static RectTransform Screen(string name, int order, bool raycasts = true)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            if (raycasts) root.AddComponent<GraphicRaycaster>();
            return (RectTransform)root.transform;
        }

        private static RectTransform Rect(Transform parent, string name)
        {
            var root = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)root.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Anchor(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static RectTransform Stack(Transform parent, string name, bool background = false)
        {
            var rect = Rect(parent, name);
            if (background)
            {
                var image = rect.gameObject.AddComponent<Image>();
                image.color = new Color(.055f, .075f, .11f, .94f);
                image.raycastTarget = false;
            }
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = background ? new RectOffset(20, 20, 20, 20) : new RectOffset();
            layout.spacing = 10;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return rect;
        }

        private static RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, float width)
        {
            var rect = Stack(parent, name, true);
            Anchor(rect, anchor, pivot, pos, new Vector2(width, 0));
            rect.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rect;
        }

        private static Text AnchoredLabel(Transform parent, string name, string sample, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size, int fontSize, TextAnchor alignment)
        {
            var text = Label(parent, name, sample, fontSize);
            text.alignment = alignment;
            Anchor(text.rectTransform, anchor, pivot, position, size);
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, .95f);
            outline.effectDistance = new Vector2(1.4f, -1.4f);
            return text;
        }

        private static UiLayout BuildSharedButton()
        {
            // Build under a temporary root, detach the actual reusable button before saving.
            var temporary = new GameObject("Button staging");
            var button = Button(temporary.transform, "Button label", null);
            button.transform.SetParent(null, false);
            Object.DestroyImmediate(temporary);
            var rect = (RectTransform)button.transform;
            rect.sizeDelta = new Vector2(360, 46);
            return Bind(button.gameObject, ("button", button), ("label", button.GetComponentInChildren<Text>()));
        }

        private static UiLayout Nested(string name, Transform parent)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PathFor(name));
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            if (obj == null) throw new InvalidOperationException("Could not instantiate " + name);
            return obj.GetComponent<UiLayout>();
        }

        private static UiLayout MakeButton(Transform parent, string name, string label)
        {
            var ui = Nested("SharedButton", parent);
            ui.name = name;
            PrefabUtility.RecordPrefabInstancePropertyModifications(ui.gameObject);
            ui.Get<Text>("label").text = label;
            // The label is a local override; shared colors, font, and graphics stay inherited.
            PrefabUtility.RecordPrefabInstancePropertyModifications(ui.Get<Text>("label"));
            return ui;
        }

        private static UiLayout BuildMainMenu()
        {
            var canvas = Screen("MainMenu", 0);
            var backdrop = Rect(canvas, "Background");
            Stretch(backdrop);
            var background = backdrop.gameObject.AddComponent<Image>();
            background.color = new Color(.035f, .05f, .075f);
            background.raycastTarget = false;
            var panel = Panel(canvas, "Menu panel", Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, 550);
            Label(panel, "Title", "UNVIRAL", 36);
            Label(panel, "Subtitle", "Investigate the story. Decide what to share.", 20);
            var teacherToggle = BuildTeacherToggle(panel);
            var list = Stack(panel, "Case list");
            var row = MakeButton(list, "Case button example", "Example case");
            var quit = MakeButton(panel, "Quit", "Quit game");
            var status = Label(panel, "Status", "Choose a case.", 17);
            return Copy(Bind(canvas.gameObject, ("status", status), ("cases", list), ("caseTemplate", row),
                ("quit", quit.Get<Button>("button")), ("teacherMode", teacherToggle)),
                ("missingMenu", "Missing LevelMenuController reference."), ("loading", "Loading..."), ("ready", "Choose a case."));
        }

        private static Toggle BuildTeacherToggle(Transform parent)
        {
            var root = Rect(parent, "Teacher mode");
            root.gameObject.AddComponent<LayoutElement>().minHeight = 46;
            var background = root.gameObject.AddComponent<Image>();
            background.color = new Color(.12f, .14f, .17f);
            var box = Rect(root, "Checkbox");
            Anchor(box, new Vector2(0, .5f), Vector2.one * .5f, new Vector2(30, 0), new Vector2(30, 30));
            var square = box.gameObject.AddComponent<Image>();
            square.color = new Color(.65f, .69f, .74f);
            square.raycastTarget = false;
            var check = Rect(box, "Checkmark");
            Anchor(check, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, Vector2.one * 20);
            var mark = check.gameObject.AddComponent<Image>();
            mark.color = new Color(.12f, .72f, .44f);
            mark.raycastTarget = false;
            var label = Label(root, "Label", "Tryb nauczyciela", 24);
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(56, 2);
            label.rectTransform.offsetMax = new Vector2(-10, -2);
            var toggle = root.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = square;
            toggle.graphic = mark;
            toggle.SetIsOnWithoutNotify(false);
            return toggle;
        }

        private static UiLayout BuildTeacherBanner()
        {
            var root = new GameObject("TeacherClueBanner", typeof(RectTransform), typeof(Canvas));
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(300, 90);
            rect.pivot = new Vector2(.5f, 0);
            rect.localScale = Vector3.one * .003f;
            root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var bg = root.AddComponent<Image>();
            bg.color = new Color(.045f, .06f, .085f, .9f);
            bg.raycastTarget = false;
            var label = Label(rect, "Hint text", "Clue hint", 24);
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Game/Fonts/Mouse_Memoirs/MouseMemoirs-Regular.ttf");
            if (font != null) label.font = font;
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(10, 6);
            label.rectTransform.offsetMax = new Vector2(-10, -6);
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = 24;
            return Bind(root, ("hint", label));
        }

        private static UiLayout BuildDialogue()
        {
            var canvas = Screen("Dialogue", 30);
            var panel = Panel(canvas, "Dialogue panel", new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 30), 820);
            var avatarRect = Rect(panel, "Avatar");
            Anchor(avatarRect, new Vector2(.5f, 1), new Vector2(.5f, 0), new Vector2(0, 8), new Vector2(160, 160));
            avatarRect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var avatar = avatarRect.gameObject.AddComponent<Image>();
            avatar.preserveAspect = true;
            avatar.raycastTarget = false;
            var speaker = Label(panel, "Speaker", "Friend", 25);
            speaker.color = new Color(.49f, .84f, .94f);
            var line = Label(panel, "Dialogue text", "What did you discover?", 23);
            var hint = Label(panel, "Controls hint", "Choose a response", 16);
            hint.color = new Color(.75f, .8f, .85f);
            var choices = Stack(panel, "Choices");
            var choice = MakeButton(choices, "Choice example", "The video left out important context.");
            var next = MakeButton(panel, "Continue", "Continue");
            var close = MakeButton(panel, "Close inspection", "Close inspection");
            return Copy(Bind(canvas.gameObject, ("speaker", speaker), ("avatar", avatar), ("line", line), ("hint", hint), ("choices", choices),
                ("choiceTemplate", choice), ("continue", next.Get<Button>("button")), ("close", close.Get<Button>("button"))),
                ("narration", "Narration"), ("auto", "Automatically continues after voice-over · Space to skip"),
                ("advance", "Space or Continue"), ("choose", "Choose a response"), ("inspectionSuffix", " · Q / Esc to close"));
        }

        private static UiLayout BuildInventoryRow()
        {
            var row = new GameObject("InventoryRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            ((RectTransform)row.transform).sizeDelta = new Vector2(220, 38);
            row.GetComponent<LayoutElement>().minHeight = 38;
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 9;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var icon = Rect(row.transform, "Icon").gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var size = icon.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = size.preferredHeight = 38;
            var label = Label(row.transform, "Item name", "Example key", 17);
            label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            return Bind(row, ("label", label), ("icon", icon));
        }

        private static UiLayout BuildHud()
        {
            var canvas = Screen("InvestigationHUD", 10);
            var evidence = AnchoredLabel(canvas, "Evidence", "Evidence: 0/3\nFind clues to unlock the exit\nESC — pause",
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -24), new Vector2(420, 80), 21, TextAnchor.UpperLeft);
            var cross = AnchoredLabel(canvas, "Crosshair", "+", Vector2.one * .5f, Vector2.one * .5f,
                Vector2.zero, new Vector2(32, 32), 25, TextAnchor.MiddleCenter);
            var prompt = AnchoredLabel(canvas, "Interaction prompt", "[E] Inspect clue", Vector2.one * .5f, Vector2.one * .5f,
                new Vector2(0, -52), new Vector2(540, 44), 21, TextAnchor.MiddleCenter);
            var feedback = AnchoredLabel(canvas, "Feedback", "Collected: key", new Vector2(.5f, 0), new Vector2(.5f, 0),
                new Vector2(0, 100), new Vector2(750, 48), 21, TextAnchor.MiddleCenter);
            var inspection = AnchoredLabel(canvas, "Inspection controls", "HOLD RIGHT MOUSE BUTTON · DRAG TO ROTATE",
                new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -22), new Vector2(540, 44), 22, TextAnchor.MiddleCenter);
            inspection.gameObject.SetActive(false);
            var inventory = Panel(canvas, "Inventory", Vector2.one, Vector2.one, new Vector2(-24, -24), 245);
            Label(inventory, "Heading", "ITEMS", 18);
            var list = Stack(inventory, "Item list");
            var row = Nested("InventoryRow", list);
            var pause = Panel(canvas, "Pause", Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, 360);
            Label(pause, "Heading", "INVESTIGATION PAUSED", 24);
            var resume = MakeButton(pause, "Resume", "Resume");
            var abort = MakeButton(pause, "Abort", "Abort to menu");
            pause.gameObject.SetActive(false);

            return Copy(Bind(canvas.gameObject, ("evidence", evidence), ("crosshair", cross.gameObject), ("prompt", prompt),
                ("feedback", feedback), ("inspectionHint", inspection.gameObject), ("inventory", list), ("itemTemplate", row),
                ("pause", pause.gameObject), ("resume", resume.Get<Button>("button")), ("abort", abort.Get<Button>("button"))),
                ("evidence", "Evidence: {count}/{minimum}"), ("exitReady", "Exit available"), ("exitLocked", "Find clues to unlock the exit"),
                ("close", "Q / ESC — close"), ("pause", "ESC — pause"), ("prompt", "[E] {prompt}"));
        }

        private static UiLayout BuildControls()
        {
            var canvas = Screen("CinematicControls", 25);
            var panel = Panel(canvas, "Cinematic controls", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 24), 350);
            var status = Label(panel, "Status", "Esc to skip", 18);
            var next = MakeButton(panel, "Advance", "Skip video");
            var abort = MakeButton(panel, "Abort", "Abort to menu");
            return Copy(Bind(canvas.gameObject, ("panel", panel.gameObject), ("status", status),
                ("advance", next.Get<Button>("button")), ("advanceLabel", next.Get<Text>("label")), ("abort", abort.Get<Button>("button"))),
                ("error", "SETUP ERROR\n{error}"), ("missing", "Video unavailable. Continue to play.\n{error}"),
                ("loading", "Loading video… · Esc aby pominąć."), ("playing", "Esc aby pominąć."),
                ("enter", "Enter crime scene"), ("friend", "Talk to friend"), ("skip", "Skip video"));
        }

        private static UiLayout BuildOverlay()
        {
            var canvas = Screen("CinematicOverlay", 20, false);
            var group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            var background = Rect(canvas, "Letterbox");
            Stretch(background);
            background.gameObject.AddComponent<Image>().color = Color.black;
            var movie = Rect(background, "Movie");
            Stretch(movie);
            var raw = movie.gameObject.AddComponent<RawImage>();
            raw.color = new Color(.05f, .08f, .12f, 1);
            raw.raycastTarget = false;
            var aspect = movie.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            aspect.aspectRatio = 16f / 9f;
            var status = Label(movie, "Fallback message", "MEDIA UNAVAILABLE", 32);
            status.alignment = TextAnchor.MiddleCenter;
            Stretch(status.rectTransform);
            return Copy(Bind(canvas.gameObject, ("overlay", group), ("movie", raw), ("status", status)),
                ("preparing", "Preparing video…"), ("missing", "MEDIA UNAVAILABLE"));
        }
    }

    internal sealed class EditableUiBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report)
        {

        }
    }
}
