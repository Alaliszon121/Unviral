using System.Collections;
using UnityEngine;

namespace InvestigationGame
{
    /// <summary>Presentation only. Does not load scenes or change gameplay state.</summary>
    public sealed class FadeOverlay : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [Min(0)] [SerializeField] private float duration = 0.25f;

        public bool IsConfigured => group != null;

        public void SetImmediate(float alpha)
        {
            group.alpha = Mathf.Clamp01(alpha);
            group.blocksRaycasts = group.alpha > 0f;
            group.interactable = false;
        }

        public IEnumerator FadeTo(float target)
        {
            target = Mathf.Clamp01(target);
            float start = group.alpha;
            group.blocksRaycasts = true;

            if (duration > 0f)
            {
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    group.alpha = Mathf.Lerp(start, target, elapsed / duration);
                    yield return null;
                }
            }

            SetImmediate(target);
        }
    }
}
