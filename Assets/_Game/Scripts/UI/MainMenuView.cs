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
        private UiLayout _layout;
        private Text _status;
        private Toggle _teacherMode;

        private void Start()
        {
            _layout = UiLayout.Spawn(transform, layoutPrefab, "MainMenu");
            _status = _layout.Get<Text>("status");
            var quit = _layout.Get<Button>("quit");
            quit.onClick.AddListener(Application.Quit);
            quit.gameObject.SetActive(!Application.isEditor);
            if (menu == null)
            {
                _status.text = _layout.Message("missingMenu");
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
                _teacherMode.onValueChanged.AddListener(value => { if (!menu.IsBusy) TeacherClueBanner.ShowHints = value; });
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
                row.Get<Text>("label").text = selected.DisplayName;
                var button = row.Get<Button>("button");
                button.onClick.AddListener(() => menu.TryStartLevel(selected));
                _buttons.Add(button);
            }
            _buttons.Add(quit);
            menu.Changed += Refresh;
            Refresh();
        }

        private void Refresh()
        {
            _status.text = menu.Error ?? _layout.Message(menu.IsBusy ? "loading" : "ready");
            foreach (var button in _buttons) button.interactable = !menu.IsBusy;
            if (_teacherMode != null) _teacherMode.interactable = !menu.IsBusy;
        }

        private void OnDestroy()
        {
            if (menu != null) menu.Changed -= Refresh;
        }
    }
}
