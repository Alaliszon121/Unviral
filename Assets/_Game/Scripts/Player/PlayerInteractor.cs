using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace InvestigationGame
{
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [Min(0.1f)] [SerializeField] private float reach = 2.5f;
        [SerializeField] private LayerMask interactionMask = Physics.DefaultRaycastLayers;

        private InputModeRouter _input;
        private InteractionContext _context;
        private InvestigationHud _hud;

        public Camera ViewCamera => viewCamera;
        public float Reach => reach;

        public void Initialize(InputModeRouter input, InteractionContext context, InvestigationHud hud)
        {
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _hud = hud != null ? hud : throw new ArgumentNullException(nameof(hud));
            if (viewCamera == null)
                throw new InvalidOperationException("PlayerInteractor needs a view camera.");
        }

        private bool CanInteract => _context != null && _input != null &&
                                    _input.Mode == InputMode.Exploration;

        public Interactable FindTarget()
        {
            if (!CanInteract || viewCamera == null)
                return null;

            // Closest hit only: an opaque wall blocks interaction with evidence behind it.
            Ray ray = new Ray(viewCamera.transform.position, viewCamera.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, reach, interactionMask, QueryTriggerInteraction.Ignore))
                return null;

            var target = hit.collider.GetComponentInParent<Interactable>();
            return target != null && target.isActiveAndEnabled ? target : null;
        }

        public bool TryInteract()
        {
            var target = FindTarget();
            return target != null && target.TryInteract(_context);
        }

        private void Update()
        {
            if (!CanInteract)
            {
                if (_hud != null)
                    _hud.SetPrompt(null);
                return;
            }

            var target = FindTarget();
            _hud.SetPrompt(target != null ? target.GetPrompt(_context) : null);

            if (target != null && _input.FindGameplayAction("Interact")?.WasPressedThisFrame() == true)
                target.TryInteract(_context);
        }
    }
}
