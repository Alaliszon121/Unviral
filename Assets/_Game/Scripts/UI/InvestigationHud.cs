using System;
using UnityEngine;
using UnityEngine.UI;

namespace InvestigationGame
{
    /// <summary>Read-only exploration HUD and inspection visibility and pause presentation.</summary>
    public sealed class InvestigationHud : MonoBehaviour
    {
        [SerializeField] private UiLayout layoutPrefab;
        [SerializeField, Min(0)] private float feedbackDuration = 2.5f;
        private UiLayout _layout;
        private LevelSession _session;
        private GameObject _canvas;
        private Text _prompt;
        private GameObject _crosshair;
        private Text _feedback;
        private Text _evidence;
        private GameObject _inspectionHint;
        private bool _inspecting;
        private RectTransform _inventory;
        private GameObject _pause;
        private float _feedbackUntil;

        public void Initialize(LevelSession session, Action resume, Action abort)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _layout = UiLayout.Spawn(transform, layoutPrefab, "InvestigationHUD");
            _canvas = _layout.gameObject;
            _evidence = _layout.Get<Text>("evidence");
            _crosshair = _layout.Get<GameObject>("crosshair");
            _prompt = _layout.Get<Text>("prompt");
            _feedback = _layout.Get<Text>("feedback");
            _inspectionHint = _layout.Get<GameObject>("inspectionHint");
            _inspectionHint.SetActive(false);
            _inventory = _layout.Get<RectTransform>("inventory");
            _pause = _layout.Get<GameObject>("pause");
            _layout.Get<Button>("resume").onClick.AddListener(() => resume());
            _layout.Get<Button>("abort").onClick.AddListener(() => abort());

            _prompt.text = "";
            _feedback.text = "";
            _pause.SetActive(false);
            _session.ClueDiscovered += OnClue;
            _session.ItemCollected += OnItem;
            RefreshEvidence();
            foreach (var item in _session.CollectedItems)
                AddItem(item);
            SetVisible(false);
        }

        private void OnClue(ClueDefinition _) => RefreshEvidence();
        private void OnItem(ItemDefinition item) => AddItem(item);

        private void RefreshEvidence()
        {
            _evidence.text = _layout.Message("evidence")
                .Replace("{count}", _session.QualifiedClueCount.ToString())
                .Replace("{minimum}", _session.MinimumClues.ToString()) + "\n" +
                _layout.Message(_session.CanLeaveInvestigation ? "exitReady" : "exitLocked") + "\n" +
                _layout.Message(_inspecting ? "close" : "pause");
        }

        private void AddItem(ItemDefinition item)
        {
            var row = _layout.SpawnRow("itemTemplate", _inventory);
            row.Get<Text>("label").text = item.DisplayName;
            var icon = row.Get<Image>("icon");
            if (item.Icon != null) icon.sprite = item.Icon;
            // The designer may assign a generic icon in the template for items without one.
            icon.gameObject.SetActive(icon.sprite != null);
        }

        public void SetVisible(bool visible)
        {
            if (_canvas != null)
                _canvas.SetActive(visible);
        }

        public void SetPrompt(string prompt)
        {
            if (_prompt != null)
                _prompt.text = string.IsNullOrEmpty(prompt) ? "" : _layout.Message("prompt").Replace("{prompt}", prompt);
        }

        public void Notify(string message)
        {
            if (_feedback == null)
                return;
            _feedback.text = message ?? "";
            _feedbackUntil = Time.unscaledTime + feedbackDuration;
        }

        public void SetInspecting(bool inspecting, bool hasVisual = false)
        {
            _inspecting = inspecting;
            if (_inspectionHint == null) return;
            _inspectionHint.SetActive(inspecting && hasVisual);
            SetExplorationOverlay(!inspecting);
            RefreshEvidence();
        }

        public void SetPaused(bool paused)
        {
            _pause.SetActive(paused);
            SetExplorationOverlay(!paused);
        }

        private void SetExplorationOverlay(bool visible)
        {
            _crosshair.SetActive(visible);
            _prompt.gameObject.SetActive(visible);
            if (!visible)
                SetPrompt(null);
        }

        private void Update()
        {
            if (_feedback != null && _feedback.text.Length > 0 && Time.unscaledTime >= _feedbackUntil)
                _feedback.text = "";
        }

        private void OnDestroy()
        {
            if (_session != null)
            {
                _session.ClueDiscovered -= OnClue;
                _session.ItemCollected -= OnItem;
            }
        }
    }
}
