using System;

namespace InvestigationGame
{
    /// <summary>Explicit runtime services available to world interactions.</summary>
    public sealed class InteractionContext
    {
        public LevelSession Session { get; }
        private readonly Func<ClueInteractable, string, bool> _inspect;
        private readonly Func<bool> _leave;
        private readonly Action<string> _feedback;

        public InteractionContext(LevelSession session, Func<ClueInteractable, string, bool> inspect,
            Func<bool> leave, Action<string> feedback)
        {
            Session = session ?? throw new ArgumentNullException(nameof(session));
            _inspect = inspect ?? throw new ArgumentNullException(nameof(inspect));
            _leave = leave ?? throw new ArgumentNullException(nameof(leave));
            _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        }

        public bool Inspect(ClueInteractable clue, string text) => _inspect(clue, text);
        public bool RequestExit() => _leave();
        public void Notify(string message) => _feedback(message);
    }
}
