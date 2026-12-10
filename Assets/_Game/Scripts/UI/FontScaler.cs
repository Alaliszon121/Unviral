using System;
using UnityEngine;
using UnityEngine.UI;

namespace InvestigationGame
{
    [RequireComponent(typeof(Text))]
    public sealed class FontScaler : MonoBehaviour
    {
        private const string PrefsKey = "FontSize";

        private const string ContrastKey = "FontContrast";
        
        private const string FontKey = "FontFont";
        private static Font[] fontFonts;

        private static Font[] FontFonts => fontFonts ??= new[]
        {
            Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
            Resources.Load<Font>("Fonts/Dyslectic/OpenDyslexic-Regular")
        };

        private static event Action Changed;

        [SerializeField, HideInInspector] private float authoredSize;
        [SerializeField, HideInInspector] private VerticalWrapMode authoredOverflow;

        public static float SizeIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(PrefsKey, 1), 0.8f, 1.2f);
            set
            {
                PlayerPrefs.SetFloat(PrefsKey, Mathf.Clamp(value, 0.8f, 1.2f));
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }
        
        public static float ContrastIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(ContrastKey, 1),  0.1f, 1);
            set
            {
                PlayerPrefs.SetFloat(ContrastKey, Mathf.Clamp(value, 0.1f, 1));
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }
        
        public static int FontIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(FontKey, 0), 0, FontFonts.Length - 1);
            set
            {
                PlayerPrefs.SetInt(FontKey, Mathf.Clamp(value, 0, FontFonts.Length - 1));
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

            text.fontSize = Mathf.RoundToInt(authoredSize * SizeIndex);
            text.verticalOverflow = SizeIndex > 1f ? VerticalWrapMode.Overflow : authoredOverflow;
            
            text.color = new Color(1.0f, 1.0f, 1.0f, ContrastIndex);
            text.font = FontFonts[FontIndex];
        }
    }
}
