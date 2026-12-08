using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace InvestigationGame.Tests
{
    // Test-owned runtime fixtures: no production LevelDefinition, videos, dialogue,
    // scene paths, clue names, prop positions or Build Profile entries are required.
    public sealed class RuntimeComponentTests
    {
        private readonly List<Object> owned = new();

        private T Track<T>(T value) where T : Object
        {
            owned.Add(value);
            return value;
        }

        private T Asset<T>() where T : ScriptableObject => Track(ScriptableObject.CreateInstance<T>());
        private GameObject Root(string name) => Track(new GameObject(name));
        private static void Set(object target, string field, object value)
        {
            var info = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(info, Is.Not.Null, field);
            info.SetValue(target, value);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            // Disable behaviours before destroying their dependencies, then allow deferred
            // Unity destruction (including inspection previews and input clones) to finish.
            foreach (var value in owned)
                if (value is GameObject go && go != null) go.SetActive(false);
            for (int i = owned.Count - 1; i >= 0; i--)
                if (owned[i] != null) Object.Destroy(owned[i]);
            owned.Clear();
            yield return null;
        }

        private InputModeRouter CreateInput()
        {
            var controls = Asset<InputActionAsset>();
            void Map(string name, params string[] actions)
            {
                var map = new InputActionMap(name);
                controls.AddActionMap(map);
                foreach (string action in actions) map.AddAction(action, InputActionType.Button);
            }
            Map("Exploration", "Move", "Look", "Interact", "Pause");
            Map("Dialogue", "Advance", "Cancel");
            Map("Cinematic", "Skip");
            Map("Inspection", "Rotate", "RotateHold", "Advance", "Close");
            var ui = new InputActionMap("UI");
            controls.AddActionMap(ui);
            ui.AddAction("Point", InputActionType.PassThrough).expectedControlType = "Vector2";
            ui.AddAction("Click", InputActionType.PassThrough).expectedControlType = "Button";
            ui.AddAction("Navigate", InputActionType.Value).expectedControlType = "Vector2";
            ui.AddAction("Submit", InputActionType.Button);
            ui.AddAction("ScrollWheel", InputActionType.PassThrough).expectedControlType = "Vector2";
            var root = Root("Test input");
            root.SetActive(false);
            root.AddComponent<EventSystem>();
            var module = root.AddComponent<InputSystemUIInputModule>();
            module.enabled = false;
            var router = root.AddComponent<InputModeRouter>();
            Set(router, "controls", controls);
            Set(router, "uiModule", module);
            root.SetActive(true);
            router.Initialize();
            return router;
        }

        private DialogueRunner CreateDialogue(InputModeRouter input, out AudioSource voice)
        {
            var root = Root("Test dialogue");
            voice = root.AddComponent<AudioSource>();
            var view = root.AddComponent<DialogueView>();
            var runner = root.AddComponent<DialogueRunner>();
            Set(runner, "view", view);
            Set(runner, "voiceSource", voice);
            runner.Initialize(input);
            return runner;
        }

        [UnityTest]
        public IEnumerator PickupUnlocksDoorAndDisableCompletesCommittedOpening()
        {
            var session = new LevelSession(Asset<LevelDefinition>());
            var item = Asset<ItemDefinition>();
            var door = Root("Test door").AddComponent<DoorInteractable>();
            Set(door, "requiredItem", item);
            var pickup = Root("Test pickup").AddComponent<ItemPickup>();
            Set(pickup, "item", item);
            var context = new InteractionContext(session, (_, __) => false, () => false, _ => {});
            Assert.That(door.TryInteract(context), Is.False);
            Assert.That(pickup.TryInteract(context), Is.True);
            Assert.That(session.HasItem(item), Is.True);
            Assert.That(pickup.gameObject.activeSelf, Is.False);
            Assert.That(door.TryInteract(context), Is.True);
            Assert.That(door.IsOpening, Is.True);
            Assert.That(door.TryInteract(context), Is.False);
            door.gameObject.SetActive(false);
            Assert.That(door.IsOpening, Is.False);
            Assert.That(door.IsOpen, Is.True);
            door.gameObject.SetActive(true);
            yield return null;
            Assert.That(door.IsOpen, Is.True);
            Assert.That(session.HasItem(item), Is.True);
            Assert.That(Quaternion.Angle(door.transform.localRotation, Quaternion.Euler(0, -90, 0)), Is.LessThan(.1f));
        }

        [UnityTest]
        public IEnumerator ExitRequiresDistinctQualifyingEvidence()
        {
            var definition = Asset<LevelDefinition>();
            Set(definition, "minimumClues", 2);
            var session = new LevelSession(definition);
            var decoy = Asset<ClueDefinition>();
            Set(decoy, "countsTowardExit", false);
            var first = Asset<ClueDefinition>();
            var second = Asset<ClueDefinition>();
            int departures = 0;
            var context = new InteractionContext(session, (_, __) => false, () => { departures++; return true; }, _ => {});
            var exit = Root("Test exit").AddComponent<ExitInteractable>();
            Assert.That(exit.TryInteract(context), Is.False);
            session.DiscoverClue(decoy);
            session.DiscoverClue(first);
            session.DiscoverClue(first);
            Assert.That(exit.TryInteract(context), Is.False);
            session.DiscoverClue(second);
            Assert.That(exit.TryInteract(context), Is.True);
            Assert.That(departures, Is.EqualTo(1));
            yield return null;
        }

        [UnityTest]
        public IEnumerator MissingVideoIsSafeAndCanBeStopped()
        {
            var root = Root("Test video");
            var player = root.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            var voice = root.AddComponent<AudioSource>();
            var playback = root.AddComponent<VideoPlayback>();
            Set(playback, "player", player);
            Set(playback, "audioSource", voice);
            playback.Begin(null);
            Assert.That(playback.State, Is.EqualTo(VideoPlaybackState.Unavailable));
            Assert.That(playback.DecoderActive, Is.False);
            yield return null;
            Assert.That(playback.State, Is.EqualTo(VideoPlaybackState.Unavailable));
            playback.Stop();
            Assert.That(playback.State, Is.EqualTo(VideoPlaybackState.Idle));
            Assert.That(playback.DecoderActive, Is.False);
            Assert.That(playback.HasFrame, Is.False);
        }

        [UnityTest]
        public IEnumerator VoiceClipClearsOnAdvanceAndCancel()
        {
            var input = CreateInput();
            var runner = CreateDialogue(input, out var voice);
            var session = new LevelSession(Asset<LevelDefinition>());
            var voiced = Asset<DialogueNode>();
            var unvoiced = Asset<DialogueNode>();
            var clip = Track(AudioClip.Create("Test tone (silent)", 22050, 1, 22050, false));
            Set(voiced, "voice", clip);
            Set(voiced, "next", unvoiced);
            int completions = 0;
            Action completed = () => completions++;
            Assert.That(runner.TryStart(voiced, session, "", "", completed, allowCancel: true), Is.True);
            Assert.That(voice.clip, Is.SameAs(clip));
            Assert.That(runner.TryAdvance(), Is.False);
            Assert.That(runner.TryStart(voiced, session, "", "", completed), Is.False);
            yield return null;
            Assert.That(runner.TryAdvance(), Is.True);
            Assert.That(runner.Current, Is.SameAs(unvoiced));
            Assert.That(voice.clip, Is.Null);
            Assert.That(voice.isPlaying, Is.False);
            yield return null;
            Assert.That(runner.TryAdvance(), Is.True);
            Assert.That(completions, Is.EqualTo(1));
            Assert.That(runner.TryStart(voiced, session, "", "", completed, allowCancel: true), Is.True);
            yield return null;
            Assert.That(runner.TryCancel(), Is.True);
            Assert.That(completions, Is.EqualTo(2));
            Assert.That(voice.clip, Is.Null);
            Assert.That(voice.isPlaying, Is.False);
            Assert.That(runner.IsRunning, Is.False);
        }

        [UnityTest]
        public IEnumerator AutomaticDialogueWithoutVoiceFinishes()
        {
            var input = CreateInput();
            var runner = CreateDialogue(input, out _);
            var session = new LevelSession(Asset<LevelDefinition>());
            var node = Asset<DialogueNode>();
            Set(node, "advanceMode", DialogueAdvanceMode.AfterVoice);
            Set(node, "noVoiceDelay", .1f);
            int completed = 0;
            Assert.That(runner.TryStart(node, session, "", "", () => completed++), Is.True);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (runner.IsRunning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(runner.IsRunning, Is.False);
            Assert.That(completed, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator InspectionFallbackAndRenderOnlyProxyRestoreWorld()
        {
            var input = CreateInput();
            input.SetMode(InputMode.Inspection, false, true);
            var camera = Root("Test camera").AddComponent<Camera>();
            camera.transform.position = new Vector3(1000, 1000, 1000);
            camera.enabled = false;
            float near = camera.nearClipPlane;
            var presenter = Root("Test inspection").AddComponent<InspectionPresenter>();
            presenter.Initialize(camera, input);
            var model = Root("Test clue");
            model.transform.position = camera.transform.position + Vector3.forward * 5;
            var clue = model.AddComponent<ClueInteractable>();
            Assert.That(presenter.TryOpen(clue), Is.False, "An empty model falls back to dialogue.");
            Assert.That(camera.nearClipPlane, Is.EqualTo(near));
            var first = GameObject.CreatePrimitive(PrimitiveType.Cube);
            first.transform.SetParent(model.transform, false);
            var second = GameObject.CreatePrimitive(PrimitiveType.Cube);
            second.transform.SetParent(model.transform, false);
            second.transform.localPosition = Vector3.right;
            second.AddComponent<Rigidbody>().isKinematic = true;
            Physics.SyncTransforms();
            Assert.That(presenter.TryOpen(clue), Is.True);
            var proxy = presenter.PreviewRoot;
            Assert.That(proxy.GetComponentsInChildren<MeshRenderer>(true).Length, Is.EqualTo(2));
            Assert.That(proxy.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(proxy.GetComponentsInChildren<Rigidbody>(true), Is.Empty);
            Assert.That(proxy.GetComponentsInChildren<MonoBehaviour>(true), Is.Empty);
            Assert.That(first.GetComponent<MeshRenderer>().enabled, Is.False);
            Assert.That(presenter.TryRotate(new Vector2(110, 75)), Is.True);
            Assert.That(presenter.TryRotate(new Vector2(float.NaN, 0)), Is.False);
            presenter.gameObject.SetActive(false);
            Assert.That(presenter.IsActive, Is.False);
            Assert.That(first.GetComponent<MeshRenderer>().enabled, Is.True);
            Assert.That(camera.nearClipPlane, Is.EqualTo(near));
            Assert.That(proxy.gameObject.activeSelf, Is.False);
            yield return null;
            Assert.That(proxy == null, Is.True);
        }
    }
}
