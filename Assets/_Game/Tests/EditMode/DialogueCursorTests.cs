using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace InvestigationGame.Tests
{
    public sealed class DialogueCursorTests
    {
        private readonly List<ScriptableObject> _assets = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _assets)
                Object.DestroyImmediate(asset);
            _assets.Clear();
        }

        [Test]
        public void LinearNodesAdvanceAndThenComplete()
        {
            var second = Create<DialogueNode>();
            var first = Create<DialogueNode>();
            SetReference(first, "next", second);
            var cursor = new DialogueCursor(NewSession(), first);

            Assert.That(cursor.Current, Is.SameAs(first));
            Assert.That(cursor.AvailableChoices, Is.Empty);
            Assert.That(cursor.TryAdvance(), Is.True);
            Assert.That(cursor.Current, Is.SameAs(second));
            Assert.That(cursor.TryAdvance(), Is.True);
            Assert.That(cursor.IsComplete, Is.True);
            Assert.That(cursor.TryAdvance(), Is.False);
        }

        [Test]
        public void RequiredEvidenceHidesWholeQuestionAndUsesFallback()
        {
            var clue = Create<ClueDefinition>();
            var hidden = Create<DialogueNode>();
            var fallback = Create<DialogueNode>();
            SetReferences(hidden, "requiredClues", clue);
            SetReference(hidden, "fallback", fallback);
            var session = NewSession();

            Assert.That(new DialogueCursor(session, hidden).Current, Is.SameAs(fallback));
            session.DiscoverClue(clue);
            Assert.That(new DialogueCursor(session, hidden).Current, Is.SameAs(hidden));
        }

        [Test]
        public void AllRequirementsMustBeFoundAndNullRequirementDoesNotUnlock()
        {
            var first = Create<ClueDefinition>();
            var second = Create<ClueDefinition>();
            var node = Create<DialogueNode>();
            var fallback = Create<DialogueNode>();
            SetReferences(node, "requiredClues", first, second);
            SetReference(node, "fallback", fallback);
            var session = NewSession();

            session.DiscoverClue(first);
            Assert.That(new DialogueCursor(session, node).Current, Is.SameAs(fallback));
            session.DiscoverClue(second);
            Assert.That(new DialogueCursor(session, node).Current, Is.SameAs(node));

            SetReferences(node, "requiredClues", first, null);
            Assert.That(new DialogueCursor(session, node).Current, Is.SameAs(fallback));
        }

        [Test]
        public void HiddenAnswersCannotBeChosenAndVisibleAnswerRecordsEvidenceSnapshot()
        {
            var clue = Create<ClueDefinition>();
            var additional = Create<ClueDefinition>();
            var node = Create<DialogueNode>();
            SetChoices(node, 2, (choice, i) =>
            {
                ConfigureChoice(choice, i == 0 ? "truth" : "unknown", null,
                    i == 0 ? ClaimAccuracy.Accurate : ClaimAccuracy.Uncertain,
                    i == 0 ? new[] { clue } : Array.Empty<ClueDefinition>());
            });
            var session = NewSession();
            var without = new DialogueCursor(session, node);
            Assert.That(without.AvailableChoices.Count, Is.EqualTo(1));
            Assert.That(without.TryChoose(node.Choices[0]), Is.False);
            Assert.That(without.TryAdvance(), Is.False);
            Assert.That(session.Decisions, Is.Empty);

            session.DiscoverClue(clue);
            var with = new DialogueCursor(session, node);
            Assert.That(with.AvailableChoices.Count, Is.EqualTo(2));
            Assert.That(with.TryChoose(with.AvailableChoices[0]), Is.True);
            Assert.That(with.IsComplete, Is.True);
            Assert.That(with.TryChoose(node.Choices[1]), Is.False);
            Assert.That(session.Decisions["topic"].ChoiceId, Is.EqualTo("truth"));
            session.DiscoverClue(additional);
            Assert.That(session.Decisions["topic"].KnownClues, Is.EqualTo(new[] { clue }));
        }

        [Test]
        public void NodeWithAllAnswersHiddenSkipsRatherThanSoftlocking()
        {
            var clue = Create<ClueDefinition>();
            var question = Create<DialogueNode>();
            var fallback = Create<DialogueNode>();
            SetChoices(question, 1, (choice, _) =>
                ConfigureChoice(choice, "secret", null, ClaimAccuracy.Accurate, new[] { clue }));
            SetReference(question, "fallback", fallback);

            var cursor = new DialogueCursor(NewSession(), question);
            Assert.That(cursor.Current, Is.SameAs(fallback));
            Assert.That(cursor.AvailableChoices, Is.Empty);
            SetReference(question, "fallback", null);
            Assert.That(new DialogueCursor(NewSession(), question).IsComplete, Is.True);
        }

        [Test]
        public void HiddenFallbackCyclesTerminateWithDiagnostic()
        {
            var missing = Create<ClueDefinition>();
            var a = Create<DialogueNode>();
            var b = Create<DialogueNode>();
            SetReferences(a, "requiredClues", missing);
            SetReferences(b, "requiredClues", missing);
            SetReference(a, "fallback", b);
            SetReference(b, "fallback", a);

            var cursor = new DialogueCursor(NewSession(), a);
            Assert.That(cursor.IsComplete, Is.True);
            Assert.That(cursor.Error, Does.Contain("cycle"));
        }

        [Test]
        public void RevisitingVisibleQuestionReplacesDecisionInsteadOfAccumulating()
        {
            var question = Create<DialogueNode>();
            SetChoices(question, 2, (choice, i) =>
                ConfigureChoice(choice, i == 0 ? "first" : "second", i == 0 ? question : null,
                    i == 0 ? ClaimAccuracy.Inaccurate : ClaimAccuracy.Accurate, Array.Empty<ClueDefinition>()));
            var session = NewSession();
            var cursor = new DialogueCursor(session, question);
            Assert.That(cursor.TryChoose(cursor.AvailableChoices[0]), Is.True);
            Assert.That(cursor.Current, Is.SameAs(question));
            Assert.That(cursor.TryChoose(cursor.AvailableChoices[1]), Is.True);
            Assert.That(cursor.IsComplete, Is.True);
            Assert.That(session.Decisions.Count, Is.EqualTo(1));
            Assert.That(session.Decisions["topic"].ChoiceId, Is.EqualTo("second"));
        }

        [Test]
        public void MalformedDecisionTerminatesWithoutCorruptingSession()
        {
            var question = Create<DialogueNode>();
            SetChoices(question, 1, (choice, _) =>
            {
                ConfigureChoice(choice, "invalid", null, ClaimAccuracy.Accurate, Array.Empty<ClueDefinition>());
                choice.FindPropertyRelative("topicId").stringValue = "";
            });
            var session = NewSession();
            var cursor = new DialogueCursor(session, question);

            Assert.That(cursor.TryChoose(cursor.AvailableChoices[0]), Is.True);
            Assert.That(cursor.IsComplete, Is.True);
            Assert.That(cursor.Error, Does.Contain("Invalid decision"));
            Assert.That(session.Decisions, Is.Empty);
        }

        [Test]
        public void EndingRulesAreOrderedAndRequireEvidenceAndAnswer()
        {
            var level = Create<LevelDefinition>();
            var clue = Create<ClueDefinition>();
            var forbidden = Create<ClueDefinition>();
            var specific = Create<EndingDefinition>();
            var broad = Create<EndingDefinition>();
            var fallback = Create<EndingDefinition>();
            SetReferences(specific, "requiredClues", clue);
            SetReferences(specific, "forbiddenClues", forbidden);
            SetRequiredDecision(specific, "topic", ClaimAccuracy.Accurate, "truth");
            SetRequiredDecision(broad, "topic", ClaimAccuracy.Accurate, "");
            SetReferences(level, "endings", specific, broad);
            SetReference(level, "fallbackEnding", fallback);
            var session = new LevelSession(level);

            Assert.That(EndingResolver.Resolve(session), Is.SameAs(fallback));
            session.DiscoverClue(clue);
            Assert.That(EndingResolver.Resolve(session), Is.SameAs(fallback));
            session.RecordDecision("topic", "other", ClaimAccuracy.Accurate);
            Assert.That(EndingResolver.Resolve(session), Is.SameAs(broad));
            session.RecordDecision("topic", "truth", ClaimAccuracy.Accurate);
            Assert.That(EndingResolver.Resolve(session), Is.SameAs(specific));
            session.DiscoverClue(forbidden);
            Assert.That(EndingResolver.Resolve(session), Is.SameAs(broad));
            session.RecordDecision("topic", "false", ClaimAccuracy.Inaccurate);
            Assert.That(EndingResolver.Resolve(session), Is.SameAs(fallback));
        }

        private LevelSession NewSession() => new LevelSession(Create<LevelDefinition>());

        private T Create<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            _assets.Add(asset);
            return asset;
        }

        private static void SetReference(Object target, string field, Object value)
        {
            using var s = new SerializedObject(target);
            s.FindProperty(field).objectReferenceValue = value;
            s.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetReferences(Object target, string field, params Object[] values)
        {
            using var s = new SerializedObject(target);
            SetArray(s.FindProperty(field), values);
            s.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(SerializedProperty array, Object[] values)
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static void SetChoices(DialogueNode node, int count, Action<SerializedProperty, int> configure)
        {
            using var s = new SerializedObject(node);
            var array = s.FindProperty("choices");
            array.arraySize = count;
            for (int i = 0; i < count; i++)
                configure(array.GetArrayElementAtIndex(i), i);
            s.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureChoice(SerializedProperty choice, string id,
            DialogueNode next, ClaimAccuracy accuracy, ClueDefinition[] required)
        {
            choice.FindPropertyRelative("label").stringValue = id;
            choice.FindPropertyRelative("next").objectReferenceValue = next;
            choice.FindPropertyRelative("recordsDecision").boolValue = true;
            choice.FindPropertyRelative("topicId").stringValue = "topic";
            choice.FindPropertyRelative("choiceId").stringValue = id;
            choice.FindPropertyRelative("accuracy").intValue = (int)accuracy;
            SetArray(choice.FindPropertyRelative("requiredClues"), required);
        }

        private static void SetRequiredDecision(EndingDefinition ending, string topic, ClaimAccuracy accuracy, string choice)
        {
            using var s = new SerializedObject(ending);
            var array = s.FindProperty("requiredDecisions");
            array.arraySize = 1;
            var requirement = array.GetArrayElementAtIndex(0);
            requirement.FindPropertyRelative("topicId").stringValue = topic;
            requirement.FindPropertyRelative("accuracy").intValue = (int)accuracy;
            requirement.FindPropertyRelative("choiceId").stringValue = choice;
            s.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
