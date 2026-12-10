namespace InvestigationGame
{
    public sealed class ExitInteractable : Interactable
    {
        public override string GetPrompt(InteractionContext context) =>
            context.Session.CanLeaveInvestigation
                ? "Wyciągnij wnioski"
                : $"Wyjście zablokowane — dowody: {context.Session.QualifiedClueCount}/{context.Session.MinimumClues}";

        public override bool TryInteract(InteractionContext context)
        {
            if (!context.Session.CanLeaveInvestigation)
            {
                context.Notify("Znajdź więcej wskazówek przed opuszczeniem.");
                return false;
            }
            return context.RequestExit();
        }
    }
}
