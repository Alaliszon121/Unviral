namespace InvestigationGame
{
    public sealed class ExitInteractable : Interactable
    {
        public override string GetPrompt(InteractionContext context) =>
            context.Session.CanLeaveInvestigation
                ? "Leave crime scene"
                : $"Exit locked — evidence {context.Session.QualifiedClueCount}/{context.Session.MinimumClues}";

        public override bool TryInteract(InteractionContext context)
        {
            if (!context.Session.CanLeaveInvestigation)
            {
                context.Notify("Find more qualifying evidence before leaving.");
                return false;
            }
            return context.RequestExit();
        }
    }
}
