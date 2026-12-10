using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine.UI;

namespace InvestigationGame
{
    /// <summary>Small cinematic controls and setup-error recovery; never plays media itself.</summary>
    [MovedFrom(true, "InvestigationGame", "InvestigationGame.Runtime", "PlaceholderLevelView")]
    public sealed class CinematicControlsView : MonoBehaviour
    {
        [SerializeField] private LevelDirector director;
        [SerializeField] private UiLayout layoutPrefab;
        private UiLayout _layout;

        private GameObject _panel;
        private Text _status;
        private Button _advance;
        private Text _advanceText;
        private Button _abort;
        private VideoPlaybackState? _lastVideoState;

        private void Start()
        {
            _layout = UiLayout.Spawn(transform, layoutPrefab, "CinematicControls");
            _panel = _layout.Get<GameObject>("panel");
            _status = _layout.Get<Text>("status");
            _advance = _layout.Get<Button>("advance");
            _advanceText = _layout.Get<Text>("advanceLabel");
            _abort = _layout.Get<Button>("abort");
            _advance.onClick.AddListener(Advance);
            _abort.onClick.AddListener(() => director.TryAbortToMenu());
            director.Changed += Refresh;
            Refresh();
        }

        private bool IsVideoPhase => director.Phase == LevelPhase.IntroVideo ||
            director.Phase == LevelPhase.OutroVideo || director.Phase == LevelPhase.EndVideo;

        private void Refresh()
        {
            bool error = director.Error != null;
            bool showVideo = director.IsReady && !director.IsBusy && IsVideoPhase && !error;
            _panel.SetActive(error || showVideo);
            if (error)
            {
                _status.text = _layout.Message("error").Replace("{error}", director.Error);
                _advance.gameObject.SetActive(false);
                _abort.interactable = !director.IsBusy;
                return;
            }
            if (!showVideo) return;

            var video = director.Cinematics.Playback;
            _lastVideoState = video.State;
            bool missing = video.State == VideoPlaybackState.Unavailable;
            _status.text = missing
                ? _layout.Message("missing").Replace("{error}", video.Failure ?? "")
                : video.State == VideoPlaybackState.Preparing ? _layout.Message("loading") : _layout.Message("playing");
            _advance.gameObject.SetActive(true);
            _advanceText.text = missing && director.Phase != LevelPhase.EndVideo
                ? director.Phase == LevelPhase.IntroVideo ? _layout.Message("enter") : _layout.Message("friend")
                : _layout.Message("skip");
            _abort.interactable = true;
        }

        private void Advance()
        {
            if (director.Phase == LevelPhase.IntroVideo) director.TryCompleteIntro();
            else if (director.Phase == LevelPhase.OutroVideo) director.TryCompleteOutro();
            else if (director.Phase == LevelPhase.EndVideo) director.TryCompleteEndVideo();
        }

        private void Update()
        {
            if (!director.IsReady || director.IsBusy || director.Error != null || !IsVideoPhase)
                return;
            if (_lastVideoState != director.Cinematics.Playback.State)
                Refresh();
            if (director.Input.Mode == InputMode.Cinematic &&
                director.Input.FindGameplayAction("Skip")?.WasPressedThisFrame() == true)
                Advance();
        }

        private void OnDestroy()
        {
            if (director != null) director.Changed -= Refresh;
        }
    }
}
