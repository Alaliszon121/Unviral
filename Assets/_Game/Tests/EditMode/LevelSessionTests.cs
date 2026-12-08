using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace InvestigationGame.Tests
{
    public sealed class LevelSessionTests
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
        public void NewSessionStartsEmptyAndCannotExit()
        {
            var session = new LevelSession(Create<LevelDefinition>());

            Assert.That(session.DiscoveredClues, Is.Empty);
            Assert.That(session.CollectedItems, Is.Empty);
            Assert.That(session.Decisions, Is.Empty);
            Assert.That(session.MinimumClues, Is.EqualTo(1));
            Assert.That(session.CanLeaveInvestigation, Is.False);
        }

        [Test]
        public void FirstQualifyingClueUnlocksExitAndDuplicateDoesNotCount()
        {
            var session = new LevelSession(Create<LevelDefinition>());
            var clue = Create<ClueDefinition>();
            int notifications = 0;
            session.ClueDiscovered += found =>
            {
                Assert.That(session.HasClue(found), Is.True);
                Assert.That(session.CanLeaveInvestigation, Is.True);
                notifications++;
            };

            Assert.That(session.DiscoverClue(clue), Is.True);
            Assert.That(session.DiscoverClue(clue), Is.False);
            Assert.That(session.QualifiedClueCount, Is.EqualTo(1));
            Assert.That(session.DiscoveredClues, Has.Count.EqualTo(1));
            Assert.That(notifications, Is.EqualTo(1));
        }

        [Test]
        public void NonQualifyingClueIsRecordedButDoesNotUnlockExit()
        {
            var clue = Create<ClueDefinition>();
            using var serialized = new SerializedObject(clue);
            serialized.FindProperty("countsTowardExit").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var session = new LevelSession(Create<LevelDefinition>());
            session.DiscoverClue(clue);

            Assert.That(session.HasClue(clue), Is.True);
            Assert.That(session.QualifiedClueCount, Is.Zero);
            Assert.That(session.CanLeaveInvestigation, Is.False);
        }

        [Test]
        public void ConfigurableGateRequiresDistinctClues()
        {
            var level = Create<LevelDefinition>();
            using var serialized = new SerializedObject(level);
            serialized.FindProperty("minimumClues").intValue = 2;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var session = new LevelSession(level);
            var first = Create<ClueDefinition>();

            session.DiscoverClue(first);
            session.DiscoverClue(first);
            Assert.That(session.CanLeaveInvestigation, Is.False);
            session.DiscoverClue(Create<ClueDefinition>());
            Assert.That(session.CanLeaveInvestigation, Is.True);
        }

        [Test]
        public void SameNameDoesNotMeanSameAsset()
        {
            var first = Create<ClueDefinition>();
            var second = Create<ClueDefinition>();
            first.name = second.name = "Evidence";
            var session = new LevelSession(Create<LevelDefinition>());

            session.DiscoverClue(first);

            Assert.That(session.HasClue(first), Is.True);
            Assert.That(session.HasClue(second), Is.False);
        }

        [Test]
        public void InventoryMaintainsPickupOrderAndNotifiesOnlyOncePerItem()
        {
            var session = new LevelSession(Create<LevelDefinition>());
            var first = Create<ItemDefinition>();
            var second = Create<ItemDefinition>();
            int notifications = 0;
            session.ItemCollected += item =>
            {
                Assert.That(session.HasItem(item), Is.True);
                notifications++;
            };

            Assert.That(session.CollectItem(first), Is.True);
            Assert.That(session.CollectItem(second), Is.True);
            Assert.That(session.CollectItem(first), Is.False);
            Assert.That(session.CollectedItems, Is.EqualTo(new[] { first, second }));
            Assert.That(notifications, Is.EqualTo(2));
        }

        [Test]
        public void RestartAndDifferentLevelDoNotShareState()
        {
            var level = Create<LevelDefinition>();
            var otherLevel = Create<LevelDefinition>();
            var clue = Create<ClueDefinition>();
            var item = Create<ItemDefinition>();
            var played = new LevelSession(level);
            played.DiscoverClue(clue);
            played.CollectItem(item);
            played.RecordDecision("suspect", "yes", ClaimAccuracy.Inaccurate);

            foreach (var fresh in new[] { new LevelSession(level), new LevelSession(otherLevel) })
            {
                Assert.That(fresh.HasClue(clue), Is.False);
                Assert.That(fresh.HasItem(item), Is.False);
                Assert.That(fresh.Decisions, Is.Empty);
                Assert.That(fresh.CanLeaveInvestigation, Is.False);
            }

            Assert.That(clue.CountsTowardExit, Is.True);
            Assert.That(level.MinimumClues, Is.EqualTo(1));
        }

        [Test]
        public void RevisitingTopicReplacesAnswerAndEvidenceSnapshotDoesNotChange()
        {
            var session = new LevelSession(Create<LevelDefinition>());
            var first = Create<ClueDefinition>();
            var second = Create<ClueDefinition>();
            session.DiscoverClue(first);
            session.RecordDecision("suspect", "unsure", ClaimAccuracy.Uncertain);
            var original = session.Decisions["suspect"];

            session.DiscoverClue(second);
            Assert.That(original.KnownClues, Is.EqualTo(new[] { first }));

            session.RecordDecision("suspect", "innocent", ClaimAccuracy.Accurate);
            Assert.That(session.Decisions, Has.Count.EqualTo(1));
            Assert.That(session.Decisions["suspect"].ChoiceId, Is.EqualTo("innocent"));
            Assert.That(session.Decisions["suspect"].KnownClues, Is.EqualTo(new[] { first, second }));
        }

        [Test]
        public void InvalidArgumentsDoNotMutateState()
        {
            Assert.Throws<ArgumentNullException>(() => new LevelSession(null));
            var session = new LevelSession(Create<LevelDefinition>());
            Assert.Throws<ArgumentNullException>(() => session.DiscoverClue(null));
            Assert.Throws<ArgumentNullException>(() => session.CollectItem(null));
            Assert.Throws<ArgumentException>(() => session.RecordDecision(" ", "yes", ClaimAccuracy.Accurate));
            Assert.Throws<ArgumentException>(() => session.RecordDecision("suspect", null, ClaimAccuracy.Accurate));
            Assert.Throws<ArgumentOutOfRangeException>(() => session.RecordDecision("suspect", "yes", (ClaimAccuracy)99));
            Assert.That(session.HasClue(null), Is.False);
            Assert.That(session.HasItem(null), Is.False);
            Assert.That(session.DiscoveredClues, Is.Empty);
            Assert.That(session.CollectedItems, Is.Empty);
            Assert.That(session.Decisions, Is.Empty);
        }

        [Test]
        public void InvalidSerializedMinimumCannotBypassOneClueGate()
        {
            var level = Create<LevelDefinition>();
            using var serialized = new SerializedObject(level);
            serialized.FindProperty("minimumClues").intValue = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(new LevelSession(level).MinimumClues, Is.EqualTo(1));
        }

        private T Create<T>() where T : ScriptableObject
        {
            var instance = ScriptableObject.CreateInstance<T>();
            _assets.Add(instance);
            return instance;
        }
    }
}
