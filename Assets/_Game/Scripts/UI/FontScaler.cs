using System;
using UnityEngine;
using UnityEngine.UI;

namespace InvestigationGame
{
    [RequireComponent(typeof(Text))]
    public sealed class FontScaler : MonoBehaviour
    {
        private const string PrefsKey = "FontSize";
        private static readonly float[] Scales = { .8f, 1f, 1.25f };

        private const string ContrastKey = "FontContrast";
        private static readonly Color Color1 = new Color(1, 1, 1, 1.0f);
        private static readonly Color Color2 = new Color(1, 1, 1, 0.50f);
        private static readonly Color Color3 = new Color(1, 1, 1, 0.25f);
        private static readonly Color[] FontContrasts = { Color3, Color2, Color1 };

        private const string FontKey = "FontFont";
        private static Font[] fontFonts;

        private static Font[] FontFonts => fontFonts ??= new[]
        {
            Resources.Load<Font>("Fonts/Audiowide/Audiowide-Regular"),
            Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
        };

        private static event Action Changed;

        [SerializeField, HideInInspector] private int authoredSize;
        [SerializeField, HideInInspector] private VerticalWrapMode authoredOverflow;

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
        
        public static int ContrastIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(ContrastKey, 1), 0, FontContrasts.Length - 1);
            set
            {
                PlayerPrefs.SetInt(ContrastKey, Mathf.Clamp(value, 0, FontContrasts.Length - 1));
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }
        
        public static int FontIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(FontKey, 1), 0, FontFonts.Length - 1);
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

            var scale = Scales[SizeIndex];
            text.fontSize = Mathf.RoundToInt(authoredSize * scale);
            text.verticalOverflow = scale > 1f ? VerticalWrapMode.Overflow : authoredOverflow;
            
            text.color = FontContrasts[ContrastIndex];
            text.font = FontFonts[FontIndex];
        }
    }
}
