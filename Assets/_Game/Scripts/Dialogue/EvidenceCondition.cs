using System.Collections.Generic;

namespace InvestigationGame
{
    public static class EvidenceCondition
    {
        public static bool AllFound(LevelSession session, IReadOnlyList<ClueDefinition> required)
        {
            if (session == null)
                return false;
            if (required == null)
                return true;
            foreach (var clue in required)
                if (clue == null || !session.HasClue(clue))
                    return false;
            return true;
        }

        public static bool NoneFound(LevelSession session, IReadOnlyList<ClueDefinition> forbidden)
        {
            if (session == null)
                return false;
            if (forbidden == null)
                return true;
            foreach (var clue in forbidden)
                if (clue == null || session.HasClue(clue))
                    return false;
            return true;
        }
    }
}
