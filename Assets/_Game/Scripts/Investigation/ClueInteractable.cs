using UnityEngine;

namespace InvestigationGame
{
    public sealed class ClueInteractable : Interactable
    {
        [SerializeField] private ClueDefinition clue;
        [TextArea(2, 5)] [SerializeField] private string inspectionText;

        [Header("Physical inspection")]
        [SerializeField] private bool physicalInspection = true;
        [Tooltip("Optional child containing the original world visuals. Defaults to this object.")]
        [SerializeField] private Transform worldVisualRoot;
        [Tooltip("Optional separate static mesh model or prefab. Defaults to the world visual.")]
        [SerializeField] private Transform inspectionVisual;
        [Tooltip("Starting orientation relative to the player's camera.")]
        [SerializeField] private Vector3 inspectionEulerAngles;

        public ClueDefinition Definition => clue;
        public bool PhysicalInspection => physicalInspection;
        public Transform WorldVisual => worldVisualRoot != null && worldVisualRoot.IsChildOf(transform)
            ? worldVisualRoot : transform;
        public Transform InspectionVisual => inspectionVisual != null ? inspectionVisual : WorldVisual;
        public Vector3 InspectionEulerAngles => inspectionEulerAngles;

        public override string GetPrompt(InteractionContext context)
        {
            if (clue == null)
                return "Unconfigured evidence";
            return (context.Session.HasClue(clue) ? "Re-examine " : "Inspect ") + clue.DisplayName;
        }

        public override bool TryInteract(InteractionContext context)
        {
            if (clue == null)
            {
                context.Notify("This evidence has no clue definition.");
                return false;
            }

            return context.Inspect(this, inspectionText);
        }
    }
}
