using UnityEngine;

namespace InvestigationGame
{
    [CreateAssetMenu(menuName = "UNVIRAL/Investigation/Clue", fileName = "Clue_New")]
    public sealed class ClueDefinition : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField] private bool countsTowardExit = true;

        [SerializeField] private DialogueNode dialogue;

        public DialogueNode Dialogue => dialogue;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public bool CountsTowardExit => countsTowardExit;
    }
}
