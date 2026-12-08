using System;

namespace InvestigationGame
{
    public static class EndingResolver
    {
        /// <summary>Ordered first match, followed by the explicitly authored default.</summary>
        public static EndingDefinition Resolve(LevelSession session)
        {
            if (session == null)
                throw new ArgumentNullException(nameof(session));
            foreach (var ending in session.Definition.Endings)
                if (ending != null && ending.Matches(session))
                    return ending;

            return session.Definition.FallbackEnding;
        }
    }
}
