using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationGame
{
    [CreateAssetMenu(menuName = "UNVIRAL/Narrative/Ending", fileName = "Ending_New")]
    public sealed class EndingDefinition : ScriptableObject
    {
        [SerializeField] private string title;
        [SerializeField] private DialogueNode narration;

        [Header("Match conditions (all must pass)")]
        [SerializeField] private ClueDefinition[] requiredClues = Array.Empty<ClueDefinition>();
        [SerializeField] private ClueDefinition[] forbiddenClues = Array.Empty<ClueDefinition>();
        [SerializeField] private DecisionRequirement[] requiredDecisions = Array.Empty<DecisionRequirement>();

        public string Title => string.IsNullOrWhiteSpace(title) ? name : title;
        public DialogueNode Narration => narration;
        public IReadOnlyList<ClueDefinition> RequiredClues => requiredClues;
        public IReadOnlyList<ClueDefinition> ForbiddenClues => forbiddenClues;
        public IReadOnlyList<DecisionRequirement> RequiredDecisions => requiredDecisions;

        public bool Matches(LevelSession session)
        {
            if (!EvidenceCondition.AllFound(session, requiredClues) ||
                !EvidenceCondition.NoneFound(session, forbiddenClues))
                return false;
            if (requiredDecisions == null)
                return true;
            foreach (var requirement in requiredDecisions)
                if (requirement == null || !requirement.Matches(session))
                    return false;
            return true;
        }
    }
}
