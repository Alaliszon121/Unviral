using UnityEngine;

namespace InvestigationGame
{
    [CreateAssetMenu(menuName = "UNVIRAL/Investigation/Clue", fileName = "Clue_New")]
    public sealed class ClueDefinition : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField] private bool countsTowardExit = true;

        [SerializeField] private DialogueNode dialogue;
        [Header("Teacher mode")]
        [Tooltip("World-space hint shown above this clue in teacher mode. Empty uses Display Name.")]
        [TextArea(2, 5)] [SerializeField] private string teacherBannerText;

        public string TeacherBannerText => string.IsNullOrWhiteSpace(teacherBannerText) ? DisplayName : teacherBannerText;

        public DialogueNode Dialogue => dialogue;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public bool CountsTowardExit => countsTowardExit;
    }
}
