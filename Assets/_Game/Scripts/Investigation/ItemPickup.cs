using UnityEngine;

namespace InvestigationGame
{
    public sealed class ItemPickup : Interactable
    {
        [SerializeField] private ItemDefinition item;

        public ItemDefinition Definition => item;

        public override string GetPrompt(InteractionContext context) =>
            item == null ? "Unconfigured item" : "Pick up " + item.DisplayName;

        public override bool TryInteract(InteractionContext context)
        {
            if (!isActiveAndEnabled || item == null)
                return false;

            bool collected = context.Session.CollectItem(item);
            context.Notify(collected ? "Collected: " + item.DisplayName : "Already carrying: " + item.DisplayName);
            gameObject.SetActive(false);
            return true;
        }
    }
}
