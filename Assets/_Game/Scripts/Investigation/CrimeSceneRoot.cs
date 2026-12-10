using System;
using UnityEngine;

namespace InvestigationGame
{
    /// <summary>Composition root and local interaction modes of a single crime scene.</summary>
    public sealed class CrimeSceneRoot : MonoBehaviour
    {
        [SerializeField] private FirstPersonController player;
        [SerializeField] private PlayerInteractor interactor;
        [SerializeField] private InvestigationHud hud;
        [SerializeField] private InspectionPresenter inspection;
        [Tooltip("Optional scene-specific world-space teacher hint layout.")]
        [SerializeField] private UiLayout teacherBannerPrefab;

        private LevelDirector _director;
        private bool _inspecting;
        private bool _paused;
        private int _inspectionClosedFrame = -1;

        public LevelSession Session { get; private set; }
        public PlayerInteractor Interactor => interactor;
        public InspectionPresenter Inspection => inspection;
        public bool IsInspecting => _inspecting;
        public bool IsPaused => _paused;

        private bool InInvestigation => _director != null && _director.IsReady &&
            _director.Error == null && !_director.IsBusy && _director.Phase == LevelPhase.Investigation;

        public void Initialize(LevelDirector director)
        {
            if (director == null)
                throw new ArgumentNullException(nameof(director));
            if (Session != null)
                throw new InvalidOperationException("Crime scene has already been initialized.");

            if (player == null || interactor == null || hud == null)
                throw new InvalidOperationException("CrimeSceneRoot needs Player, Interactor and Hud references. Assign the required references in the CrimeSceneRoot Inspector.");

            if (inspection == null)
                throw new InvalidOperationException("CrimeSceneRoot needs an InspectionPresenter. Assign the InspectionPresenter in the CrimeSceneRoot Inspector.");
            Session = director.Session ?? throw new InvalidOperationException("Missing level session.");
            _director = director;
            var context = new InteractionContext(Session, TryInspect, director.TryLeaveInvestigation, hud.Notify);
            player.Initialize(director.Input);
            inspection.Initialize(interactor.ViewCamera, director.Input);
            hud.Initialize(Session, () => TryResume(), () => director.TryAbortToMenu());
            interactor.Initialize(director.Input, context, hud);
            if (TeacherClueBanner.ShowHints)
            {
                foreach (var root in gameObject.scene.GetRootGameObjects())
                    foreach (var clue in root.GetComponentsInChildren<ClueInteractable>(true))
                        if (clue.Definition != null)
                        {
                            var layout = UiLayout.Spawn(transform, teacherBannerPrefab, "TeacherClueBanner");
                            layout.gameObject.AddComponent<TeacherClueBanner>().Initialize(clue, interactor.ViewCamera, layout);
                        }
            }
            _director.Changed += RefreshVisibility;
            RefreshVisibility();
        }

        private void RefreshVisibility()
        {
            if (!InInvestigation && _inspecting)
                FinishInspection();
            hud.SetVisible(InInvestigation);
        }

        private bool TryInspect(ClueInteractable target, string text)
        {
            if (!InInvestigation || _paused || _inspecting || target == null || target.Definition == null ||
                _director.Input.Mode != InputMode.Exploration || _director.Dialogue.IsRunning)
                return false;

            _inspecting = true;
            bool hasVisual = inspection.TryOpen(target);
            if (!hasVisual)
            {
                if (target.FacePlayer)
                {
                   GameObject Player = GameObject.FindWithTag("Player");
                   if (Player != null)
                   {
                       target.transform.rotation = (Player.transform.rotation * Quaternion.Euler(0.0f, 180.0f, 0.0f));
                   }
                }
            }
            var clue = target.Definition;
            Session.DiscoverClue(clue); // repeat inspections never duplicate evidence
            hud.SetInspecting(true, hasVisual);
            try
            {
                if (_director.Dialogue.TryStart(clue.Dialogue, Session, clue.DisplayName,
                    text, FinishInspection, allowCancel: true, inputMode: InputMode.Inspection))
                    return true;
            }
            catch (Exception exception)
            {
                _director.Dialogue.Stop();
                Debug.LogWarning("Could not play evidence dialogue: " + exception.Message, this);
            }

            FinishInspection();
            hud.Notify("Could not play evidence dialogue.");
            return false;
        }

        public bool TryCloseInspection()
        {
            return InInvestigation && _inspecting && _director.Dialogue.TryCancel();
        }

        private void FinishInspection()
        {
            _inspecting = false;
            _inspectionClosedFrame = Time.frameCount;
            inspection.Close();
            hud.SetInspecting(false);
            if (InInvestigation)
                _director.Input.SetMode(InputMode.Exploration, false, false);
        }

        public bool TryPause()
        {
            if (!InInvestigation || _inspecting || _paused ||
                _director.Input.Mode != InputMode.Exploration)
                return false;

            _paused = true;
            _director.Input.SetMode(InputMode.Menu, true, true);
            hud.SetPaused(true);
            return true;
        }

        public bool TryResume()
        {
            if (!InInvestigation || !_paused)
                return false;

            _paused = false;
            hud.SetPaused(false);
            _director.Input.SetMode(InputMode.Exploration, false, false);
            return true;
        }

        private void Update()
        {
            if (!InInvestigation)
                return;

            var input = _director.Input;
            // DialogueRunner exclusively owns Advance/Close while inspecting.
            if (_inspecting || Time.frameCount == _inspectionClosedFrame)
                return;

            if (!_paused && input.FindGameplayAction("Pause")?.WasPressedThisFrame() == true)
                TryPause();
        }

        private void OnDisable()
        {
            if (!_inspecting) return;
            if (_director != null && _director.Dialogue != null)
                _director.Dialogue.Stop();
            if (inspection != null) inspection.Close();
            _inspecting = false;
            if (hud != null) hud.SetInspecting(false);
            if (InInvestigation) _director.Input.SetMode(InputMode.Exploration, false, false);
        }

        private void OnDestroy()
        {
            if (_director != null)
                _director.Changed -= RefreshVisibility;
        }
    }
}
