using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace InvestigationGame
{
    /// <summary>Presentation only. Buttons submit captured node revisions to the runner.</summary>
    public sealed class DialogueView : MonoBehaviour
    {
        [SerializeField] private UiLayout layoutPrefab;
        private UiLayout _layout;
        private Text _speaker, _line, _hint;
        private Image _avatar;
        private bool _missingAvatarWarning;
        private RectTransform _choices;
        private Button _advance, _cancel;
        private readonly List<UiLayout> _rows = new();
        private Action _onAdvance, _onCancel;

        public void Initialize()
        {
            if (_layout != null) return;
            _layout = UiLayout.Spawn(transform, layoutPrefab, "Dialogue");
            _speaker = _layout.Get<Text>("speaker");
            _line = _layout.Get<Text>("line");
            foreach (var slot in _layout.slots)
                if (slot != null && slot.key == "avatar" && slot.target is Image image && image != null)
                {
                    _avatar = image;
                    break;
                }
            if (_avatar != null)
            {
                _avatar.raycastTarget = false;
                _avatar.gameObject.SetActive(false);
            }
            _hint = _layout.Get<Text>("hint");
            _choices = _layout.Get<RectTransform>("choices");
            _advance = _layout.Get<Button>("continue");
            _cancel = _layout.Get<Button>("close");
            _advance.onClick.AddListener(Advance);
            _cancel.onClick.AddListener(Cancel);
            Hide();
        }

        public void Show(DialogueNode node, IReadOnlyList<DialogueChoice> choices,
            bool allowCancel, Action advance, Action<int> choose, Action cancel,
            bool inspectionMode = false)
        {
            ClearButtons();
            _onAdvance = advance;
            _onCancel = allowCancel ? cancel : null;
            _speaker.text = string.IsNullOrWhiteSpace(node.Speaker) ? _layout.Message("narration") : node.Speaker;
            _line.text = node.Text ?? "";
            if (_avatar != null)
            {
                _avatar.sprite = node.Avatar;
                _avatar.gameObject.SetActive(node.Avatar != null);
            }
            else if (node.Avatar != null && !_missingAvatarWarning)
            {
                _missingAvatarWarning = true;
                Debug.LogWarning("Dialogue layout has no avatar Image binding. Add a UiLayout slot named 'avatar' to display portraits.", this);
            }
            _advance.gameObject.SetActive(choices.Count == 0);
            _cancel.gameObject.SetActive(allowCancel);
            _hint.text = choices.Count == 0
                ? _layout.Message(node.AdvanceMode == DialogueAdvanceMode.AfterVoice ? "auto" : "advance")
                : _layout.Message("choose");

            for (int i = 0; i < choices.Count; i++)
            {
                int index = i;
                var row = _layout.SpawnRow("choiceTemplate", _choices);
                row.Get<Text>("label").text = choices[i].Label;
                row.Get<Button>("button").onClick.AddListener(() => choose(index));
                _rows.Add(row);
            }
            if (allowCancel && inspectionMode) _hint.text += _layout.Message("inspectionSuffix");
            _layout.gameObject.SetActive(true);
        }

        private void Advance() => _onAdvance?.Invoke();
        private void Cancel() => _onCancel?.Invoke();

        private void ClearButtons()
        {
            _onAdvance = null;
            _onCancel = null;
            foreach (var row in _rows)
            {
                if (row == null) continue;
                row.Get<Button>("button").interactable = false;
                row.gameObject.SetActive(false);
                Destroy(row.gameObject);
            }
            _rows.Clear();
        }

        public void Hide()
        {
            ClearButtons();
            if (_layout != null) _layout.gameObject.SetActive(false);
        }
    }
}
