using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace InvestigationGame
{
    /// <summary>Resident dialogue playback for clue inspection, conversation and consequences.</summary>
    public sealed class DialogueRunner : MonoBehaviour
    {
        [SerializeField] private DialogueView view;
        [SerializeField] private AudioSource voiceSource;

        private InputModeRouter _input;
        private DialogueCursor _cursor;
        private DialogueNode _transient;
        private Action _completed;
        private bool _allowCancel;
        private InputMode _activeMode;
        private int _revision;
        private int _presentedFrame;
        private float _autoEarliest;
        private float _autoDeadline;
        private bool _hasVoice;

        public bool IsConfigured => view != null && voiceSource != null;
        public bool IsRunning => _cursor != null;
        public DialogueNode Current => _cursor?.Current;
        public IReadOnlyList<DialogueChoice> AvailableChoices =>
            _cursor?.AvailableChoices ?? Array.Empty<DialogueChoice>();

        public void Initialize(InputModeRouter input)
        {
            if (!IsConfigured)
                throw new InvalidOperationException("DialogueRunner is missing View or Voice Source.");
            _input = input ?? throw new ArgumentNullException(nameof(input));
            voiceSource.playOnAwake = false;
            voiceSource.loop = false;
            voiceSource.spatialBlend = 0f;
            view.Initialize();
        }

        public bool TryStart(DialogueNode start, LevelSession session, string fallbackSpeaker,
            string fallbackText, Action onComplete, bool allowCancel = false,
            InputMode inputMode = InputMode.Dialogue)
        {
            if (_input == null || !IsConfigured || IsRunning || session == null || onComplete == null ||
                (inputMode != InputMode.Dialogue && inputMode != InputMode.Inspection))
                return false;

            if (start == null)
            {
                _transient = DialogueNode.CreateTransient(fallbackSpeaker, fallbackText);
                start = _transient;
            }

            _completed = onComplete;
            _allowCancel = allowCancel;
            _activeMode = inputMode;
            _cursor = new DialogueCursor(session, start);
            _input.SetMode(_activeMode, true, true);
            PresentOrFinish();
            return true;
        }

        private bool CanAcceptInput => IsRunning && _input != null &&
            _input.Mode == _activeMode && Time.frameCount != _presentedFrame;

        public bool TryAdvance()
        {
            if (!CanAcceptInput || !_cursor.TryAdvance())
                return false;

            PresentOrFinish();
            return true;
        }

        public bool TryChoose(int index)
        {
            if (!CanAcceptInput || index < 0 || index >= AvailableChoices.Count)
                return false;

            if (!_cursor.TryChoose(AvailableChoices[index]))
                return false;

            PresentOrFinish();
            return true;
        }

        public bool TryCancel()
        {
            if (!CanAcceptInput || !_allowCancel)
                return false;
            Finish();
            return true;
        }

        private void PresentOrFinish()
        {
            voiceSource.Stop();
            voiceSource.clip = null;

            if (_cursor.IsComplete)
            {
                if (!string.IsNullOrEmpty(_cursor.Error))
                    Debug.LogWarning(_cursor.Error, this);
                Finish();
                return;
            }

            DialogueNode node = _cursor.Current;
            _presentedFrame = Time.frameCount;
            int revision = ++_revision;
            _hasVoice = node.Voice != null;
            _autoEarliest = Time.unscaledTime + (_hasVoice ? .1f : node.NoVoiceDelay);
            // A broken/failed clip must not block an automatic line forever.
            _autoDeadline = Time.unscaledTime + (_hasVoice ? Mathf.Max(.1f, node.Voice.length) + 2f : node.NoVoiceDelay);

            if (_hasVoice)
            {
                voiceSource.clip = node.Voice;
                voiceSource.Play();
            }

            view.Show(node, AvailableChoices, _allowCancel,
                () => { if (revision == _revision) TryAdvance(); },
                index => { if (revision == _revision) TryChoose(index); },
                () => { if (revision == _revision) TryCancel(); },
                _activeMode == InputMode.Inspection);
        }

        private void Update()
        {
            if (!CanAcceptInput)
                return;

            string cancelAction = _activeMode == InputMode.Inspection ? "Close" : "Cancel";
            if (_allowCancel && _input.FindGameplayAction(cancelAction)?.WasPressedThisFrame() == true)
            {
                TryCancel();
                return;
            }

            if (_input.FindGameplayAction("Advance")?.WasPressedThisFrame() == true)
            {
                TryAdvance(); // choice nodes cannot be skipped with Space
                return;
            }

            if (AvailableChoices.Count == 0 && Current.AdvanceMode == DialogueAdvanceMode.AfterVoice &&
                Time.unscaledTime >= _autoEarliest &&
                (!_hasVoice || !voiceSource.isPlaying || Time.unscaledTime >= _autoDeadline))
                TryAdvance();
        }

        private void Finish()
        {
            Action callback = _completed;
            Stop(); // clean up before a callback starts another dialogue or loads a scene
            callback?.Invoke();
        }

        /// <summary>Abort without advancing the owning phase or invoking completion.</summary>
        public void Stop()
        {
            ++_revision;
            _cursor = null;
            _completed = null;
            _allowCancel = false;
            if (voiceSource != null)
            {
                voiceSource.Stop();
                voiceSource.clip = null;
            }
            if (view != null)
                view.Hide();
            if (_transient != null)
                Destroy(_transient);
            _transient = null;
        }

        private void OnDestroy() => Stop();
    }
}
