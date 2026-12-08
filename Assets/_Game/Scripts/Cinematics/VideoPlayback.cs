using System;
using UnityEngine;
using UnityEngine.Video;

namespace InvestigationGame
{
    public enum VideoPlaybackState { Idle, Preparing, Playing, Finished, Unavailable }

    /// <summary>Owns a single local VideoClip decoder and its render targets.</summary>
    [RequireComponent(typeof(VideoPlayer))]
    public sealed class VideoPlayback : MonoBehaviour
    {
        [SerializeField] private VideoPlayer player;
        [SerializeField] private AudioSource audioSource;
        [SerializeField, Min(1)] private float prepareTimeout = 10f;
        [SerializeField, Min(1)] private float stallTimeout = 8f;

        private RenderTexture _target;
        private RenderTexture _held;
        private float _deadline;
        private float _lastProgress;
        private double _lastTime;
        private bool _hasHeldFrame;
        private bool _decodedFrame;

        public bool IsConfigured => player != null && audioSource != null;
        public VideoPlaybackState State { get; private set; }
        public string Failure { get; private set; }
        public bool HasFrame => _hasHeldFrame ||
            (State == VideoPlaybackState.Playing && player != null && (_decodedFrame || player.frame >= 0));
        public Texture Output => _hasHeldFrame ? _held : _target;
        public bool DecoderActive => player != null && (player.isPlaying || player.isPrepared);

        public void Initialize()
        {
            if (!IsConfigured)
                throw new InvalidOperationException("VideoPlayback needs a VideoPlayer and AudioSource.");
            if (_target != null)
                return;
            _target = CreateTarget("Cinematic video");
            _held = CreateTarget("Cinematic still");
            player.playOnAwake = false;
            player.isLooping = false;
            player.waitForFirstFrame = true;
            player.skipOnDrop = true;
            player.source = VideoSource.VideoClip;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.aspectRatio = VideoAspectRatio.FitInside;
            player.targetTexture = _target;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;
            player.loopPointReached += OnFinished;
            player.errorReceived += OnError;
        }

        private static RenderTexture CreateTarget(string label)
        {
            var texture = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32)
            {
                name = label, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            texture.Create();
            Clear(texture);
            return texture;
        }

        private static void Clear(RenderTexture texture)
        {
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = texture;
                GL.Clear(false, true, Color.black);
            }
            finally { RenderTexture.active = previous; }
        }

        public void Begin(VideoClip clip)
        {
            Initialize();
            Stop();
            if (clip == null)
            {
                State = VideoPlaybackState.Unavailable;
                Failure = "No video assigned.";
                return;
            }
            try
            {
                player.clip = clip;
                // Game videos use the first audio track; silent clips need no track.
                player.controlledAudioTrackCount = (ushort)(clip.audioTrackCount > 0 ? 1 : 0);
                if (clip.audioTrackCount > 0)
                {
                    player.EnableAudioTrack(0, true);
                    player.SetTargetAudioSource(0, audioSource);
                }
                State = VideoPlaybackState.Preparing;
                _deadline = Time.realtimeSinceStartup + Mathf.Max(1f, prepareTimeout);
                player.Prepare();
            }
            catch (Exception exception)
            {
                Unavailable(exception.Message);
            }
        }

        private void Update()
        {
            if (State == VideoPlaybackState.Preparing)
            {
                if (player.isPrepared)
                {
                    State = VideoPlaybackState.Playing;
                    _lastProgress = Time.realtimeSinceStartup;
                    _lastTime = -1;
                    try { player.Play(); }
                    catch (Exception exception) { Unavailable(exception.Message); }
                }
                else if (Time.realtimeSinceStartup >= _deadline)
                    Unavailable("Video preparation timed out.");
            }
            else if (State == VideoPlaybackState.Playing)
            {
                if (player.frame >= 0)
                    _decodedFrame = true;
                double current = player.time;
                if (current > _lastTime + .001)
                {
                    _lastTime = current;
                    _lastProgress = Time.realtimeSinceStartup;
                }
                if (Time.realtimeSinceStartup - _lastProgress >= Mathf.Max(1f, stallTimeout))
                    Unavailable("Video playback stopped making progress.");
            }
        }

        private void OnFinished(VideoPlayer source)
        {
            if (source != player || State != VideoPlaybackState.Playing)
                return;
            Freeze();
            State = VideoPlaybackState.Finished;
        }

        private void OnError(VideoPlayer source, string message)
        {
            if (source == player &&
                (State == VideoPlaybackState.Preparing || State == VideoPlaybackState.Playing))
                Unavailable(message);
        }

        private void Unavailable(string message)
        {
            Stop();
            State = VideoPlaybackState.Unavailable;
            Failure = message;
            Debug.LogWarning("Cinematic unavailable: " + message, this);
        }

        /// <summary>Preserves the last decoded frame before releasing the decoder and audio.</summary>
        public void Freeze()
        {
            if (!_hasHeldFrame && HasFrame && _target != null && _held != null)
            {
                Graphics.Blit(_target, _held);
                _hasHeldFrame = true;
            }
            // Set state before stopping to ignore any synchronous late decoder event.
            if (State != VideoPlaybackState.Unavailable)
                State = VideoPlaybackState.Finished;
            StopDecoder();
        }

        private void StopDecoder()
        {
            if (player != null)
            {
                player.Stop();
                player.clip = null;
            }
            if (audioSource != null)
                audioSource.Stop();
        }

        public void Stop()
        {
            State = VideoPlaybackState.Idle;
            Failure = null;
            StopDecoder();
            _hasHeldFrame = false;
            _decodedFrame = false;
            if (_target != null) Clear(_target);
            if (_held != null) Clear(_held);
        }

        private void OnDisable() => Stop();

        private void OnDestroy()
        {
            if (player != null)
            {
                player.loopPointReached -= OnFinished;
                player.errorReceived -= OnError;
                player.targetTexture = null;
            }
            Release(_target);
            Release(_held);
        }

        private static void Release(RenderTexture texture)
        {
            if (texture == null) return;
            texture.Release();
            Destroy(texture);
        }
    }
}
