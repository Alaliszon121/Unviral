using System;
using UnityEngine;

namespace InvestigationGame
{
    /// <summary>Stable serialized binding between an editable prefab and a runtime presenter.
    /// Layout, names, graphics, and hierarchy can change without changing the code.</summary>
    public sealed class UiLayout : MonoBehaviour
    {
        [Serializable]
        public sealed class Slot
        {
            public string key;
            public UnityEngine.Object target;
        }

        [Serializable]
        public sealed class Copy
        {
            public string key;
            [TextArea(1, 4)] public string value;
        }

        [Tooltip("Presenter bindings. Reassign a target if replacing a component; keep the key.")]
        public Slot[] slots = Array.Empty<Slot>();
        [Tooltip("Editable runtime messages. Preserve tokens such as {count} and {name}.")]
        public Copy[] messages = Array.Empty<Copy>();

        public T Get<T>(string key) where T : UnityEngine.Object
        {
            foreach (var slot in slots)
                if (slot != null && slot.key == key && slot.target is T target && target != null)
                    return target;
            throw new InvalidOperationException($"UI layout '{name}' needs a {typeof(T).Name} binding for '{key}'.");
        }

        public string Message(string key)
        {
            foreach (var entry in messages)
                if (entry != null && entry.key == key) return entry.value ?? "";
            throw new InvalidOperationException($"UI layout '{name}' needs a message for '{key}'.");
        }

        public static UiLayout Spawn(Transform parent, UiLayout prefab, string defaultName)
        {
            if (prefab == null)
            {
                var asset = Resources.Load<GameObject>("GameUI/" + defaultName);
                if (asset != null) prefab = asset.GetComponent<UiLayout>();
            }
            if (prefab == null)
                throw new InvalidOperationException($"Missing GameUI/{defaultName}. Run Tools > UNVIRAL > Maintenance > Restore Missing UI Prefabs.");
            var instance = Instantiate(prefab, parent, false);
            foreach (var slot in instance.slots)
                if (slot != null && slot.key != null && slot.key.EndsWith("Template", StringComparison.Ordinal) &&
                    slot.target is UiLayout template && template.transform.IsChildOf(instance.transform))
                    template.gameObject.SetActive(false);
            FontScaler.Attach(instance.gameObject);
            instance.gameObject.SetActive(true);
            return instance;
        }

        public UiLayout SpawnRow(string key, Transform parent)
        {
            var row = Instantiate(Get<UiLayout>(key), parent, false);
            row.gameObject.SetActive(true);
            return row;
        }
    }
}
