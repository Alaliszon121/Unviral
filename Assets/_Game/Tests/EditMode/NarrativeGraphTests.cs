using System;
using System.Collections.Generic;
using System.Linq;
using InvestigationGame.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace InvestigationGame.Tests
{
    public sealed class NarrativeGraphTests
    {
        private readonly List<Object> _objects = new();
        private string _testFolder;

        [TearDown]
        public void Cleanup()
        {
            // Never clear the user's global Undo history or delete existing assets.
            for (int i = _objects.Count - 1; i >= 0; i--)
            {
                var value = _objects[i];
                if (value == null) continue;
                Undo.ClearUndo(value);
                if (!EditorUtility.IsPersistent(value)) Object.DestroyImmediate(value);
            }
            _objects.Clear();
            if (!string.IsNullOrEmpty(_testFolder))
            {
                AssetDatabase.DeleteAsset(_testFolder);
                _testFolder = null;
            }
        }

        [Test]
        public void ProjectionTraversesChoicesFallbackAndCyclesWithoutDuplicates()
        {
            var root = Node("root");
            var answer = Node("answer");
            var fallback = Node("fallback");
            var ignoredNext = Node("ignored");
            NarrativeGraphModel.AddChoice(root);
            Assert.That(NarrativeGraphModel.SetLink(root, 0, answer), Is.True);
            Assert.That(NarrativeGraphModel.SetLink(root, NarrativeGraphModel.Fallback, fallback), Is.True);
            Assert.That(NarrativeGraphModel.SetLink(root, NarrativeGraphModel.Next, ignoredNext), Is.True);
            NarrativeGraphModel.SetLink(answer, NarrativeGraphModel.Next, root);
            NarrativeGraphModel.SetLink(fallback, NarrativeGraphModel.Next, answer);

            Assert.That(NarrativeGraphModel.Collect(new[] { root, answer }), Is.EquivalentTo(new[]
            {
                root, answer, fallback, ignoredNext
            }));
            Assert.That(NarrativeGraphModel.Links(root).Select(link => link.Target), Is.EquivalentTo(
                new[] { ignoredNext, fallback, answer }));
        }

        [Test]
        public void DragEquivalentLinkEditUpdatesRealDialogueAndSupportsDisconnect()
        {
            var root = Node("root");
            var oldTarget = Node("old");
            var newTarget = Node("new");
            Assert.That(NarrativeGraphModel.SetLink(root, NarrativeGraphModel.Next, oldTarget), Is.True);
            Assert.That(root.Next, Is.SameAs(oldTarget));
            Assert.That(NarrativeGraphModel.SetLink(root, NarrativeGraphModel.Next, newTarget), Is.True);
            Assert.That(root.Next, Is.SameAs(newTarget));
            Assert.That(NarrativeGraphModel.SetLink(root, NarrativeGraphModel.Next, newTarget), Is.False);
            Assert.That(NarrativeGraphModel.SetLink(root, NarrativeGraphModel.Next, null), Is.True);
            Assert.That(root.Next, Is.Null);
            Assert.That(oldTarget != null && newTarget != null, Is.True);
            Assert.That(NarrativeGraphModel.SetLink(root, 99, newTarget), Is.False);
            Assert.That(NarrativeGraphModel.SetLink(root, -99, newTarget), Is.False);
        }

        [Test]
        public void AddedChoiceNeverInheritsPreviousAnswerConditionsOrIdentity()
        {
            var node = Node("question");
            var clue = Asset<ClueDefinition>();
            var target = Node("target");
            NarrativeGraphModel.AddChoice(node);
            Set(node, data =>
            {
                var first = data.FindProperty("choices").GetArrayElementAtIndex(0);
                first.FindPropertyRelative("label").stringValue = "Existing";
                first.FindPropertyRelative("next").objectReferenceValue = target;
                first.FindPropertyRelative("recordsDecision").boolValue = true;
                first.FindPropertyRelative("topicId").stringValue = "topic";
                first.FindPropertyRelative("choiceId").stringValue = "correct";
                first.FindPropertyRelative("accuracy").enumValueIndex = (int)ClaimAccuracy.Accurate;
                var required = first.FindPropertyRelative("requiredClues");
                required.arraySize = 1;
                required.GetArrayElementAtIndex(0).objectReferenceValue = clue;
            });

            Assert.That(NarrativeGraphModel.AddChoice(node), Is.True);
            var added = node.Choices[1];
            Assert.That(added.Label, Is.EqualTo("New answer"));
            Assert.That(added.Next, Is.Null);
            Assert.That(added.RequiredClues, Is.Empty);
            Assert.That(added.RecordsDecision, Is.False);
            Assert.That(added.ChoiceId, Is.Empty);
            Assert.That(added.TopicId, Is.Empty);
            Assert.That(added.Accuracy, Is.EqualTo(ClaimAccuracy.Uncertain));
            Assert.That(node.Choices[0].Next, Is.SameAs(target));
            Assert.That(node.Choices[0].RequiredClues[0], Is.SameAs(clue));
        }

        [Test]
        public void ChoiceReorderRetainsItsTargetAndRemovingChoiceDoesNotDeleteTarget()
        {
            var root = Node("question");
            var first = Node("first");
            var second = Node("second");
            NarrativeGraphModel.AddChoice(root);
            NarrativeGraphModel.AddChoice(root);
            NarrativeGraphModel.SetLink(root, 0, first);
            NarrativeGraphModel.SetLink(root, 1, second);
            Assert.That(NarrativeGraphModel.MoveChoice(root, 0, 1), Is.True);
            Assert.That(root.Choices[0].Next, Is.SameAs(second));
            Assert.That(root.Choices[1].Next, Is.SameAs(first));
            Assert.That(NarrativeGraphModel.RemoveChoice(root, 0), Is.True);
            Assert.That(root.Choices.Count, Is.EqualTo(1));
            Assert.That(root.Choices[0].Next, Is.SameAs(first));
            Assert.That(second != null, Is.True);
            Assert.That(NarrativeGraphModel.RemoveChoice(root, 3), Is.False);
        }

        [Test]
        public void AutoLayoutHandlesVariableHeightCyclesAndDetachedComponents()
        {
            var root = Node("root");
            var left = Node("left");
            var right = Node("right");
            var detached = Node("detached");
            var detachedChild = Node("child");
            NarrativeGraphModel.SetLink(root, NarrativeGraphModel.Next, left);
            NarrativeGraphModel.SetLink(root, NarrativeGraphModel.Fallback, right);
            NarrativeGraphModel.SetLink(right, NarrativeGraphModel.Next, root);
            NarrativeGraphModel.SetLink(detached, NarrativeGraphModel.Next, detachedChild);
            for (int i = 0; i < 10; i++) NarrativeGraphModel.AddChoice(left);

            var positions = NarrativeGraphModel.AutoLayout(root, new[] { detached, left });
            Assert.That(positions.Count, Is.EqualTo(5));
            Assert.That(positions[root], Is.EqualTo(Vector2.zero));
            var cards = positions.Select(pair => new Rect(pair.Value,
                new Vector2(NarrativeGraphModel.NodeWidth, NarrativeGraphModel.Height(pair.Key)))).ToArray();
            for (int i = 0; i < cards.Length; i++)
                for (int j = i + 1; j < cards.Length; j++)
                    Assert.That(cards[i].Overlaps(cards[j]), Is.False);
        }

        [Test]
        public void DisconnectedCardsStayVisibleUntilExplicitlyHidden()
        {
            var root = Node("root");
            var child = Node("child");
            var draft = Node("draft");
            var layout = Asset<NarrativeGraphLayout>();
            layout.Initialize(root);
            layout.SetPosition(draft, new Vector2(120, 340));
            NarrativeGraphModel.SetLink(root, NarrativeGraphModel.Next, child);
            Assert.That(layout.Positions().ContainsKey(child), Is.True, "External Inspector connection appears.");
            layout.RememberVisibleNodes();
            Assert.That(layout.CanForget(child), Is.False, "A reachable card must not be hidden.");
            NarrativeGraphModel.SetLink(root, NarrativeGraphModel.Next, null);
            Assert.That(layout.Positions().ContainsKey(child), Is.True);
            Assert.That(layout.Forget(child), Is.True);
            Assert.That(layout.Positions().ContainsKey(child), Is.False);
            Assert.That(child != null, Is.True);
            Assert.That(layout.Forget(root), Is.False);
            Assert.That(layout.Positions()[draft], Is.EqualTo(new Vector2(120, 340)));
        }

        [Test]
        public void LayoutSerializesAssetReferencesAndPositionsWithoutChangingDialogue()
        {
            string name = "__NarrativeGraphTest_" + Guid.NewGuid().ToString("N");
            const string parent = "Assets/_Game/Editor/NarrativeGraph";
            string guid = AssetDatabase.CreateFolder(parent, name);
            _testFolder = AssetDatabase.GUIDToAssetPath(guid);
            Assert.That(AssetDatabase.IsValidFolder(_testFolder), Is.True);
            var root = Node("root");
            var child = Node("child");
            AssetDatabase.CreateAsset(root, _testFolder + "/Root.asset");
            AssetDatabase.CreateAsset(child, _testFolder + "/Child.asset");
            NarrativeGraphModel.SetLink(root, NarrativeGraphModel.Next, child);
            AssetDatabase.SaveAssetIfDirty(root);
            var layout = Asset<NarrativeGraphLayout>();
            layout.Initialize(root);
            layout.SetPosition(child, new Vector2(173, -421));
            string path = _testFolder + "/Layout.asset";
            AssetDatabase.CreateAsset(layout, path);
            AssetDatabase.SaveAssetIfDirty(layout);

            // Force the importer to reload the saved layout and then test serialized
            // field round-trip separately. Temporary assets are scoped to this test.
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var saved = AssetDatabase.LoadAssetAtPath<NarrativeGraphLayout>(path);
            Assert.That(saved.Root, Is.SameAs(root));
            Assert.That(saved.Positions()[child], Is.EqualTo(new Vector2(173, -421)));
            var copy = Asset<NarrativeGraphLayout>();
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(saved), copy);
            Assert.That(copy.Root, Is.SameAs(root));
            Assert.That(copy.Positions()[child], Is.EqualTo(new Vector2(173, -421)));
            Assert.That(root.Next, Is.SameAs(child));
            Assert.That(child.Next, Is.Null);
        }

        [Test]
        public void PreviewUsesRealEvidenceGatesDecisionsAndEndingResolution()
        {
            var level = Asset<LevelDefinition>();
            var clue = Asset<ClueDefinition>();
            var root = Node("question");
            NarrativeGraphModel.AddChoice(root);
            NarrativeGraphModel.AddChoice(root);
            Set(root, data =>
            {
                var choices = data.FindProperty("choices");
                var truthful = choices.GetArrayElementAtIndex(0);
                truthful.FindPropertyRelative("label").stringValue = "Truth";
                truthful.FindPropertyRelative("recordsDecision").boolValue = true;
                truthful.FindPropertyRelative("topicId").stringValue = "case";
                truthful.FindPropertyRelative("choiceId").stringValue = "truth";
                truthful.FindPropertyRelative("accuracy").enumValueIndex = (int)ClaimAccuracy.Accurate;
                var evidence = truthful.FindPropertyRelative("requiredClues");
                evidence.arraySize = 1;
                evidence.GetArrayElementAtIndex(0).objectReferenceValue = clue;
                choices.GetArrayElementAtIndex(1).FindPropertyRelative("label").stringValue = "Unsure";
            });

            var accurateEnding = Asset<EndingDefinition>();
            var fallback = Asset<EndingDefinition>();
            var narration = Node("narration");
            Set(accurateEnding, data =>
            {
                data.FindProperty("narration").objectReferenceValue = narration;
                var rules = data.FindProperty("requiredDecisions");
                rules.arraySize = 1;
                var rule = rules.GetArrayElementAtIndex(0);
                rule.FindPropertyRelative("topicId").stringValue = "case";
                rule.FindPropertyRelative("choiceId").stringValue = "truth";
                rule.FindPropertyRelative("accuracy").enumValueIndex = (int)ClaimAccuracy.Accurate;
            });
            Set(level, data =>
            {
                data.FindProperty("friendConversation").objectReferenceValue = root;
                var endings = data.FindProperty("endings");
                endings.arraySize = 1;
                endings.GetArrayElementAtIndex(0).objectReferenceValue = accurateEnding;
                data.FindProperty("fallbackEnding").objectReferenceValue = fallback;
            });

            var empty = new NarrativeGraphPreview(level, root, Array.Empty<ClueDefinition>());
            Assert.That(empty.Cursor.AvailableChoices.Select(choice => choice.Label), Is.EqualTo(new[] { "Unsure" }));
            Assert.That(empty.Choose(1), Is.False);
            Assert.That(empty.Choose(0), Is.True);
            Assert.That(empty.SelectedEnding, Is.SameAs(fallback));

            var informed = new NarrativeGraphPreview(level, root, new[] { clue });
            Assert.That(informed.Cursor.AvailableChoices.Count, Is.EqualTo(2));
            Assert.That(informed.Choose(0), Is.True);
            Assert.That(informed.Session.Decisions["case"].ChoiceId, Is.EqualTo("truth"));
            Assert.That(informed.SelectedEnding, Is.SameAs(accurateEnding));
            Assert.That(informed.StartEnding(), Is.True);
            Assert.That(informed.Cursor.Current, Is.SameAs(narration));
            Assert.That(informed.Advance(), Is.True);
            Assert.That(informed.Cursor.IsComplete, Is.True);
            Assert.That(informed.StartEnding(), Is.False);
            Assert.That(empty.Session.Decisions, Is.Empty);
            Assert.That(root.Choices.Count, Is.EqualTo(2));

            var clueOnly = new NarrativeGraphPreview(level, narration, new[] { clue });
            Assert.That(clueOnly.Advance(), Is.True);
            Assert.That(clueOnly.SelectedEnding, Is.Null, "Only the friend root resolves a level ending.");
        }

        private T Asset<T>() where T : ScriptableObject
        {
            var value = ScriptableObject.CreateInstance<T>();
            value.name = typeof(T).Name;
            _objects.Add(value);
            return value;
        }

        private DialogueNode Node(string name)
        {
            var node = Asset<DialogueNode>();
            node.name = name;
            Set(node, data => data.FindProperty("text").stringValue = name);
            return node;
        }

        private static void Set(Object value, Action<SerializedObject> configure)
        {
            using var data = new SerializedObject(value);
            configure(data);
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
