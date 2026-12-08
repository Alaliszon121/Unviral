using UnityEngine;

namespace InvestigationGame
{
    /// <summary>A small Unity-native contract; world objects never read player input themselves.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public abstract string GetPrompt(InteractionContext context);
        public abstract bool TryInteract(InteractionContext context);
    }
}
