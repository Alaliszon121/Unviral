using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InvestigationGame.Editor
{
    public static class ScenarioRegistration
    {
        /// <summary>Keep unrelated scenes and order; MainMenu first, enable this case, no duplicate targets.</summary>
        public static EditorBuildSettingsScene[] MergeBuildScenes(IEnumerable<EditorBuildSettingsScene> original,
            string apartment, string crime)
        {
            if (string.IsNullOrWhiteSpace(apartment) || string.IsNullOrWhiteSpace(crime) ||
                apartment == crime || apartment == ScenarioPaths.MenuPath || crime == ScenarioPaths.MenuPath)
                throw new ArgumentException("The case requires two distinct valid scene paths.");
            var result = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenarioPaths.MenuPath, true) };
            var targets = new HashSet<string>(StringComparer.Ordinal) { apartment, crime };
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var scene in original)
            {
                if (scene.path == ScenarioPaths.MenuPath) continue;
                if (targets.Contains(scene.path))
                {
                    if (seen.Add(scene.path)) result.Add(new EditorBuildSettingsScene(scene.path, true));
                }
                else result.Add(new EditorBuildSettingsScene(scene.path, scene.enabled));
            }
            foreach (var path in new[] { apartment, crime })
                if (seen.Add(path)) result.Add(new EditorBuildSettingsScene(path, true));
            return result.ToArray();
        }

        public static bool TryRegister(LevelDefinition level, out string error)
        {
            error = null;
            try
            {
                ScenarioGenerator.RequireEditMode();
                if (level == null || string.IsNullOrWhiteSpace(level.ApartmentScenePath) ||
                    string.IsNullOrWhiteSpace(level.CrimeScenePath) ||
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(level.ApartmentScenePath) == null ||
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(level.CrimeScenePath) == null)
                    throw new InvalidOperationException("Generate or assign both saved case scenes first.");

                // Validate this case only, not unrelated work-in-progress cases.
                RequireSavedCaseScenes(level);
                AssetDatabase.SaveAssetIfDirty(level);
                var report = ProjectValidation.ValidateLevelContent(level);
                if (report.ErrorCount > 0)
                    throw new InvalidOperationException("Correct case validation errors before registering:\n" +
                        string.Join("\n", report.Issues.Where(issue => issue.Severity == ValidationSeverity.Error)));

                using var menuScene = new ScenarioSceneScope(ScenarioPaths.MenuPath);
                var menu = menuScene.RequireOne<LevelMenuController>();
                if (!menu.enabled || !menu.gameObject.activeInHierarchy)
                    throw new InvalidOperationException("MainMenu's LevelMenuController is not active.");
                var previous = menu.Levels.ToArray();
                var before = EditorBuildSettings.scenes
                    .Select(scene => new EditorBuildSettingsScene(scene.path, scene.enabled)).ToArray();
                var after = MergeBuildScenes(before, level.ApartmentScenePath, level.CrimeScenePath);
                bool menuChanged = false, buildChanged = false;
                try
                {
                    if (!previous.Contains(level))
                    {
                        menuChanged = true;
                        AssignLevels(menu, previous.Concat(new[] { level }).ToArray());
                        menuScene.Save();
                    }
                    if (!SameScenes(before, after))
                    {
                        buildChanged = true;
                        EditorBuildSettings.scenes = after;
                    }
                    if (!SameScenes(EditorBuildSettings.scenes, after))
                        throw new InvalidOperationException("Unity did not apply the active Build Profile scene list.");
                }
                catch
                {
                    if (buildChanged)
                    {
                        try { EditorBuildSettings.scenes = before; }
                        catch (Exception exception) { Debug.LogError("Build list rollback: " + exception.Message); }
                    }
                    if (menuChanged)
                    {
                        try { AssignLevels(menu, previous); menuScene.Save(); }
                        catch (Exception exception) { Debug.LogError("Menu registration rollback: " + exception.Message); }
                    }
                    throw;
                }
                return true;
            }
            catch (Exception exception)
            {
                // Registration is deliberately separate from asset creation. A failed menu or
                // profile write never deletes an already generated case.
                error = exception.Message;
                return false;
            }
        }

        public static void RequireSavedCaseScenes(LevelDefinition level)
        {
            foreach (string path in new[] { level.ApartmentScenePath, level.CrimeScenePath })
            {
                if (string.IsNullOrWhiteSpace(path)) continue;
                var scene = SceneManager.GetSceneByPath(path);
                if (scene.IsValid() && scene.isLoaded && scene.isDirty)
                    throw new InvalidOperationException("Save the case scene first: " + path);
            }
        }

        private static bool SameScenes(IReadOnlyList<EditorBuildSettingsScene> first, IReadOnlyList<EditorBuildSettingsScene> second) =>
            first.Count == second.Count && first.Zip(second, (a, b) => a.path == b.path && a.enabled == b.enabled).All(equal => equal);

        private static void AssignLevels(LevelMenuController menu, LevelDefinition[] levels) =>
            ScenarioStarterContent.Edit(menu, data =>
            {
                var property = data.FindProperty("levels");
                property.arraySize = levels.Length;
                for (int i = 0; i < levels.Length; i++)
                    property.GetArrayElementAtIndex(i).objectReferenceValue = levels[i];
            });
    }
}
