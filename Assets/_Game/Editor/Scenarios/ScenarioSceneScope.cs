using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InvestigationGame.Editor
{
    /// <summary>Lease a saved scene without closing or replacing any user scene.</summary>
    internal sealed class ScenarioSceneScope : IDisposable
    {
        private readonly bool _opened;
        private readonly Scene _previousActive;
        public Scene Scene { get; }

        public ScenarioSceneScope(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                throw new InvalidOperationException("Scene asset missing: " + path);
            _previousActive = SceneManager.GetActiveScene();
            var existing = SceneManager.GetSceneByPath(path);
            if (existing.IsValid() && existing.isLoaded)
            {
                if (existing.isDirty) throw new InvalidOperationException("Save the open scene first: " + path);
                Scene = existing;
                _opened = false;
            }
            else
            {
                // An unloaded scene entry in a multi-scene setup must not be removed/reordered.
                if (existing.IsValid())
                    throw new InvalidOperationException("Load or remove the unloaded scene entry before authoring: " + path);
                Scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                _opened = true;
            }
            if (!Scene.IsValid() || !Scene.isLoaded)
                throw new InvalidOperationException("Could not load: " + path);
        }

        public T RequireOne<T>() where T : Component
        {
            var matches = Scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
            if (matches.Length != 1)
                throw new InvalidOperationException($"{Scene.path}: expected exactly one {typeof(T).Name}; found {matches.Length}.");
            return matches[0];
        }

        public void Save()
        {
            EditorSceneManager.MarkSceneDirty(Scene);
            if (!EditorSceneManager.SaveScene(Scene))
                throw new InvalidOperationException("Could not save: " + Scene.path);
        }

        public void Dispose()
        {
            // Restore the user's pre-existing active scene before closing our temporary lease.
            try
            {
                if (_previousActive.IsValid() && _previousActive.isLoaded && SceneManager.GetActiveScene() != _previousActive &&
                    !SceneManager.SetActiveScene(_previousActive))
                    Debug.LogWarning("Could not restore the previously active scene.");
            }
            finally
            {
                if (_opened && Scene.IsValid() && Scene.isLoaded && !EditorSceneManager.CloseScene(Scene, true))
                    Debug.LogWarning("Could not close the temporary editor scene: " + Scene.path);
            }
        }
    }
}
