using System;
using System.Collections.Generic;

namespace InvestigationGame
{
    /// <summary>
    /// Deterministic traversal of authored nodes for one dialogue. No Unity UI,
    /// audio, timers, input, or mutable ScriptableObject state.
    /// </summary>
    public sealed class DialogueCursor
    {
        private readonly LevelSession _session;
        private readonly List<DialogueChoice> _available = new();

        public DialogueNode Current { get; private set; }
        public IReadOnlyList<DialogueChoice> AvailableChoices { get; }
        public bool IsComplete => Current == null;
        public string Error { get; private set; }

        public DialogueCursor(LevelSession session, DialogueNode start)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            AvailableChoices = _available.AsReadOnly();
            Enter(start);
        }

        private void Enter(DialogueNode node)
        {
            Current = null;
            _available.Clear();
            var skipped = new HashSet<DialogueNode>();

            while (node != null)
            {
                if (!skipped.Add(node))
                {
                    Error = $"Hidden dialogue fallback cycle at '{node.name}'.";
                    return;
                }

                if (!EvidenceCondition.AllFound(_session, node.RequiredClues))
                {
                    node = node.Fallback;
                    continue;
                }

                if (node.Choices.Count > 0)
                {
                    foreach (var choice in node.Choices)
                        if (choice != null && choice.IsAvailable(_session))
                            _available.Add(choice);

                    if (_available.Count == 0)
                    {
                        node = node.Fallback;
                        continue;
                    }
                }

                Current = node;
                return;
            }
        }

        public bool TryAdvance()
        {
            if (IsComplete || _available.Count != 0)
                return false;

            Enter(Current.Next);
            return true;
        }

        public bool TryChoose(DialogueChoice choice)
        {
            if (IsComplete || choice == null || !_available.Contains(choice) ||
                !choice.IsAvailable(_session))
                return false;

            if (choice.RecordsDecision)
            {
                if (string.IsNullOrWhiteSpace(choice.TopicId) ||
                    string.IsNullOrWhiteSpace(choice.ChoiceId) ||
                    !Enum.IsDefined(typeof(ClaimAccuracy), choice.Accuracy))
                {
                    Error = $"Invalid decision IDs or accuracy on dialogue node '{Current.name}'.";
                    Current = null;
                    _available.Clear();
                    return true; // terminate safely; do not record corrupt state
                }

                _session.RecordDecision(choice.TopicId, choice.ChoiceId, choice.Accuracy);
            }

            Enter(choice.Next);
            return true;
        }
    }
}
