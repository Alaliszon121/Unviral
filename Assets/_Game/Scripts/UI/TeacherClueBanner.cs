using UnityEngine;
using UnityEngine.UI;

namespace InvestigationGame
{
    /// <summary>Non-interactive, camera-facing world-space hint. Separate from inspection visuals.</summary>
    public sealed class TeacherClueBanner : MonoBehaviour
    {
        public static bool ShowHints { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPreference() => ShowHints = false;

        private ClueInteractable clue;
        private Camera view;
        private Canvas canvas;
        private Renderer[] models;

        public void Initialize(ClueInteractable target, Camera camera, UiLayout layout)
        {
            clue = target;
            view = camera;
            canvas = layout.GetComponent<Canvas>();
            if (canvas == null || canvas.renderMode != RenderMode.WorldSpace)
                throw new System.InvalidOperationException("TeacherClueBanner needs a world-space Canvas.");
            layout.Get<Text>("hint").text = clue.Definition.TeacherBannerText;
            
            foreach (var graphic in layout.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            foreach (var raycaster in layout.GetComponentsInChildren<GraphicRaycaster>(true))
                raycaster.enabled = false;
            models = clue.WorldVisual.GetComponentsInChildren<Renderer>(true);
            canvas.worldCamera = view;
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (clue == null) { Destroy(gameObject); return; }
            canvas.enabled = clue.isActiveAndEnabled && view != null && view.isActiveAndEnabled;
            if (!canvas.enabled) return;
            if (clue.TeacherBannerAnchor != null)
                transform.position = clue.TeacherBannerAnchor.position;
            else
            {
                Vector3 position = clue.transform.position;
                float top = position.y;
                foreach (var model in models)
                    if (model != null && model.gameObject.activeInHierarchy)
                        top = Mathf.Max(top, model.bounds.max.y);
                position.y = top + clue.TeacherBannerHeight;
                transform.position = position;
            }
            transform.rotation = view.transform.rotation;
        }
    }
}
