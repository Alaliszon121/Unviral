using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace InvestigationGame
{
    /// <summary>Visual-only layer: full-screen movie, world tablet and authored camera poses.</summary>
    public sealed class CinematicPresentation : MonoBehaviour
    {
        [SerializeField] private VideoPlayback playback;
        [SerializeField] private Camera apartmentCamera;
        [SerializeField] private Transform tabletPose;
        [SerializeField] private Transform friendPose;
        [SerializeField] private RawImage tabletScreen;
        [SerializeField] private Shader swirlShader;
        [SerializeField, Min(0)] private float swirlDuration = .65f;
        [SerializeField, Min(0)] private float tabletRevealDuration = .35f;
        [SerializeField, Min(0)] private float lookUpDuration = 1f;

        [SerializeField] private UiLayout layoutPrefab;
        [SerializeField] private Color movieTint = Color.white;
        [SerializeField] private Color tabletVideoTint = Color.white;
        [SerializeField] private Color tabletEmptyColor = new Color(.05f, .08f, .12f, 1f);
        private UiLayout _layout;
        private Color _emptyMovieColor;
        private Texture _caseFallbackArt, _defaultFallbackArt;
        private CanvasGroup _overlay;
        private RawImage _movie;
        private Text _fallback;
        private Material _material;
        private bool _visible;
        private bool _initialized;

        public bool IsConfigured => playback != null && playback.IsConfigured &&
            apartmentCamera != null && tabletPose != null && friendPose != null &&
            tabletScreen != null && swirlShader != null;
        public VideoPlayback Playback => playback;
        public bool OverlayVisible => _visible;
        public Texture TabletTexture => tabletScreen != null ? tabletScreen.texture : null;
        public Camera ApartmentCamera => apartmentCamera;
        public Transform FriendPose => friendPose;
        public Transform TabletPose => tabletPose;

        public bool IsBoundTo(GameObject content)
        {
            if (!IsConfigured || content == null) return false;
            Transform root = content.transform;
            return !transform.IsChildOf(root) && !playback.transform.IsChildOf(root) &&
                apartmentCamera.transform.IsChildOf(root) && tabletPose.IsChildOf(root) &&
                friendPose.IsChildOf(root) && tabletScreen.transform.IsChildOf(root);
        }

        public void Initialize()
        {
            if (_initialized) return;
            if (!IsConfigured)
                throw new InvalidOperationException("CinematicPresentation is missing Inspector references.");
            playback.Initialize();

            _layout = UiLayout.Spawn(transform, layoutPrefab, "CinematicOverlay");
            _overlay = _layout.Get<CanvasGroup>("overlay");
            _movie = _layout.Get<RawImage>("movie");
            _fallback = _layout.Get<Text>("status");
            _emptyMovieColor = _movie.color;
            _defaultFallbackArt = _movie.texture;
            // Clone the authored material so runtime progress never modifies the asset.
            _material = _movie.material != null && _movie.material.shader == swirlShader
                ? new Material(_movie.material) : new Material(swirlShader);
            _material.name = "Runtime cinematic swirl";
            _movie.material = _material;
            tabletScreen.raycastTarget = false;
            _initialized = true;
            Stop();
        }

        public void Open(VideoClip clip, bool returning, Texture fallbackArt = null)
        {
            // Start with a camera aimed at the physical tablet, concealed by the video.
            apartmentCamera.transform.SetPositionAndRotation(tabletPose.position, tabletPose.rotation);
            _caseFallbackArt = fallbackArt;
            playback.Begin(clip);
            _overlay.alpha = 1f;
            _material.SetFloat("_Twist", returning ? 1f : 0f);
            _overlay.gameObject.SetActive(true);
            _visible = true;
            RefreshFrame();
        }

        private void LateUpdate()
        {
            if (_initialized) RefreshFrame();
        }

        private void RefreshFrame()
        {
            Texture output = playback.HasFrame ? playback.Output :
                playback.State == VideoPlaybackState.Idle ? null :
                _caseFallbackArt != null ? _caseFallbackArt : _defaultFallbackArt;
            _movie.texture = output;
            _movie.color = output != null ? movieTint : _emptyMovieColor;
            tabletScreen.texture = output;
            tabletScreen.color = output != null ? tabletVideoTint : tabletEmptyColor;
            _fallback.text = playback.State switch
            {
                VideoPlaybackState.Preparing => _layout.Message("preparing"),
                VideoPlaybackState.Unavailable => _layout.Message("missing"),
                _ => ""
            };
        }

        public IEnumerator SwirlIntoCrime()
        {
            playback.Freeze();
            RefreshFrame();
            yield return Animate(swirlDuration, value => _material.SetFloat("_Twist", value));
        }

        public IEnumerator SwirlBack()
        {
            yield return Animate(swirlDuration, value => _material.SetFloat("_Twist", 1f - value));
        }

        public IEnumerator RevealTabletAndLookUp()
        {
            playback.Freeze();
            RefreshFrame();
            _material.SetFloat("_Twist", 0f);
            yield return Animate(tabletRevealDuration, value => _overlay.alpha = 1f - value);
            HideOverlay();
            Transform camera = apartmentCamera.transform;
            Vector3 start = camera.position;
            Quaternion rotation = camera.rotation;
            yield return Animate(lookUpDuration, value =>
            {
                camera.SetPositionAndRotation(Vector3.Lerp(start, friendPose.position, value),
                    Quaternion.Slerp(rotation, friendPose.rotation, value));
            });
            camera.SetPositionAndRotation(friendPose.position, friendPose.rotation);
        }

        private static IEnumerator Animate(float duration, Action<float> apply)
        {
            if (duration > 0f)
            {
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    apply(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
                    yield return null;
                }
            }
            apply(1f);
        }

        private void HideOverlay()
        {
            _visible = false;
            if (_overlay != null) _overlay.gameObject.SetActive(false);
        }

        public void Stop()
        {
            _caseFallbackArt = null;
            if (playback != null) playback.Stop();
            HideOverlay();
            if (_initialized) RefreshFrame();
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
