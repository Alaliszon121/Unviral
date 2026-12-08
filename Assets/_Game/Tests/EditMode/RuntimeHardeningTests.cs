using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using InvestigationGame.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace InvestigationGame.Tests
{
    public sealed class RuntimeHardeningTests
    {
        private readonly List<Object> _objects = new();

        [TearDown]
        public void TearDown()
        {
            for (int i = _objects.Count - 1; i >= 0; i--)
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            _objects.Clear();
        }

        [Test]
        public void GuardedRoutinePreservesUnityYieldInstructionsAndCompletes()
        {
            var wait = new WaitUntil(() => true);
            bool finished = false;
            IEnumerator Child() { yield return wait; yield return null; }
            IEnumerator Parent() { yield return Child(); finished = true; }

            var routine = GuardedRoutine.Run(Parent(), exception => Assert.Fail(exception.ToString()));
            Assert.That(routine.MoveNext(), Is.True);
            Assert.That(routine.Current, Is.SameAs(wait));
            Assert.That(routine.MoveNext(), Is.True);
            Assert.That(routine.Current, Is.Null);
            Assert.That(routine.MoveNext(), Is.False);
            Assert.That(finished, Is.True);
        }

        [Test]
        public void GuardedRoutineReportsNestedFailureAndDisposesBothIterators()
        {
            var cleanup = new List<string>();
            var expected = new InvalidOperationException("Nested failure");
            int failures = 0;
            IEnumerator Child()
            {
                try { yield return null; throw expected; }
                finally { cleanup.Add("child"); }
            }
            IEnumerator Parent()
            {
                try { yield return Child(); Assert.Fail("Must not resume the parent."); }
                finally { cleanup.Add("parent"); }
            }

            var routine = GuardedRoutine.Run(Parent(), exception =>
            {
                Assert.That(exception, Is.SameAs(expected));
                Assert.That(cleanup, Is.EqualTo(new[] { "child", "parent" }));
                failures++;
            });
            Assert.That(routine.MoveNext(), Is.True);
            Assert.That(routine.MoveNext(), Is.False);
            Assert.That(failures, Is.EqualTo(1));
        }

        [Test]
        public void WorldValidatorCountsDistinctEvidenceAndFindsMissingKeyAndExit()
        {
            var level = Asset<LevelDefinition>();
            Set(level, data => data.FindProperty("minimumClues").intValue = 2);
            var clue = Asset<ClueDefinition>();
            var first = CreateComponent<ClueInteractable>();
            var second = CreateComponent<ClueInteractable>();
            foreach (var target in new[] { first, second })
                Set(target, data => data.FindProperty("clue").objectReferenceValue = clue);
            var key = Asset<ItemDefinition>();
            var door = CreateComponent<DoorInteractable>();
            Set(door, data => data.FindProperty("requiredItem").objectReferenceValue = key);
            var report = new LevelValidationReport();

            var placed = LevelContentValidation.ValidateWorld(level, new[] { first, second },
                new[] { CreateComponent<ItemPickup>() }, new[] { door }, Array.Empty<ExitInteractable>(), report);
            Assert.That(placed.Count, Is.EqualTo(1));
            AssertCode(report, "EXIT_UNREACHABLE");
            AssertCode(report, "CLUE_DUPLICATE");
            AssertCode(report, "KEY_MISSING");
            AssertCode(report, "ITEM_MISSING");
            AssertCode(report, "EXIT_MISSING");
        }

        [Test]
        public void NarrativeValidatorAcceptsAValidRecordedDecisionAndEnding()
        {
            var level = Asset<LevelDefinition>();
            var node = Node();
            var ending = Asset<EndingDefinition>();
            var fallback = Asset<EndingDefinition>();
            Set(node, data =>
            {
                var choices = data.FindProperty("choices");
                choices.arraySize = 1;
                var choice = choices.GetArrayElementAtIndex(0);
                choice.FindPropertyRelative("label").stringValue = "Tell the truth";
                choice.FindPropertyRelative("recordsDecision").boolValue = true;
                choice.FindPropertyRelative("topicId").stringValue = "case";
                choice.FindPropertyRelative("choiceId").stringValue = "truth";
                choice.FindPropertyRelative("accuracy").enumValueIndex = (int)ClaimAccuracy.Accurate;
            });
            Set(ending, data =>
            {
                data.FindProperty("narration").objectReferenceValue = Node();
                var rules = data.FindProperty("requiredDecisions");
                rules.arraySize = 1;
                var rule = rules.GetArrayElementAtIndex(0);
                rule.FindPropertyRelative("topicId").stringValue = "case";
                rule.FindPropertyRelative("accuracy").enumValueIndex = (int)ClaimAccuracy.Accurate;
                rule.FindPropertyRelative("choiceId").stringValue = "truth";
            });
            Set(fallback, data => data.FindProperty("narration").objectReferenceValue = Node());
            Set(level, data =>
            {
                data.FindProperty("friendConversation").objectReferenceValue = node;
                data.FindProperty("fallbackEnding").objectReferenceValue = fallback;
                ArrayOf(data, "endings", ending);
            });
            var report = new LevelValidationReport();
            LevelContentValidation.ValidateNarrative(level, Array.Empty<ClueDefinition>(), report);
            Assert.That(report.ErrorCount, Is.Zero, string.Join("\n", report.Issues.Select(issue => issue.ToString())));
        }

        [Test]
        public void NarrativeValidatorRejectsContradictoryCluesAndUnknownDecision()
        {
            var level = Asset<LevelDefinition>();
            var clue = Asset<ClueDefinition>();
            var ending = Asset<EndingDefinition>();
            Set(ending, data =>
            {
                ArrayOf(data, "requiredClues", clue);
                ArrayOf(data, "forbiddenClues", clue);
                var rules = data.FindProperty("requiredDecisions");
                rules.arraySize = 1;
                rules.GetArrayElementAtIndex(0).FindPropertyRelative("topicId").stringValue = "missing";
            });
            Set(level, data => ArrayOf(data, "endings", ending));
            var report = new LevelValidationReport();
            LevelContentValidation.ValidateNarrative(level, Array.Empty<ClueDefinition>(), report);
            AssertCode(report, "ENDING_CONFLICT");
            AssertCode(report, "REQUIRED_CLUE_UNPLACED");
            AssertCode(report, "ENDING_DECISION_UNKNOWN");
        }

        [Test]
        public void NarrativeValidatorDiagnosesAutomaticCycleWithoutRecursion()
        {
            var level = Asset<LevelDefinition>();
            var node = Node();
            Set(node, data =>
            {
                data.FindProperty("advanceMode").enumValueIndex = (int)DialogueAdvanceMode.AfterVoice;
                data.FindProperty("next").objectReferenceValue = node;
            });
            Set(level, data => data.FindProperty("friendConversation").objectReferenceValue = node);
            var report = new LevelValidationReport();
            LevelContentValidation.ValidateNarrative(level, Array.Empty<ClueDefinition>(), report);
            AssertCode(report, "AUTO_CYCLE");
        }

        private T Asset<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = typeof(T).Name;
            _objects.Add(asset);
            return asset;
        }

        private T CreateComponent<T>() where T : Component
        {
            var gameObject = new GameObject(typeof(T).Name);
            _objects.Add(gameObject);
            return gameObject.AddComponent<T>();
        }

        private DialogueNode Node()
        {
            var node = Asset<DialogueNode>();
            Set(node, data => data.FindProperty("text").stringValue = "Test dialogue.");
            return node;
        }

        private static void Set(Object target, Action<SerializedObject> configure)
        {
            using var data = new SerializedObject(target);
            configure(data);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ArrayOf(SerializedObject data, string field, params Object[] values)
        {
            var property = data.FindProperty(field);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static void AssertCode(LevelValidationReport report, string code) =>
            Assert.That(report.Issues.Any(issue => issue.Code == code), Is.True,
                "Expected " + code + ": " + string.Join("\n", report.Issues.Select(issue => issue.ToString())));
    }
}
