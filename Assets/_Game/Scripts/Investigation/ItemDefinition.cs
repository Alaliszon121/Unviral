using UnityEngine;

namespace InvestigationGame
{
    [CreateAssetMenu(menuName = "UNVIRAL/Investigation/Item", fileName = "Item_New")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField] private Sprite icon;

        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public Sprite Icon => icon;
    }
}
