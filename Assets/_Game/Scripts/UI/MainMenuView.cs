using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine.UI;

namespace InvestigationGame
{
    /// <summary>Binds registered cases to an editable main menu layout.</summary>
    [MovedFrom(true, "InvestigationGame", "InvestigationGame.Runtime", "PlaceholderMenuView")]
    public sealed class MainMenuView : MonoBehaviour
    {
        [SerializeField] private LevelMenuController menu;
        [Tooltip("Optional scene-specific layout; defaults to the shared MainMenu prefab.")]
        [SerializeField] private UiLayout layoutPrefab;
        private readonly List<Button> _buttons = new();
        private readonly List<(Text label, LevelDefinition level)> _caseLabels = new();
        private UiLayout _layout;
        //private Text _status;
        private Toggle _teacherMode;

        private void Start()
        {
            _layout = UiLayout.Spawn(transform, layoutPrefab, "MainMenu");
            //_status = _layout.Get<Text>("status");
            var quit = _layout.Get<Button>("quit");
            quit.onClick.AddListener(Application.Quit);
            quit.gameObject.SetActive(!Application.isEditor);
            if (menu == null)
            {
                //_status.text = _layout.Message("missingMenu");
                return;
            }
            foreach (var slot in _layout.slots)
                if (slot != null && slot.key == "teacherMode" && slot.target is Toggle toggle && toggle != null)
                {
                    _teacherMode = toggle;
                    break;
                }
            if (_teacherMode != null)
            {
                _teacherMode.SetIsOnWithoutNotify(TeacherClueBanner.ShowHints);
                _teacherMode.onValueChanged.AddListener(OnTeacherModeChanged);
            }
            else
            {
                TeacherClueBanner.ShowHints = false;
                Debug.LogWarning("Custom MainMenu layout has no teacherMode Toggle binding. Teacher mode is unavailable on this layout.", this);
            }
            var list = _layout.Get<RectTransform>("cases");
            foreach (var level in menu.Levels)
            {
                if (level == null) continue;
                LevelDefinition selected = level;
                var row = _layout.SpawnRow("caseTemplate", list);
                _caseLabels.Add((row.Get<Text>("label"), selected));
                
                var button = row.Get<Button>("button");
                var fit = button.gameObject.AddComponent<VerticalLayoutGroup>();
                fit.padding = new RectOffset(10, 10, 4, 4);
                fit.childControlWidth = true;
                fit.childForceExpandWidth = true;
                button.onClick.AddListener(() => menu.TryStartLevel(selected));
                _buttons.Add(button);
            }
            RefreshCaseLabels();
            _buttons.Add(quit);
            menu.Changed += Refresh;
            Refresh();
        }

        private void OnTeacherModeChanged(bool isOn)
        {
            if (menu.IsBusy) return;
            TeacherClueBanner.ShowHints = isOn;
            RefreshCaseLabels();
        }

        private void RefreshCaseLabels()
        {
            foreach (var (label, level) in _caseLabels)
            {
                bool useTeacherText = TeacherClueBanner.ShowHints && !string.IsNullOrWhiteSpace(level.TeacherDescription);
                label.text = useTeacherText ? (level.DisplayName + "\n" + level.TeacherDescription) : level.DisplayName;
            }
        }

        private void Refresh()
        {
            //_status.text = menu.Error ?? _layout.Message(menu.IsBusy ? "loading" : "ready");
            foreach (var button in _buttons) button.interactable = !menu.IsBusy;
            if (_teacherMode != null) _teacherMode.interactable = !menu.IsBusy;
        }

        private void OnDestroy()
        {
            if (menu != null) menu.Changed -= Refresh;
        }
    }
}
