using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InvestigationGame
{
    /// <summary>Owns a single level run. Lives outside the apartment content hierarchy.</summary>
    public sealed class LevelDirector : MonoBehaviour
    {
        [SerializeField] private LevelDefinition level;
        [SerializeField] private string menuScenePath = "Assets/_Game/Scenes/MainMenu.unity";
        [SerializeField] private GameObject apartmentContent;
        [SerializeField] private InputModeRouter input;
        [SerializeField] private FadeOverlay fade;
        [SerializeField] private DialogueRunner dialogue;
        [SerializeField] private CinematicPresentation cinematics;

        private Scene _apartmentScene;
        private Scene _crimeScene;
        private bool _ready;
        private bool _busy;

        public LevelSession Session { get; private set; }
        public LevelPhase Phase { get; private set; } = LevelPhase.Initializing;
        public bool IsBusy => _busy;
        public bool IsReady => _ready;
        public string Error { get; private set; }
        public InputModeRouter Input => input;
        public DialogueRunner Dialogue => dialogue;
        public CinematicPresentation Cinematics => cinematics;
        public EndingDefinition SelectedEnding { get; private set; }
        public event Action Changed;

        private void Start()
        {
            _apartmentScene = gameObject.scene;
            try
            {
                ValidateConfiguration();
                input.Initialize();
                Session = new LevelSession(level);
                dialogue.Initialize(input);
                cinematics.Initialize();
                fade.SetImmediate(0f);
                apartmentContent.SetActive(true);
                cinematics.Open(level.IntroVideo, false, level.IntroFallbackArt);
                _ready = true;
                SetPhase(LevelPhase.IntroVideo);
            }
            catch (Exception exception)
            {
                Fail(exception.Message);
            }
        }

        private void ValidateConfiguration()
        {
            if (level == null || input == null || fade == null || !fade.IsConfigured || apartmentContent == null)
                throw new InvalidOperationException("LevelDirector is missing Inspector references.");
            if (dialogue == null || !dialogue.IsConfigured)
                throw new InvalidOperationException("LevelDirector needs a configured DialogueRunner. Assign the DialogueRunner and its view and voice source in the Inspector.");

            if (cinematics == null || !cinematics.IsConfigured)
                throw new InvalidOperationException("LevelDirector needs configured cinematics. Assign CinematicPresentation and its required references in the Inspector.");

            if (apartmentContent.scene != _apartmentScene ||
                transform.IsChildOf(apartmentContent.transform))
                throw new InvalidOperationException("Apartment content must be separate from LevelDirector.");

            if (!cinematics.IsBoundTo(apartmentContent))
                throw new InvalidOperationException("Cinematic player must be resident; camera, poses and tablet must belong to apartment content.");

            if (!string.Equals(level.ApartmentScenePath, _apartmentScene.path, StringComparison.Ordinal))
                throw new InvalidOperationException("LevelDefinition apartment path does not match this scene.");

            if (level.CrimeScenePath == level.ApartmentScenePath ||
                menuScenePath == level.ApartmentScenePath || menuScenePath == level.CrimeScenePath)
                throw new InvalidOperationException("Menu, apartment and crime scene must be distinct.");

            if (!SceneOperations.IsInBuild(level.CrimeScenePath) ||
                !SceneOperations.IsInBuild(menuScenePath))
                throw new InvalidOperationException("Add the crime scene and menu to the active Build Profile.");

            Scene existing = SceneManager.GetSceneByPath(level.CrimeScenePath);
            if (existing.IsValid() && existing.isLoaded)
                throw new InvalidOperationException("Start the apartment without the crime scene already open.");
        }

        private bool CanAccept(LevelPhase phase) =>
            _ready && !_busy && Error == null && Phase == phase;

        private void Update()
        {
            if (!_ready || _busy || Error != null)
                return;
            VideoPlaybackState video = cinematics.Playback.State;
            // A broken end video must not block the return to the menu.
            if (Phase == LevelPhase.EndVideo && video == VideoPlaybackState.Unavailable)
            {
                TryCompleteEndVideo();
                return;
            }
            if (video != VideoPlaybackState.Finished)
                return;
            if (Phase == LevelPhase.IntroVideo)
                TryCompleteIntro();
            else if (Phase == LevelPhase.OutroVideo)
                TryCompleteOutro();
            else if (Phase == LevelPhase.EndVideo)
                TryCompleteEndVideo();
        }

        public bool TryCompleteIntro()
        {
            if (!CanAccept(LevelPhase.IntroVideo))
                return false;
            Begin(LevelPhase.EnteringInvestigation, EnterInvestigation());
            return true;
        }

        public bool TryLeaveInvestigation()
        {
            if (!CanAccept(LevelPhase.Investigation) || input.Mode != InputMode.Exploration ||
                !Session.CanLeaveInvestigation)
                return false;
            Begin(LevelPhase.LeavingInvestigation, LeaveInvestigation());
            return true;
        }

        public bool TryCompleteOutro()
        {
            if (!CanAccept(LevelPhase.OutroVideo))
                return false;
            Begin(LevelPhase.OutroVideo, FinishOutro());
            return true;
        }

        private IEnumerator FinishOutro()
        {
            yield return cinematics.RevealTabletAndLookUp();
            FinishTransition(LevelPhase.Conversation);
            if (!dialogue.TryStart(level.FriendConversation, Session, level.FallbackFriendSpeaker,
                level.FallbackFriendText, () => TryCompleteConversation()))
                Fail("Could not start friend conversation.");
        }

        public bool TryCompleteConversation()
        {
            if (!CanAccept(LevelPhase.Conversation) || dialogue.IsRunning)
                return false;
            try
            {
                SelectedEnding = EndingResolver.Resolve(Session);
                SetPhase(LevelPhase.Consequences);
                if (!dialogue.TryStart(SelectedEnding != null ? SelectedEnding.Narration : null,
                    Session, SelectedEnding != null ? SelectedEnding.Title : level.FallbackEndingSpeaker,
                    level.FallbackEndingText, () => TryCompleteConsequences()))
                    Fail("Could not start ending narration.");
            }
            catch (Exception exception) { Fail(exception.Message); }
            return true;
        }

        public bool TryCompleteConsequences()
        {
            if (!CanAccept(LevelPhase.Consequences) || dialogue.IsRunning)
                return false;
            if (level.EndVideo == null)
            {
                Begin(LevelPhase.Completed, ReturnToMenu());
                return true;
            }
            cinematics.Open(level.EndVideo, false, level.OutroFallbackArt);
            SetPhase(LevelPhase.EndVideo);
            return true;
        }

        public bool TryCompleteEndVideo()
        {
            if (!CanAccept(LevelPhase.EndVideo))
                return false;
            Begin(LevelPhase.Completed, ReturnToMenu());
            return true;
        }

        /// <summary>Explicit abort/recovery path; deliberately separate from normal departure.</summary>
        public bool TryAbortToMenu()
        {
            if (_busy)
                return false;
            if (!SceneOperations.IsInBuild(menuScenePath))
            {
                Fail("Menu scene is missing from the active build scene list.");
                return false;
            }
            StopPresentation();
            if (Error != null)
            {
                // A configuration failure must not prevent a recovery load.
                _busy = true;
                Phase = LevelPhase.Completed;
                try { ApplyInput(); }
                catch (Exception exception) { Debug.LogException(exception, this); }
                NotifyChanged();
                try { StartCoroutine(GuardedRoutine.Run(ReturnToMenu(), TransitionFailed)); }
                catch (Exception exception) { TransitionFailed(exception); }
            }
            else
                Begin(LevelPhase.Completed, ReturnToMenu());
            return true;
        }

        private void Begin(LevelPhase transition, IEnumerator routine)
        {
            _busy = true; // Latch synchronously, before starting a coroutine.
            try
            {
                SetPhase(transition);
                StartCoroutine(GuardedRoutine.Run(routine, TransitionFailed));
            }
            catch (Exception exception) { TransitionFailed(exception); }
        }

        private IEnumerator EnterInvestigation()
        {
            yield return cinematics.SwirlIntoCrime();
            yield return fade.FadeTo(1f);
            cinematics.Stop();

            // Disable the apartment's cameras, lights and colliders BEFORE loading crime.
            apartmentContent.SetActive(false);
            var operation = SceneOperations.TryLoad(level.CrimeScenePath, LoadSceneMode.Additive, out string error);
            if (operation == null)
            {
                apartmentContent.SetActive(true);
                Fail(error);
                yield break;
            }

            yield return operation;
            _crimeScene = SceneManager.GetSceneByPath(level.CrimeScenePath);
            if (!_crimeScene.IsValid() || !_crimeScene.isLoaded)
            {
                apartmentContent.SetActive(true);
                Fail("Crime scene did not finish loading.");
                yield break;
            }

            if (!TryInitializeCrime(out error))
            {
                // Keep apartment off while crime remains loaded. Recovery loads menu in Single mode.
                Fail(error);
                yield break;
            }

            yield return fade.FadeTo(0f);
            FinishTransition(LevelPhase.Investigation);
        }

        private bool TryInitializeCrime(out string error)
        {
            try
            {
                if (SceneManager.GetActiveScene() != _crimeScene && !SceneManager.SetActiveScene(_crimeScene))
                    throw new InvalidOperationException("Could not activate the loaded crime scene.");

                CrimeSceneRoot entry = null;
                foreach (GameObject root in _crimeScene.GetRootGameObjects())
                {
                    var candidate = root.GetComponent<CrimeSceneRoot>();
                    if (candidate == null)
                        continue;
                    if (entry != null)
                        throw new InvalidOperationException("Crime scene contains multiple entry points.");
                    entry = candidate;
                }

                if (entry == null || !entry.gameObject.activeInHierarchy)
                    throw new InvalidOperationException("Crime scene needs one active root with CrimeSceneRoot.");

                entry.Initialize(this);
                error = null;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        private IEnumerator LeaveInvestigation()
        {
            yield return fade.FadeTo(1f);

            if (SceneManager.GetActiveScene() != _apartmentScene && !SceneManager.SetActiveScene(_apartmentScene))
            {
                Fail("Could not restore the apartment as the active scene.");
                yield break;
            }

            var operation = SceneOperations.TryUnload(_crimeScene, out string error);
            if (operation == null)
            {
                Fail(error);
                yield break;
            }

            yield return operation;
            // No crime cameras or colliders remain when the apartment becomes visible.
            _crimeScene = default;
            apartmentContent.SetActive(true);
            cinematics.Open(level.OutroVideo, true, level.OutroFallbackArt);
            // Briefly hold black for the first decoded frame, but never hide recovery
            // behind an indefinite decoder preparation.
            float revealDeadline = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < revealDeadline &&
                (cinematics.Playback.State == VideoPlaybackState.Preparing ||
                 (cinematics.Playback.State == VideoPlaybackState.Playing && !cinematics.Playback.HasFrame)))
                yield return null;
            yield return fade.FadeTo(0f);
            yield return cinematics.SwirlBack();
            FinishTransition(LevelPhase.OutroVideo);
        }

        private IEnumerator ReturnToMenu()
        {
            if (fade != null && fade.IsConfigured)
                yield return fade.FadeTo(1f);

            var operation = SceneOperations.TryLoad(menuScenePath, LoadSceneMode.Single, out string error);
            if (operation == null)
            {
                Fail(error);
                yield break;
            }

            // Single load destroys this director and any loaded crime scene.
            yield return operation;
        }

        private void FinishTransition(LevelPhase phase)
        {
            _busy = false;
            SetPhase(phase);
        }

        private void SetPhase(LevelPhase phase)
        {
            Phase = phase;
            ApplyInput();
            NotifyChanged();
        }

        private void ApplyInput()
        {
            if (input == null)
                return;

            // Only the exploration gameplay map is enabled during investigation.
            // CrimeSceneRoot owns temporary inspection and pause modes.
            if (_busy)
                input.SetMode(InputMode.Disabled, false, true);
            else if (Error != null)
                input.SetMode(InputMode.Menu, true, true);
            else
            {
                InputMode mode = Phase switch
                {
                    LevelPhase.Investigation => InputMode.Exploration,
                    LevelPhase.Conversation or LevelPhase.Consequences => InputMode.Dialogue,
                    LevelPhase.IntroVideo or LevelPhase.OutroVideo or LevelPhase.EndVideo
                        => InputMode.Cinematic,
                    _ => InputMode.Disabled
                };
                bool exploring = mode == InputMode.Exploration;
                input.SetMode(mode, !exploring, !exploring);
            }
        }

        private void TransitionFailed(Exception exception) => Fail(exception.Message);

        private void StopPresentation()
        {
            TryCleanup(() => { if (dialogue != null) dialogue.Stop(); });
            TryCleanup(() => { if (cinematics != null) cinematics.Stop(); });
        }

        private void TryCleanup(Action cleanup)
        {
            try { cleanup(); }
            catch (Exception exception) { Debug.LogWarning("Level recovery: " + exception.Message, this); }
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

        private void Fail(string message)
        {
            Error = message;
            _busy = false;
            StopPresentation();
            Debug.LogError($"Level flow failed: {message}", this);
            TryCleanup(() => { if (fade != null && fade.IsConfigured) fade.SetImmediate(0f); });
            // A misconfigured dependency must not suppress the recovery UI.
            TryCleanup(ApplyInput);
            NotifyChanged();
        }
    }
}
