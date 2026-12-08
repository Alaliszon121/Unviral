using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace InvestigationGame.Editor
{
    public sealed class ScenarioGenerationResult
    {
        public ScenarioPaths Paths { get; }
        public LevelValidationReport Validation { get; }

        internal ScenarioGenerationResult(ScenarioPaths paths, LevelValidationReport validation)
        {
            Paths = paths;
            Validation = validation;
        }
    }

    public static class ScenarioGenerator
    {
        public static bool IsUnconfigured(LevelDefinition level) =>
            level != null && string.IsNullOrWhiteSpace(level.ApartmentScenePath) &&
            string.IsNullOrWhiteSpace(level.CrimeScenePath);

        public static string ReadinessError(LevelDefinition level)
        {
            if (level == null || !EditorUtility.IsPersistent(level) ||
                !AssetDatabase.IsMainAsset(level))
                return "Save a standalone LevelDefinition asset first.";
            if (!IsUnconfigured(level))
                return "Scene paths are already assigned. Existing levels are never regenerated.";
            if (level.FriendConversation != null || level.Endings.Count > 0 || level.FallbackEnding != null)
                return "The generator expects empty narrative slots. Existing authored narrative is never overwritten.";
            if (level.MinimumClues > 3)
                return "The starter scenario has three qualifying clues. Set Minimum Clues to 1–3, then increase it after adding evidence.";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenarioPaths.ApartmentTemplate) == null ||
                AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenarioPaths.CrimeTemplate) == null)
                return "Missing scenario scene templates. Restore the editor templates from version control.";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenarioPaths.TemplatesRoot + "/PrefabStaging.unity") == null)
                return "Missing prefab staging scene. Restore the editor templates from version control.";
            return null;
        }

        public static ScenarioPaths Plan(LevelDefinition level) =>
            ScenarioPaths.ForAsset(AssetDatabase.GetAssetPath(level), ScenarioPaths.Exists);

        public static void RequireEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                PrefabStageUtility.GetCurrentPrefabStage() != null ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Exit Play/Prefab Mode and wait for compilation/import before creating a scenario.");
        }

        /// <summary>Generates and validates a case without changing MainMenu or the Build Profile.</summary>
        public static ScenarioGenerationResult Generate(LevelDefinition level)
        {
            RequireEditMode();
            string problem = ReadinessError(level);
            if (problem != null) throw new InvalidOperationException(problem);
            var paths = Plan(level);
            if (AssetDatabase.IsValidFolder(paths.Folder))
            {
                var other = AssetDatabase.FindAssets("t:LevelDefinition", new[] { paths.Folder })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Select(AssetDatabase.LoadAssetAtPath<LevelDefinition>)
                    .Any(asset => asset != null && asset != level);
                if (other) throw new InvalidOperationException("This case folder already belongs to another LevelDefinition.");
            }
            if (ScenarioPaths.Exists(paths.Apartment) || ScenarioPaths.Exists(paths.Crime))
                throw new InvalidOperationException("The destination already contains a scene. Nothing will be overwritten.");

            using var transaction = new ScenarioAssetTransaction(level);
            transaction.EnsureFolder(paths.Folder);
            foreach (string folder in ScenarioPaths.Subfolders)
                transaction.EnsureFolder(paths.Folder + "/" + folder);
            transaction.MoveDefinition(paths.Definition);

            var content = ScenarioStarterContent.Create(paths, transaction);
            transaction.CopyScene(ScenarioPaths.ApartmentTemplate, paths.Apartment);
            transaction.CopyScene(ScenarioPaths.CrimeTemplate, paths.Crime);
            using (var apartment = new ScenarioSceneScope(paths.Apartment))
            {
                var director = apartment.RequireOne<LevelDirector>();
                ScenarioStarterContent.SetReference(director, "level", level);
                apartment.Save();
            }
            using (var crime = new ScenarioSceneScope(paths.Crime))
            {
                ScenarioStarterScene.Populate(crime, paths, transaction, content);
                crime.Save();
            }

            // Keep user-authored media. Empty intro/outro slots use the existing fallback.
            transaction.MarkDefinitionChanged();
            ScenarioStarterContent.Edit(level, data =>
            {
                data.FindProperty("apartmentScenePath").stringValue = paths.Apartment;
                data.FindProperty("crimeScenePath").stringValue = paths.Crime;
                data.FindProperty("friendConversation").objectReferenceValue = content.Friend;
                var endings = data.FindProperty("endings");
                endings.arraySize = content.Endings.Length;
                for (int i = 0; i < content.Endings.Length; i++)
                    endings.GetArrayElementAtIndex(i).objectReferenceValue = content.Endings[i];
                data.FindProperty("fallbackEnding").objectReferenceValue = content.Fallback;
            });
            AssetDatabase.SaveAssetIfDirty(level);

            // Validate the actual saved cloned scenes, with scene-local wiring and narrative assets.
            var report = ProjectValidation.ValidateLevelContent(level);
            if (report.ErrorCount != 0)
                throw new InvalidOperationException("Generated case failed validation:\n" +
                    string.Join("\n", report.Issues.Where(issue => issue.Severity == ValidationSeverity.Error)));
            transaction.Commit();
            return new ScenarioGenerationResult(paths, report);
        }
    }
}
