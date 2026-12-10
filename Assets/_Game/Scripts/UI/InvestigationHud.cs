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
        private Slider _evidenceSlider;
        private GameObject _inspectionHint;
        private bool _inspecting;
        private RectTransform _inventory;
        private GameObject _pause;
        private GameObject _settings;
        private Text _fontSizeLabel;
        private Text _fontColorLabel;
        private Text _fontFontLabel;
        private float _feedbackUntil;

        public void Initialize(LevelSession session, Action resume, Action abort)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _layout = UiLayout.Spawn(transform, layoutPrefab, "InvestigationHUD");
            _canvas = _layout.gameObject;
            _evidenceSlider = _layout.Get<Slider>("evidence_slider");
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
            InitializeSettings();
            _pause.SetActive(false);
            _settings.SetActive(false);
            _session.ClueDiscovered += OnClue;
            _session.ItemCollected += OnItem;
            RefreshEvidence();
            foreach (var item in _session.CollectedItems)
                AddItem(item);
            SetVisible(false);
        }

        private void InitializeSettings()
        {
            _settings = _layout.Get<GameObject>("settingsPanel");
            _fontSizeLabel = _layout.Get<Text>("fontSizeLabel");
            _layout.Get<Button>("settings").onClick.AddListener(() => ShowSettings(true));
            _layout.Get<Button>("settingsBack").onClick.AddListener(() => ShowSettings(false));

            var sliderFontSize = _layout.Get<Slider>("fontSizeSlider");
            sliderFontSize.minValue = 0;
            sliderFontSize.maxValue = 2;
            sliderFontSize.wholeNumbers = true;
            sliderFontSize.SetValueWithoutNotify(FontScaler.SizeIndex);
            sliderFontSize.onValueChanged.AddListener(value =>
            {
                FontScaler.SizeIndex = Mathf.RoundToInt(value);
                RefreshFontSizeLabel();
            });
            RefreshFontSizeLabel();
            
            _fontColorLabel = _layout.Get<Text>("fontColorLabel");
            
            var sliderColor = _layout.Get<Slider>("fontColorSlider");
            sliderColor.minValue = 0;
            sliderColor.maxValue = 2;
            sliderColor.wholeNumbers = true;
            sliderColor.SetValueWithoutNotify(FontScaler.ContrastIndex);
            sliderColor.onValueChanged.AddListener(value =>
            {
                FontScaler.ContrastIndex = Mathf.RoundToInt(value);
                RefreshFontColorLabel();
            });
            RefreshFontColorLabel(); 
            
            _fontFontLabel = _layout.Get<Text>("fontFontLabel");
            
            var sliderFont = _layout.Get<Slider>("fontFontSlider");
            sliderFont.minValue = 0;
            sliderFont.maxValue = 1;
            sliderFont.wholeNumbers = true;
            sliderFont.SetValueWithoutNotify(FontScaler.FontIndex);
            sliderFont.onValueChanged.AddListener(value =>
            {
                FontScaler.FontIndex = Mathf.RoundToInt(value);
                RefreshFontFontLabel();
            });
            RefreshFontFontLabel();
        }

        private void RefreshFontSizeLabel()
        {
            string size = FontScaler.SizeIndex switch { 0 => "Small", 2 => "Large", _ => "Medium" };
            _fontSizeLabel.text = "Font size: " + size;
        }
        private void RefreshFontColorLabel()
        {
            string contrast = FontScaler.ContrastIndex switch { 0 => "Dark", 2 => "Light", _ => "Gray" };
            _fontColorLabel.text = "Font color: " + contrast;
        }
        
        private void RefreshFontFontLabel()
        {
            string fontType = FontScaler.FontIndex switch { 0 => "Nienormal", 1 => "Normal"};
            _fontFontLabel.text = "Font type: " + fontType;
        }

        private void ShowSettings(bool visible)
        {
            _settings.SetActive(visible);
            _pause.SetActive(!visible);
        }

        private void OnClue(ClueDefinition _) => RefreshEvidence();
        private void OnItem(ItemDefinition item) => AddItem(item);

        private void RefreshEvidence()
        {
            _evidenceSlider.value = _session.MinimumClues > 0
                ? Mathf.Clamp01((float)_session.QualifiedClueCount / _session.MinimumClues)
                : 1f;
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
            _settings.SetActive(false);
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
