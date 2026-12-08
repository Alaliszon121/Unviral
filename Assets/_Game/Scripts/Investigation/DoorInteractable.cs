using System.Collections;
using UnityEngine;

namespace InvestigationGame
{
    public sealed class DoorInteractable : Interactable
    {
        [SerializeField] private ItemDefinition requiredItem;
        [SerializeField] private Transform hinge;
        [SerializeField] private float openAngle = -90f;
        [Min(0f)] [SerializeField] private float openDuration = 0.55f;

        public ItemDefinition RequiredItem => requiredItem;
        public bool IsOpen { get; private set; }
        public bool IsOpening { get; private set; }
        private Coroutine _openingRoutine;
        private Transform _openingPivot;
        private Quaternion _endRotation;

        public override string GetPrompt(InteractionContext context)
        {
            if (IsOpen || IsOpening)
                return null;
            if (requiredItem != null && !context.Session.HasItem(requiredItem))
                return "Locked — requires " + requiredItem.DisplayName;
            return "Open door";
        }

        public override bool TryInteract(InteractionContext context)
        {
            if (!isActiveAndEnabled || IsOpen || IsOpening)
                return false;
            if (requiredItem != null && !context.Session.HasItem(requiredItem))
            {
                context.Notify("Locked. Find " + requiredItem.DisplayName + ".");
                return false;
            }

            Transform pivot = hinge != null ? hinge : transform;
            IsOpening = true; // latch before any coroutine or feedback
            context.Notify(requiredItem != null ? "Unlocked with " + requiredItem.DisplayName : "Door opened");
            _openingPivot = pivot;
            _endRotation = pivot.localRotation * Quaternion.Euler(0f, openAngle, 0f);
            _openingRoutine = StartCoroutine(Open(pivot));
            if (!IsOpening) _openingRoutine = null;
            return true;
        }

        private IEnumerator Open(Transform pivot)
        {
            Quaternion start = pivot.localRotation;
            Quaternion end = _endRotation;
            float time = 0f;
            while (time < openDuration)
            {
                time += Time.deltaTime;
                pivot.localRotation = Quaternion.Slerp(start, end, Mathf.SmoothStep(0f, 1f, time / openDuration));
                yield return null;
            }

            CompleteOpening();
        }

        private void CompleteOpening()
        {
            if (_openingPivot != null) _openingPivot.localRotation = _endRotation;
            _openingPivot = null;
            _openingRoutine = null;
            IsOpening = false;
            IsOpen = true;
        }

        private void OnDisable()
        {
            // A designer UnityEvent may disable the door during its animation.
            // Complete the committed action; a re-enabled door must not stay locked forever.
            if (!IsOpening) return;
            if (_openingRoutine != null) StopCoroutine(_openingRoutine);
            CompleteOpening();
        }
    }
}
