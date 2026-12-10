using UnityEngine;

namespace InvestigationGame
{
    public sealed class ClueInteractable : Interactable
    {
        [SerializeField] private ClueDefinition clue;
        [TextArea(2, 5)] [SerializeField] private string inspectionText;

        [Header("Physical inspection")]
        [SerializeField] private bool physicalInspection = true;
        [SerializeField] private bool facePlayer = false;
        [Tooltip("Optional child containing the original world visuals. Defaults to this object.")]
        [SerializeField] private Transform worldVisualRoot;
        [Tooltip("Optional separate static mesh model or prefab. Defaults to the world visual.")]
        [SerializeField] private Transform inspectionVisual;
        [Tooltip("Starting orientation relative to the player's camera.")]
        [SerializeField] private Vector3 inspectionEulerAngles;

        [Header("Teacher banner placement")]
        [Tooltip("Optional exact position for the teacher banner. If empty, it sits above the world visual.")]
        [SerializeField] private Transform teacherBannerAnchor;
        [Tooltip("Extra world-space height above the visual (ignored when an anchor is assigned).")]
        [SerializeField] private float teacherBannerHeight = .2f;
        [SerializeField] private AudioClip audioClueCollect;
        public Transform TeacherBannerAnchor => teacherBannerAnchor;
        public float TeacherBannerHeight => teacherBannerHeight;
        public ClueDefinition Definition => clue;
        public bool PhysicalInspection => physicalInspection;
        public bool FacePlayer => facePlayer;
        public Transform WorldVisual => worldVisualRoot != null && worldVisualRoot.IsChildOf(transform)
            ? worldVisualRoot : transform;
        public Transform InspectionVisual => inspectionVisual != null ? inspectionVisual : WorldVisual;
        public Vector3 InspectionEulerAngles => inspectionEulerAngles;
        
        public AudioClip AudioClueCollect => audioClueCollect;

        
        public override string GetPrompt(InteractionContext context)
        {
            if (clue == null)
                return "Unconfigured evidence";
            return (context.Session.HasClue(clue) ? "Sprawdź ponownie " : "Sprawdź ") + clue.DisplayName;
        }

        public override bool TryInteract(InteractionContext context)
        {
            if (clue == null)
            {
                context.Notify("This evidence has no clue definition.");
                return false;
            }

            // if (context.Session.HasClue(clue))
            // {
            //     GameObject Player = GameObject.FindWithTag("Player");
            //     if (Player != null)
            //     {
            //         AudioSource audioSource = Player.GetComponent<AudioSource>();
            //         if (audioSource != null)
            //         {
            //             AudioSource.PlayClipAtPoint(AudioClueCollect, WorldVisual.position, 1);
            //         }
            //     }
            // }
            return context.Inspect(this, inspectionText);
        }
    }
}
