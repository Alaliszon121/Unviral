using System;
using System.Collections.Generic;

namespace InvestigationGame.Editor
{
    /// <summary>Runs the same cursor and ending resolver against an isolated, disposable session.</summary>
    public sealed class NarrativeGraphPreview
    {
        public LevelSession Session { get; }
        public DialogueCursor Cursor { get; private set; }
        public bool IsFriendConversation { get; }
        public bool IsEnding { get; private set; }
        public EndingDefinition SelectedEnding { get; private set; }

        public NarrativeGraphPreview(LevelDefinition level, DialogueNode root, IEnumerable<ClueDefinition> evidence)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            if (root == null) throw new ArgumentNullException(nameof(root));
            Session = new LevelSession(level);
            foreach (var clue in evidence)
                if (clue != null) Session.DiscoverClue(clue);
            IsFriendConversation = level.FriendConversation == root;
            Cursor = new DialogueCursor(Session, root);
            CheckEnding();
        }

        public bool Advance()
        {
            if (!Cursor.TryAdvance()) return false;
            CheckEnding();
            return true;
        }

        public bool Choose(int index)
        {
            if (index < 0 || index >= Cursor.AvailableChoices.Count ||
                !Cursor.TryChoose(Cursor.AvailableChoices[index])) return false;
            CheckEnding();
            return true;
        }

        public bool StartEnding()
        {
            if (!Cursor.IsComplete || !string.IsNullOrEmpty(Cursor.Error) ||
                IsEnding || SelectedEnding == null || SelectedEnding.Narration == null) return false;
            IsEnding = true;
            Cursor = new DialogueCursor(Session, SelectedEnding.Narration);
            return true;
        }

        private void CheckEnding()
        {
            if (IsFriendConversation && !IsEnding && Cursor.IsComplete && string.IsNullOrEmpty(Cursor.Error))
                SelectedEnding = EndingResolver.Resolve(Session);
        }
    }
}
