using System;
using UnityEngine;

namespace InvestigationGame
{
    [Serializable]
    public sealed class DecisionRequirement
    {
        [SerializeField] private string topicId;
        [SerializeField] private ClaimAccuracy accuracy;
        [Tooltip("Optional: also require a particular choice ID.")]
        [SerializeField] private string choiceId;

        public string TopicId => topicId;
        public ClaimAccuracy Accuracy => accuracy;
        public string ChoiceId => choiceId;

        public bool Matches(LevelSession session)
        {
            if (string.IsNullOrWhiteSpace(topicId) || session == null ||
                !session.Decisions.TryGetValue(topicId, out var decision))
                return false;
            return decision.Accuracy == accuracy &&
                (string.IsNullOrWhiteSpace(choiceId) ||
                 string.Equals(decision.ChoiceId, choiceId, StringComparison.Ordinal));
        }
    }
}
