using System;
using System.IO;
using System.Linq;
using UnityEditor;

namespace InvestigationGame.Editor
{
    /// <summary>Deterministic, collision-safe paths for one case; independent of editor UI.</summary>
    public sealed class ScenarioPaths
    {
        public const string ContentRoot = "Assets/_Game/Content";
        public const string MenuPath = "Assets/_Game/Scenes/MainMenu.unity";
        public const string TemplatesRoot = "Assets/_Game/Editor/Scenarios/Templates";
        public const string ApartmentTemplate = TemplatesRoot + "/ApartmentTemplate.unity";
        public const string CrimeTemplate = TemplatesRoot + "/CrimeSceneTemplate.unity";
        public static readonly string[] Subfolders = { "Clues", "Dialogues", "Endings", "Items", "Scenes", "Art", "Audio", "Video", "Prefabs" };

        public string OriginalDefinition { get; }
        public string Folder { get; }
        public string Definition => Folder + "/" + Path.GetFileName(OriginalDefinition);
        public string Apartment => Folder + "/Scenes/Apartment.unity";
        public string Crime => Folder + "/Scenes/CrimeScene.unity";
        public bool NeedsMove => !string.Equals(OriginalDefinition, Definition, StringComparison.Ordinal);

        private ScenarioPaths(string original, string folder)
        {
            OriginalDefinition = original;
            Folder = folder;
        }

        public static ScenarioPaths ForAsset(string assetPath, Func<string, bool> exists)
        {
            if (string.IsNullOrWhiteSpace(assetPath) || !assetPath.StartsWith("Assets/", StringComparison.Ordinal) ||
                !assetPath.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Select a saved LevelDefinition in Assets.", nameof(assetPath));
            if (exists == null) throw new ArgumentNullException(nameof(exists));
            string parent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            string prefix = ContentRoot + "/";
            // A definition already directly inside Content/<case> stays where it is.
            if (parent != null && parent.StartsWith(prefix, StringComparison.Ordinal) &&
                !parent.Substring(prefix.Length).Contains("/"))
                return new ScenarioPaths(assetPath, parent);

            string stem = Path.GetFileNameWithoutExtension(assetPath);
            // Case folder names are readable and safe for build paths across operating systems.
            stem = new string(stem.Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_').ToArray());
            if (string.IsNullOrEmpty(stem) || stem.All(c => c == '_' || c == '-')) stem = "Scenario";
            if (stem.Length > 60) stem = stem.Substring(0, 60);
            string folder = prefix + stem;
            for (int suffix = 2; exists(folder); suffix++)
                folder = prefix + stem + "_" + suffix;
            return new ScenarioPaths(assetPath, folder);
        }

        internal static bool Exists(string path) =>
            File.Exists(path) || File.Exists(path + ".meta") || Directory.Exists(path) || AssetDatabase.LoadMainAssetAtPath(path) != null;
    }
}
