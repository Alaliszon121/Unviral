using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using InvestigationGame.Editor;

namespace InvestigationGame.Tests
{
    public sealed class ProjectOrganizationTests
    {
        [Test]
        public void UiPresentersKeepOriginalMonoScriptIds()
        {
            const string root = "Assets/_Game/Scripts/UI/";
            var menu = AssetDatabase.LoadAssetAtPath<MonoScript>(root + "MainMenuView.cs");
            var cinematic = AssetDatabase.LoadAssetAtPath<MonoScript>(root + "CinematicControlsView.cs");
            Assert.That(menu, Is.Not.Null);
            Assert.That(cinematic, Is.Not.Null);
            Assert.That(menu.GetClass(), Is.EqualTo(typeof(MainMenuView)));
            Assert.That(cinematic.GetClass(), Is.EqualTo(typeof(CinematicControlsView)));
            Assert.That(AssetDatabase.AssetPathToGUID(root + "MainMenuView.cs"),
                Is.EqualTo("13ad42509fb76ad4193734e74ef0f71a"));
            Assert.That(AssetDatabase.AssetPathToGUID(root + "CinematicControlsView.cs"),
                Is.EqualTo("02b0b68cb072c9b40a67c350f740d101"));
            CollectionAssert.Contains(AssetDatabase.GetDependencies(ScenarioPaths.MenuPath, false),
                root + "MainMenuView.cs");
            CollectionAssert.Contains(AssetDatabase.GetDependencies(ScenarioPaths.ApartmentTemplate, false),
                root + "CinematicControlsView.cs");
        }

        [Test]
        public void SceneTemplatesAreAvailableAndIndependentOfAuthoredCases()
        {
            foreach (var path in new[] { ScenarioPaths.ApartmentTemplate, ScenarioPaths.CrimeTemplate,
                ScenarioPaths.TemplatesRoot + "/PrefabStaging.unity" })
            {
                Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(path), Is.Not.Null);
                foreach (string dependency in AssetDatabase.GetDependencies(path, true))
                    Assert.That(dependency.StartsWith(ScenarioPaths.ContentRoot + "/", StringComparison.Ordinal), Is.False,
                        "Scene templates must not depend on a specific case: " + dependency);
            }
            Assert.DoesNotThrow(EditableUiSetup.ValidateAssets);
        }
    }
}
