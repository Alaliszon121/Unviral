using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace InvestigationGame
{
    /// <summary>
    /// Single-playthrough state, owned by the future LevelDirector.
    /// Not a Unity object, not global, and never writes to authored assets.
    /// All operations are intended for Unity's main thread.
    /// </summary>
    public sealed class LevelSession
    {
        private readonly HashSet<ClueDefinition> _clueSet = new();
        private readonly List<ClueDefinition> _clues = new();
        private readonly HashSet<ItemDefinition> _itemSet = new();
        private readonly List<ItemDefinition> _items = new();
        private readonly Dictionary<string, NarrativeDecision> _decisions =
            new(StringComparer.Ordinal);

        public LevelDefinition Definition { get; }
        public int MinimumClues { get; }
        public int QualifiedClueCount { get; private set; }
        public bool CanLeaveInvestigation => QualifiedClueCount >= MinimumClues;

        // Live, read-only views; mutation remains inside this class.
        public IReadOnlyList<ClueDefinition> DiscoveredClues { get; }
        public IReadOnlyList<ItemDefinition> CollectedItems { get; }
        public IReadOnlyDictionary<string, NarrativeDecision> Decisions { get; }

        public event Action<ClueDefinition> ClueDiscovered;
        public event Action<ItemDefinition> ItemCollected;

        public LevelSession(LevelDefinition definition)
        {
            if (definition == null)
                throw new ArgumentNullException(nameof(definition));

            Definition = definition;
            MinimumClues = definition.MinimumClues;
            DiscoveredClues = _clues.AsReadOnly();
            CollectedItems = _items.AsReadOnly();
            Decisions = new ReadOnlyDictionary<string, NarrativeDecision>(_decisions);
        }

        public bool HasClue(ClueDefinition clue) => clue != null && _clueSet.Contains(clue);
        public bool HasItem(ItemDefinition item) => item != null && _itemSet.Contains(item);

        /// <returns>True only on first discovery.</returns>
        public bool DiscoverClue(ClueDefinition clue)
        {
            if (clue == null)
                throw new ArgumentNullException(nameof(clue));
            if (!_clueSet.Add(clue))
                return false;

            _clues.Add(clue);
            if (clue.CountsTowardExit)
                QualifiedClueCount++;
            ClueDiscovered?.Invoke(clue);
            return true;
        }

        /// <returns>True only on first pickup. Items are reusable by default.</returns>
        public bool CollectItem(ItemDefinition item)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (!_itemSet.Add(item))
                return false;

            _items.Add(item);
            ItemCollected?.Invoke(item);
            return true;
        }

        /// <summary>
        /// One answer per topic; revisiting a topic replaces rather than stacks its answer.
        /// IDs are case-sensitive authored keys scoped to the level.
        /// </summary>
        public void RecordDecision(string topicId, string choiceId, ClaimAccuracy accuracy)
        {
            if (string.IsNullOrWhiteSpace(topicId))
                throw new ArgumentException("A topic ID is required.", nameof(topicId));
            if (string.IsNullOrWhiteSpace(choiceId))
                throw new ArgumentException("A choice ID is required.", nameof(choiceId));
            if (!Enum.IsDefined(typeof(ClaimAccuracy), accuracy))
                throw new ArgumentOutOfRangeException(nameof(accuracy));

            _decisions[topicId] = new NarrativeDecision(topicId, choiceId, accuracy, _clues);
        }
    }
}
