using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InvestigationGame
{
    public sealed class LevelMenuController : MonoBehaviour
    {
        [SerializeField] private LevelDefinition[] levels = Array.Empty<LevelDefinition>();
        [SerializeField] private InputModeRouter input;
        [SerializeField] private FadeOverlay fade;

        public IReadOnlyList<LevelDefinition> Levels => levels ?? Array.Empty<LevelDefinition>();
        public bool IsBusy { get; private set; }
        public string Error { get; private set; }
        public event Action Changed;

        private void Start()
        {
            try
            {
                if (input == null || fade == null || !fade.IsConfigured)
                    throw new InvalidOperationException("Menu controller is missing Inspector references.");
                input.SetMode(InputMode.Menu, true, true);
                fade.SetImmediate(0f);
            }
            catch (Exception exception)
            {
                SetError(exception.Message);
            }
        }

        public bool TryStartLevel(LevelDefinition level)
        {
            if (IsBusy || input == null || fade == null || !fade.IsConfigured ||
                level == null || levels == null || Array.IndexOf(levels, level) < 0)
                return false;

            if (level.ApartmentScenePath == gameObject.scene.path ||
                level.CrimeScenePath == gameObject.scene.path ||
                level.ApartmentScenePath == level.CrimeScenePath ||
                !SceneOperations.IsInBuild(level.ApartmentScenePath) ||
                !SceneOperations.IsInBuild(level.CrimeScenePath))
            {
                SetError($"Invalid scene configuration for {level.DisplayName}. Check Build Profiles.");
                return false;
            }

            Error = null;
            IsBusy = true;
            try
            {
                input.SetMode(InputMode.Disabled, false, true);
                NotifyChanged();
                StartCoroutine(GuardedRoutine.Run(LoadLevel(level), exception => SetError(exception.Message)));
                return true;
            }
            catch (Exception exception)
            {
                SetError(exception.Message);
                return false;
            }
        }

        private IEnumerator LoadLevel(LevelDefinition level)
        {
            yield return fade.FadeTo(1f);
            var operation = SceneOperations.TryLoad(level.ApartmentScenePath, LoadSceneMode.Single, out string error);
            if (operation == null)
            {
                SetError(error);
                yield break;
            }
            yield return operation;
        }

        private void NotifyChanged()
        {
            if (Changed == null) return;
            foreach (Action listener in Changed.GetInvocationList())
            {
                try { listener(); }
                catch (Exception exception) { Debug.LogException(exception, this); }
            }
        }

        private void SetError(string message)
        {
            Error = message;
            IsBusy = false;
            Debug.LogError(message, this);
            try { if (fade != null && fade.IsConfigured) fade.SetImmediate(0f); }
            catch (Exception exception) { Debug.LogWarning("Menu recovery: " + exception.Message, this); }
            if (input != null)
            {
                try { input.SetMode(InputMode.Menu, true, true); }
                catch (Exception exception) { Debug.LogException(exception, this); }
            }
            NotifyChanged();
        }
    }
}
