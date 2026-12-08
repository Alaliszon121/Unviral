using UnityEngine;
using UnityEngine.Events;

namespace InvestigationGame
{
    /// <summary>Designer-authored one-off or reusable environmental interaction.</summary>
    public sealed class AnimationInteractable : Interactable
    {
        [SerializeField] private string prompt = "Interact";
        [SerializeField] private bool oneShot = true;
        [SerializeField] private UnityEvent onInteract = new UnityEvent();
        private bool _used;

        public override string GetPrompt(InteractionContext context) =>
            oneShot && _used ? null : prompt;

        public override bool TryInteract(InteractionContext context)
        {
            if (!isActiveAndEnabled || (oneShot && _used))
                return false;

            _used = true;
            onInteract.Invoke();
            return true;
        }
    }
}
