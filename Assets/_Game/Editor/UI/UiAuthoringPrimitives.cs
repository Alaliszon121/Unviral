using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace InvestigationGame.Editor
{
    // Editor-only starter shapes. Never used by runtime presenters.
    internal static class UiAuthoringPrimitives
    {
        public static Text Label(Transform parent, string name, string value, int fontSize = 20)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Text));
            obj.transform.SetParent(parent, false);
            var text = obj.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = value;
            text.color = new Color(0.93f, 0.95f, 0.98f);
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        public static Button Button(Transform parent, string label, UnityAction onClick)
        {
            var obj = new GameObject(label, typeof(RectTransform), typeof(Image),
                typeof(Button), typeof(LayoutElement));
            obj.transform.SetParent(parent, false);
            var image = obj.GetComponent<Image>();
            image.color = new Color(0.21f, 0.34f, 0.48f);
            var button = obj.GetComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.88f, 0.98f, 1f);
            colors.pressedColor = new Color(0.65f, 0.78f, 0.87f);
            colors.disabledColor = new Color(0.48f, 0.48f, 0.48f);
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(onClick);
            obj.GetComponent<LayoutElement>().minHeight = 46f;

            Text text = Label(obj.transform, "Label", label, 19);
            text.alignment = TextAnchor.MiddleCenter;
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(10, 4);
            rect.offsetMax = new Vector2(-10, -4);
            return button;
        }
    }
}
