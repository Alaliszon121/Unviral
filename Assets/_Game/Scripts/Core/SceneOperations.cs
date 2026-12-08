using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InvestigationGame
{
    internal static class SceneOperations
    {
        public static bool IsInBuild(string path) =>
            !string.IsNullOrWhiteSpace(path) && SceneUtility.GetBuildIndexByScenePath(path) >= 0;

        public static AsyncOperation TryLoad(string path, LoadSceneMode mode, out string error)
        {
            error = null;
            if (!IsInBuild(path))
            {
                error = $"Scene is not in the active build scene list: {path}";
                return null;
            }

            try
            {
                var operation = SceneManager.LoadSceneAsync(path, mode);
                if (operation == null)
                    error = $"Unity could not start loading {path}.";
                return operation;
            }
            catch (Exception exception)
            {
                error = $"Could not load {path}: {exception.Message}";
                return null;
            }
        }

        public static AsyncOperation TryUnload(Scene scene, out string error)
        {
            error = null;
            try
            {
                var operation = SceneManager.UnloadSceneAsync(scene);
                if (operation == null)
                    error = $"Unity could not start unloading {scene.path}.";
                return operation;
            }
            catch (Exception exception)
            {
                error = $"Could not unload {scene.path}: {exception.Message}";
                return null;
            }
        }
    }
}
