using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationGame
{
    [Serializable]
    public sealed class DialogueChoice
    {
        [TextArea(1, 3)] [SerializeField] private string label;
        [SerializeField] private ClueDefinition[] requiredClues = Array.Empty<ClueDefinition>();
        [SerializeField] private DialogueNode next;
        [Tooltip("Record an answer for ending evaluation. Otherwise this is just a navigation choice.")]
        [SerializeField] private bool recordsDecision;
        [SerializeField] private string topicId;
        [SerializeField] private string choiceId;
        [SerializeField] private ClaimAccuracy accuracy;

        public string Label => label;
        public IReadOnlyList<ClueDefinition> RequiredClues => requiredClues;
        public DialogueNode Next => next;
        public bool RecordsDecision => recordsDecision;
        public string TopicId => topicId;
        public string ChoiceId => choiceId;
        public ClaimAccuracy Accuracy => accuracy;

        public bool IsAvailable(LevelSession session) =>
            !string.IsNullOrWhiteSpace(label) && EvidenceCondition.AllFound(session, requiredClues);
    }
}
