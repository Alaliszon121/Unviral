using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace InvestigationGame.Editor
{
    /// <summary>Records only newly created assets and one opted-in definition move.</summary>
    internal sealed class ScenarioAssetTransaction : IDisposable
    {
        private readonly List<string> _created = new();
        private readonly List<string> _folders = new();
        private readonly LevelDefinition _level;
        private readonly string _originalPath;
        private readonly string _originalJson;
        private bool _committed;
        private bool _definitionChanged;
        private bool _moved;

        public ScenarioAssetTransaction(LevelDefinition level)
        {
            _level = level;
            _originalPath = AssetDatabase.GetAssetPath(level);
            _originalJson = EditorJsonUtility.ToJson(level);
        }

        public void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            if (ScenarioPaths.Exists(path)) throw new IOException("Path is occupied: " + path);
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            string guid = AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
            string actual = AssetDatabase.GUIDToAssetPath(guid);
            if (!string.IsNullOrEmpty(actual)) _folders.Add(actual);
            if (actual != path || !AssetDatabase.IsValidFolder(path))
                throw new IOException("Could not create folder: " + path);
        }

        public void MoveDefinition(string destination)
        {
            if (destination == _originalPath) return;
            RequireFree(destination);
            string error = AssetDatabase.MoveAsset(_originalPath, destination);
            if (!string.IsNullOrEmpty(error)) throw new IOException(error);
            _moved = true;
        }

        public T Create<T>(string path, Action<T> configure) where T : ScriptableObject
        {
            RequireFree(path);
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = Path.GetFileNameWithoutExtension(path);
            try
            {
                configure(asset);
                // Track the path before creation in case Unity produces a partial asset.
                _created.Add(path);
                AssetDatabase.CreateAsset(asset, path);
                if (AssetDatabase.GetAssetPath(asset) != path) throw new IOException("Could not create " + path);
                AssetDatabase.SaveAssetIfDirty(asset);
                return asset;
            }
            finally
            {
                if (!EditorUtility.IsPersistent(asset)) Object.DestroyImmediate(asset);
            }
        }

        public GameObject CreatePrefab(string path, GameObject root)
        {
            RequireFree(path);
            _created.Add(path);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            if (prefab == null || AssetDatabase.GetAssetPath(prefab) != path)
                throw new IOException("Could not create prefab: " + path);
            return prefab;
        }

        public void CopyScene(string source, string destination)
        {
            RequireFree(destination);
            _created.Add(destination);
            if (!AssetDatabase.CopyAsset(source, destination) ||
                AssetDatabase.LoadAssetAtPath<SceneAsset>(destination) == null)
                throw new IOException("Could not copy scene: " + destination);
        }

        public void MarkDefinitionChanged() => _definitionChanged = true;
        public void Commit() => _committed = true;

        private static void RequireFree(string path)
        {
            if (ScenarioPaths.Exists(path)) throw new IOException("Will not overwrite existing asset: " + path);
        }

        public void Dispose()
        {
            if (_committed) return;
            bool definitionRestored = true;
            try
            {
                if (_definitionChanged)
                {
                    EditorJsonUtility.FromJsonOverwrite(_originalJson, _level);
                    EditorUtility.SetDirty(_level);
                    AssetDatabase.SaveAssetIfDirty(_level);
                }
                if (_moved)
                {
                    string current = AssetDatabase.GetAssetPath(_level);
                    string error = AssetDatabase.MoveAsset(current, _originalPath);
                    if (!string.IsNullOrEmpty(error)) throw new IOException(error);
                }
            }
            catch (Exception exception)
            {
                definitionRestored = false;
                Debug.LogError("Scenario rollback could not restore the definition. Generated files were retained for recovery: " + exception.Message);
            }

            // Never destroy new assets if the definition could still reference them.
            if (!definitionRestored) return;
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                try
                {
                    if (ScenarioPaths.Exists(_created[i]) && !AssetDatabase.DeleteAsset(_created[i]))
                        Debug.LogWarning("Could not remove generated file: " + _created[i]);
                }
                catch (Exception exception) { Debug.LogWarning("Rollback file: " + exception.Message); }
            }
            for (int i = _folders.Count - 1; i >= 0; i--)
            {
                try
                {
                    // Do not delete any folder containing an unrelated or user-authored file.
                    if (Directory.Exists(_folders[i]) && !Directory.EnumerateFileSystemEntries(_folders[i]).Any())
                        AssetDatabase.DeleteAsset(_folders[i]);
                }
                catch (Exception exception) { Debug.LogWarning("Rollback folder: " + exception.Message); }
            }
        }
    }
}
