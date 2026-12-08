using System;
using System.Collections.Generic;
using System.Linq;
using InvestigationGame.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InvestigationGame.Tests
{
    public sealed class ScenarioGenerationTests
    {
        private readonly List<string> _testFolders = new();
        private readonly List<string> _testAssets = new();

        [TearDown]
        public void Cleanup()
        {
            // Only uniquely named test-owned paths; do not modify MainMenu or build settings.
            foreach (var path in _testAssets)
                if (AssetDatabase.LoadMainAssetAtPath(path) != null) AssetDatabase.DeleteAsset(path);
            foreach (var folder in _testFolders.AsEnumerable().Reverse())
                if (AssetDatabase.IsValidFolder(folder)) AssetDatabase.DeleteAsset(folder);
            _testAssets.Clear();
            _testFolders.Clear();
        }

        [Test]
        public void PlanMakesIndependentCaseFolderAndNeverReusesOccupiedFolder()
        {
            var occupied = new HashSet<string> { ScenarioPaths.ContentRoot + "/Case_One", ScenarioPaths.ContentRoot + "/Case_One_2" };
            var plan = ScenarioPaths.ForAsset("Assets/Case One.asset", occupied.Contains);
            Assert.That(plan.Folder, Is.EqualTo(ScenarioPaths.ContentRoot + "/Case_One_3"));
            Assert.That(plan.Definition, Is.EqualTo(plan.Folder + "/Case One.asset"));
            Assert.That(plan.NeedsMove, Is.True);
            Assert.That(plan.Apartment, Is.Not.EqualTo(plan.Crime));
        }

        [Test]
        public void DefinitionAlreadyInCaseFolderIsNotMoved()
        {
            string path = ScenarioPaths.ContentRoot + "/Case/Definition.asset";
            var plan = ScenarioPaths.ForAsset(path, _ => true);
            Assert.That(plan.Definition, Is.EqualTo(path));
            Assert.That(plan.NeedsMove, Is.False);
            Assert.That(plan.Apartment, Is.EqualTo(ScenarioPaths.ContentRoot + "/Case/Scenes/Apartment.unity"));
        }

        [Test]
        public void BuildSceneMergePreservesOtherEntriesAndIsIdempotent()
        {
            const string apartment = "Assets/New/Apartment.unity", crime = "Assets/New/CrimeScene.unity";
            var before = new[]
            {
                new EditorBuildSettingsScene("Assets/Existing/Other.unity", false),
                new EditorBuildSettingsScene("Assets/Existing/Apartment.unity", true),
                new EditorBuildSettingsScene(ScenarioPaths.MenuPath, false),
                new EditorBuildSettingsScene(apartment, false),
                new EditorBuildSettingsScene(apartment, true)
            };
            var first = ScenarioRegistration.MergeBuildScenes(before, apartment, crime);
            Assert.That(first.Select(scene => scene.path), Is.EqualTo(new[]
            {
                ScenarioPaths.MenuPath, "Assets/Existing/Other.unity", "Assets/Existing/Apartment.unity", apartment, crime
            }));
            Assert.That(first.Select(scene => scene.enabled), Is.EqualTo(new[] { true, false, true, true, true }));
            Assert.That(before[2].enabled, Is.False, "Input must not be mutated.");
            var second = ScenarioRegistration.MergeBuildScenes(first, apartment, crime);
            Assert.That(second.Select(scene => (scene.path, scene.enabled)), Is.EqualTo(first.Select(scene => (scene.path, scene.enabled))));
        }

        [Test]
        public void BuildSceneMergeRejectsConflictingPaths()
        {
            var empty = Array.Empty<EditorBuildSettingsScene>();
            Assert.Throws<ArgumentException>(() => ScenarioRegistration.MergeBuildScenes(empty, "Assets/A.unity", "Assets/A.unity"));
            Assert.Throws<ArgumentException>(() => ScenarioRegistration.MergeBuildScenes(empty, ScenarioPaths.MenuPath, "Assets/A.unity"));
            Assert.Throws<ArgumentException>(() => ScenarioRegistration.MergeBuildScenes(empty, "", "Assets/A.unity"));
        }

        [Test]
        public void GeneratorCreatesTwoIndependentValidatedCasesWithoutRegistration()
        {
            var before = EditorBuildSettings.scenes.Select(scene => (scene.path, scene.enabled)).ToArray();
            string activePath = SceneManager.GetActiveScene().path;
            int sceneCount = SceneManager.sceneCount;
            var first = CreateBlankDefinition();
            var second = CreateBlankDefinition();
            string firstGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(first));
            var resultA = ScenarioGenerator.Generate(first);
            var resultB = ScenarioGenerator.Generate(second);

            Assert.That(resultA.Validation.ErrorCount, Is.Zero);
            Assert.That(resultB.Validation.ErrorCount, Is.Zero);
            Assert.That(first.ApartmentScenePath, Is.Not.EqualTo(second.ApartmentScenePath));
            Assert.That(first.CrimeScenePath, Is.Not.EqualTo(second.CrimeScenePath));
            Assert.That(first.FriendConversation, Is.Not.SameAs(second.FriendConversation));
            Assert.That(first.FallbackEnding, Is.Not.SameAs(second.FallbackEnding));
            Assert.That(first.Endings[0], Is.Not.SameAs(second.Endings[0]));
            Assert.That(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(first)), Is.EqualTo(firstGuid));

            var clueA = first.FriendConversation.Next.Choices[0].RequiredClues[0];
            var clueB = second.FriendConversation.Next.Choices[0].RequiredClues[0];
            Assert.That(clueA, Is.Not.SameAs(clueB));
            Assert.That(clueA.Dialogue, Is.Not.SameAs(clueB.Dialogue));
            var keyA = AssetDatabase.LoadAssetAtPath<ItemDefinition>(resultA.Paths.Folder + "/Items/Item_01.asset");
            var keyB = AssetDatabase.LoadAssetAtPath<ItemDefinition>(resultB.Paths.Folder + "/Items/Item_01.asset");
            Assert.That(keyA, Is.Not.Null);
            Assert.That(keyB, Is.Not.Null);
            Assert.That(keyA, Is.Not.SameAs(keyB));
            foreach (var folder in ScenarioPaths.Subfolders)
                Assert.That(AssetDatabase.IsValidFolder(resultA.Paths.Folder + "/" + folder), Is.True);

            // Generated cases cannot reference any other authored scenario.
            foreach (var result in new[] { resultA, resultB })
                foreach (var dependency in AssetDatabase.GetDependencies(new[] {
                    result.Paths.Definition, result.Paths.Apartment, result.Paths.Crime }, true))
                    if (dependency.StartsWith(ScenarioPaths.ContentRoot + "/", StringComparison.Ordinal))
                        Assert.That(dependency, Does.StartWith(result.Paths.Folder + "/"));
            foreach (var level in new[] { first, second })
            {
                Assert.That(level.IntroVideo, Is.Null);
                Assert.That(level.OutroVideo, Is.Null);
                Assert.That(level.IntroFallbackArt, Is.Null);
                Assert.That(level.OutroFallbackArt, Is.Null);
                Assert.That(level.FriendConversation.Text, Is.EqualTo("Example introductory dialogue"));
                CollectionAssert.AreEqual(new[] { "Accurate answer", "Inaccurate answer", "Uncertain answer" },
                    level.FriendConversation.Next.Choices.Select(choice => choice.Label).ToArray());
            }
            Assert.That(keyA.DisplayName, Is.EqualTo("Item 1"));
            Assert.That(keyA.Icon, Is.Null);
            Assert.That(keyB.Icon, Is.Null);

            var evidence = LoadEvidence(resultA.Paths.Folder);
            Assert.That(evidence.Length, Is.EqualTo(4));
            CollectionAssert.AreEquivalent(new[] { "Clue 1", "Clue 2", "Clue 3", "Clue 4" },
                evidence.Select(clue => clue.DisplayName).ToArray());
            foreach (var clue in evidence)
                Assert.That(clue.Dialogue.Text, Is.EqualTo(clue.DisplayName + " description"));
            Assert.That(evidence.Count(clue => clue.CountsTowardExit), Is.EqualTo(3));
            Assert.That(AssetDatabase.FindAssets("t:Prefab", new[] { resultA.Paths.Folder + "/Prefabs" }).Length, Is.EqualTo(6));
            var preview = new NarrativeGraphPreview(first, first.FriendConversation, evidence);
            Assert.That(preview.Advance(), Is.True); // intro -> topic 1
            Assert.That(preview.Cursor.AvailableChoices.Count, Is.EqualTo(3));
            Assert.That(preview.Choose(0), Is.True);
            Assert.That(preview.Advance(), Is.True); // -> topic 2
            Assert.That(preview.Choose(0), Is.True);
            Assert.That(preview.Advance(), Is.True); // -> topic 3
            Assert.That(preview.Choose(0), Is.True);
            Assert.That(preview.Advance(), Is.True); // -> closing
            Assert.That(preview.Advance(), Is.True);
            Assert.That(preview.SelectedEnding, Is.SameAs(first.Endings[1]));
            var withoutEvidence = new NarrativeGraphPreview(second, second.FriendConversation, Array.Empty<ClueDefinition>());
            Assert.That(withoutEvidence.Advance(), Is.True);
            Assert.That(withoutEvidence.Cursor.AvailableChoices.Count, Is.EqualTo(2));
            Assert.That(withoutEvidence.Choose(0), Is.True);
            Assert.That(withoutEvidence.Advance(), Is.True); // topic 2 skipped
            Assert.That(withoutEvidence.Cursor.Current.name, Does.Contain("Topic03_Question"));
            Assert.That(withoutEvidence.Choose(1), Is.True);
            Assert.That(withoutEvidence.Advance(), Is.True);
            Assert.That(withoutEvidence.Advance(), Is.True);
            Assert.That(withoutEvidence.SelectedEnding, Is.SameAs(second.Endings[0]));

            Assert.That(EditorBuildSettings.scenes.Select(scene => (scene.path, scene.enabled)), Is.EqualTo(before));
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(activePath));
            Assert.That(SceneManager.sceneCount, Is.EqualTo(sceneCount));
            Assert.Throws<InvalidOperationException>(() => ScenarioGenerator.Generate(first),
                "Generating again must not overwrite an existing scenario.");
        }

        [Test]
        public void CollisionRollsBackNewAssetsAndPreservesExistingContent()
        {
            var level = CreateBlankDefinition();
            string folder = ScenarioGenerator.Plan(level).Folder;
            string clueFolder = folder + "/Clues";
            AssetDatabase.CreateFolder(folder, "Clues");
            string collision = clueFolder + "/Clue_01.asset";
            var existing = ScriptableObject.CreateInstance<ClueDefinition>();
            AssetDatabase.CreateAsset(existing, collision);
            var guid = AssetDatabase.AssetPathToGUID(collision);

            Assert.Throws<System.IO.IOException>(() => ScenarioGenerator.Generate(level));
            Assert.That(AssetDatabase.AssetPathToGUID(collision), Is.EqualTo(guid));
            Assert.That(AssetDatabase.LoadAssetAtPath<ClueDefinition>(collision), Is.SameAs(existing));
            Assert.That(ScenarioGenerator.IsUnconfigured(level), Is.True);
            Assert.That(level.FriendConversation, Is.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<DialogueNode>(folder + "/Dialogues/Clue_01_Examination.asset"), Is.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(folder + "/Scenes/Apartment.unity"), Is.Null);
        }

        [Test]
        public void MovingBlankDefinitionPreservesGuidAndCreatesCaseFolder()
        {
            string name = "__ScenarioMoveTest_" + Guid.NewGuid().ToString("N");
            string path = ScenarioPaths.ContentRoot + "/" + name + ".asset";
            string folder = ScenarioPaths.ContentRoot + "/" + name;
            _testAssets.Add(path);
            _testFolders.Add(folder);
            var level = ScriptableObject.CreateInstance<LevelDefinition>();
            AssetDatabase.CreateAsset(level, path);
            string originalGuid = AssetDatabase.AssetPathToGUID(path);
            var result = ScenarioGenerator.Generate(level);
            Assert.That(result.Paths.Folder, Is.EqualTo(folder));
            Assert.That(AssetDatabase.GetAssetPath(level), Is.EqualTo(folder + "/" + name + ".asset"));
            Assert.That(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(level)), Is.EqualTo(originalGuid));
            Assert.That(AssetDatabase.LoadAssetAtPath<LevelDefinition>(path), Is.Null);
        }

        [Test]
        public void StarterScenarioPartialEvidenceShowsFallbackAndDecoyDoesNotUnlockExit()
        {
            var level = CreateBlankDefinition();
            var result = ScenarioGenerator.Generate(level);
            var evidence = LoadEvidence(result.Paths.Folder);
            var clue1 = evidence.Single(clue => clue.name == "Clue_01");
            var decoy = evidence.Single(clue => clue.name == "Clue_02");
            var preview = new NarrativeGraphPreview(level, level.FriendConversation, new[] { decoy });
            Assert.That(preview.Session.CanLeaveInvestigation, Is.False);
            preview.Session.DiscoverClue(clue1);
            Assert.That(preview.Session.CanLeaveInvestigation, Is.True);
            Assert.That(preview.Advance(), Is.True);
            Assert.That(preview.Cursor.AvailableChoices.Count, Is.EqualTo(2), "Clue 1 alone must not unlock the accurate answer.");
            Assert.That(preview.Choose(1), Is.True); // uncertainty
            Assert.That(preview.Advance(), Is.True); // no Clue 3: skip
            Assert.That(preview.Cursor.Current.name, Does.Contain("Topic03_Question"));
            Assert.That(preview.Choose(0), Is.True);
            Assert.That(preview.Advance(), Is.True);
            Assert.That(preview.Advance(), Is.True);
            Assert.That(preview.SelectedEnding, Is.SameAs(level.Endings[2]));

            var unresolved = new NarrativeGraphPreview(level, level.FriendConversation, new[] { clue1 });
            Assert.That(unresolved.Advance(), Is.True);
            Assert.That(unresolved.Choose(1), Is.True);
            Assert.That(unresolved.Advance(), Is.True);
            Assert.That(unresolved.Choose(2), Is.True);
            Assert.That(unresolved.Advance(), Is.True);
            Assert.That(unresolved.Advance(), Is.True);
            Assert.That(unresolved.SelectedEnding, Is.SameAs(level.FallbackEnding));
        }

        [Test]
        public void PrefabCreatorWiresNewClueItemAndDoorsWithoutOverwriting()
        {
            var level = CreateBlankDefinition();
            var result = ScenarioGenerator.Generate(level);
            string folder = result.Paths.Folder;
            var sceneBefore = SceneManager.GetActiveScene();
            int count = SceneManager.sceneCount;
            bool dirtyBefore = sceneBefore.isDirty;
            var cluePrefab = ScenarioPrefabFactory.CreateClue(level, "New Note", "An additional note.", false, true);
            var clue = cluePrefab.GetComponent<ClueInteractable>();
            Assert.That(clue.Definition.CountsTowardExit, Is.False);
            Assert.That(clue.Definition.Dialogue.Text, Is.EqualTo("An additional note."));
            Assert.That(clue.WorldVisual, Is.Not.SameAs(clue.transform));
            Assert.That(clue.GetComponent<BoxCollider>(), Is.Not.Null);
            Assert.That(clue.InspectionVisual.GetComponentInChildren<MeshFilter>(), Is.Not.Null);
            string path = AssetDatabase.GetAssetPath(cluePrefab);
            string guid = AssetDatabase.AssetPathToGUID(path);
            Assert.Throws<System.IO.IOException>(() => ScenarioPrefabFactory.CreateClue(level, "New Note", "Overwrite", true, false));
            Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo(guid));
            Assert.That(clue.Definition.Dialogue.Text, Is.EqualTo("An additional note."));

            var pickup = ScenarioPrefabFactory.CreateItem(level, "Office Key", null).GetComponent<ItemPickup>();
            Assert.That(AssetDatabase.GetAssetPath(pickup.Definition), Is.EqualTo(folder + "/Items/Item_Office_Key.asset"));
            var locked = ScenarioPrefabFactory.CreateDoor(level, "Office", pickup.Definition, 1.2f, 2.1f, 90, .3f)
                .GetComponent<DoorInteractable>();
            Assert.That(locked.RequiredItem, Is.SameAs(pickup.Definition));
            Assert.That(locked.GetComponentInChildren<BoxCollider>(), Is.Not.Null);
            using (var doorData = new SerializedObject(locked))
                Assert.That(doorData.FindProperty("hinge").objectReferenceValue, Is.SameAs(locked.transform));
            var unlocked = ScenarioPrefabFactory.CreateDoor(level, "Hall", null, 1.2f, 2.1f, -90, .3f)
                .GetComponent<DoorInteractable>();
            Assert.That(unlocked.RequiredItem, Is.Null);
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(sceneBefore));
            Assert.That(SceneManager.sceneCount, Is.EqualTo(count));
            Assert.That(sceneBefore.isDirty, Is.EqualTo(dirtyBefore));
            Assert.That(ProjectValidation.ValidateLevelContent(level).ErrorCount, Is.Zero, "Creating assets alone does not alter scenes.");
        }

        [Test]
        public void PrefabCreatorRejectsCrossCaseKeyAndRollsBackOnPrefabCollision()
        {
            var level = CreateBlankDefinition();
            var other = CreateBlankDefinition();
            var result = ScenarioGenerator.Generate(level);
            var resultOther = ScenarioGenerator.Generate(other);
            var otherKey = AssetDatabase.LoadAssetAtPath<ItemDefinition>(resultOther.Paths.Folder + "/Items/Item_01.asset");
            Assert.Throws<ArgumentException>(() => ScenarioPrefabFactory.CreateDoor(level, "Foreign", otherKey, 1, 2, 90, 1));

            // Place an unrelated prefab at the destination before creating a new clue.
            string target = result.Paths.Folder + "/Prefabs/Clue_Collision.prefab";
            Assert.That(AssetDatabase.CopyAsset(result.Paths.Folder + "/Prefabs/Clue_01.prefab", target), Is.True);
            string guid = AssetDatabase.AssetPathToGUID(target);
            Assert.Throws<System.IO.IOException>(() => ScenarioPrefabFactory.CreateClue(level, "Collision", "New text", true, true));
            Assert.That(AssetDatabase.AssetPathToGUID(target), Is.EqualTo(guid));
            Assert.That(AssetDatabase.LoadAssetAtPath<ClueDefinition>(result.Paths.Folder + "/Clues/Clue_Collision.asset"), Is.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<DialogueNode>(result.Paths.Folder + "/Dialogues/Clue_Collision_Examination.asset"), Is.Null);
        }

        [Test]
        public void PlacePrefabInOpenCrimeScenePreservesPrefabConnection()
        {
            var level = CreateBlankDefinition();
            var result = ScenarioGenerator.Generate(level);
            var prefab = ScenarioPrefabFactory.CreateClue(level, "Placed Note", "A clue.", true, true);
            Assert.Throws<InvalidOperationException>(() => ScenarioPrefabFactory.PlaceInCrimeScene(level, prefab, Vector3.zero));
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(result.Paths.Crime,
                UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                var position = new Vector3(0, 1, -1);
                var instance = ScenarioPrefabFactory.PlaceInCrimeScene(level, prefab, position);
                Assert.That(instance.scene, Is.EqualTo(scene));
                Assert.That(instance.transform.position, Is.EqualTo(position));
                Assert.That(instance.GetComponentInParent<CrimeSceneRoot>(), Is.Not.Null);
                Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(instance), Is.SameAs(prefab));
                Assert.That(scene.isDirty, Is.True);
                Assert.That(UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene), Is.True);
            }
            finally
            {
                Selection.activeObject = null;
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
            }
            Assert.That(ProjectValidation.ValidateLevelContent(level).ErrorCount, Is.Zero);
        }

        private static ClueDefinition[] LoadEvidence(string folder) =>
            AssetDatabase.FindAssets("t:ClueDefinition", new[] { folder + "/Clues" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<ClueDefinition>).ToArray();

        private LevelDefinition CreateBlankDefinition()
        {
            string name = "__ScenarioTest_" + Guid.NewGuid().ToString("N");
            string guid = AssetDatabase.CreateFolder(ScenarioPaths.ContentRoot, name);
            string folder = AssetDatabase.GUIDToAssetPath(guid);
            Assert.That(AssetDatabase.IsValidFolder(folder), Is.True);
            _testFolders.Add(folder);
            var level = ScriptableObject.CreateInstance<LevelDefinition>();
            level.name = name;
            AssetDatabase.CreateAsset(level, folder + "/Definition.asset");
            return level;
        }
    }
}
