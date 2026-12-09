using System;
using UnityEngine;
using UnityEngine.UI;

namespace InvestigationGame
{
    /// <summary>Applies the player's saved font size to a single UI text.</summary>
    [RequireComponent(typeof(Text))]
    public sealed class FontScaler : MonoBehaviour
    {
        private const string PrefsKey = "FontSize";
        private static readonly float[] Scales = { .8f, 1f, 1.25f };
        private static event Action Changed;

        [SerializeField, HideInInspector] private int authoredSize;
        [SerializeField, HideInInspector] private VerticalWrapMode authoredOverflow;

        /// <summary>0 = small, 1 = medium, 2 = large.</summary>
        public static int SizeIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(PrefsKey, 1), 0, Scales.Length - 1);
            set
            {
                PlayerPrefs.SetInt(PrefsKey, Mathf.Clamp(value, 0, Scales.Length - 1));
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static void Attach(GameObject root)
        {
            foreach (var text in root.GetComponentsInChildren<Text>(true))
                if (!text.TryGetComponent<FontScaler>(out _))
                    text.gameObject.AddComponent<FontScaler>();
        }

        private void OnEnable()
        {
            Changed += Apply;
            Apply();
        }

        private void OnDisable() => Changed -= Apply;

        private void Apply()
        {
            var text = GetComponent<Text>();
            if (authoredSize == 0)
            {
                authoredSize = text.fontSize;
                authoredOverflow = text.verticalOverflow;
                text.text = text.text.TrimEnd();
            }

            float scale = Scales[SizeIndex];
            text.fontSize = Mathf.RoundToInt(authoredSize * scale);
            text.verticalOverflow = scale > 1f ? VerticalWrapMode.Overflow : authoredOverflow;
        }
    }
}
