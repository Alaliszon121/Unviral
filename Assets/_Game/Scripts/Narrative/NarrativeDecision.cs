using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace InvestigationGame
{
    /// <summary>A committed answer and the evidence known when it was selected.</summary>
    public sealed class NarrativeDecision
    {
        public string TopicId { get; }
        public string ChoiceId { get; }
        public ClaimAccuracy Accuracy { get; }
        public IReadOnlyList<ClueDefinition> KnownClues { get; }

        internal NarrativeDecision(
            string topicId, string choiceId, ClaimAccuracy accuracy,
            IEnumerable<ClueDefinition> knownClues)
        {
            TopicId = topicId;
            ChoiceId = choiceId;
            Accuracy = accuracy;
            KnownClues = new ReadOnlyCollection<ClueDefinition>(
                new List<ClueDefinition>(knownClues));
        }
    }
}
