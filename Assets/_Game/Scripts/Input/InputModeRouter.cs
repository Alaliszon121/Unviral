using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace InvestigationGame
{
    /// <summary>Scene-local owner of an independent copy of the authored input actions.</summary>
    public sealed class InputModeRouter : MonoBehaviour
    {
        [SerializeField] private InputActionAsset controls;
        [SerializeField] private InputSystemUIInputModule uiModule;

        private InputActionAsset _runtime;
        private InputActionMap _gameplay;
        private InputActionMap _ui;
        private readonly List<InputActionReference> _uiReferences = new();

        public InputMode Mode { get; private set; }
        public bool UiEnabled => _ui != null && _ui.enabled;

        public void Initialize()
        {
            if (_runtime != null)
                return;
            if (controls == null || uiModule == null)
                throw new InvalidOperationException("Input router is missing controls or the UI module.");

            // Missing gameplay actions should fail at startup, not halfway through a demo.
            ValidateMap("Exploration", "Move", "Look", "Interact", "Pause");
            ValidateMap("Dialogue", "Advance", "Cancel");
            ValidateMap("Cinematic", "Skip");
            ValidateMap("Inspection", "Rotate", "RotateHold", "Advance", "Close");
            ValidateMap("UI", "Point", "Click", "Navigate", "Submit", "ScrollWheel");

            uiModule.enabled = false;
            _runtime = Instantiate(controls);
            _runtime.Disable();

            _ui = _runtime.FindActionMap("UI", true);

            // Remove defaults before assigning references to the private runtime clone.
            uiModule.actionsAsset = _runtime;
            uiModule.point = Reference("Point");
            uiModule.leftClick = Reference("Click");
            uiModule.move = Reference("Navigate");
            uiModule.submit = Reference("Submit");
            uiModule.scrollWheel = Reference("ScrollWheel");
            uiModule.cancel = null;
            uiModule.rightClick = null;
            uiModule.middleClick = null;
            uiModule.trackedDevicePosition = null;
            uiModule.trackedDeviceOrientation = null;
        }

        private void ValidateMap(string mapName, params string[] actions)
        {
            var map = controls.FindActionMap(mapName, true);
            foreach (string action in actions)
                map.FindAction(action, true);
        }

        private InputActionReference Reference(string action)
        {
            var reference = InputActionReference.Create(_ui.FindAction(action, true));
            _uiReferences.Add(reference);
            return reference;
        }

        public void SetMode(InputMode mode, bool enableUi, bool unlockCursor)
        {
            Initialize();

            string mapName = mode switch
            {
                InputMode.Exploration => "Exploration",
                InputMode.Dialogue => "Dialogue",
                InputMode.Cinematic => "Cinematic",
                InputMode.Inspection => "Inspection",
                _ => null
            };

            InputActionMap next = mapName == null ? null : _runtime.FindActionMap(mapName, true);
            if (_gameplay != next)
            {
                _gameplay?.Disable();
                _gameplay = next;
                _gameplay?.Enable();
            }

            if (enableUi)
            {
                _ui.Enable();
                if (!uiModule.enabled)
                    uiModule.enabled = true;
            }
            else
            {
                if (uiModule.enabled)
                    uiModule.enabled = false;
                _ui.Disable();
            }

            Mode = mode;
            Cursor.lockState = unlockCursor ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = unlockCursor;
        }

        // For future gameplay components; only the active gameplay map is returned.
        public InputAction FindGameplayAction(string name) => _gameplay?.FindAction(name);

        private void OnDisable()
        {
            if (uiModule != null)
                uiModule.enabled = false;
            if (_runtime != null)
                _runtime.Disable();
            _gameplay = null;
            Mode = InputMode.Disabled;
        }

        private void OnDestroy()
        {
            if (uiModule != null)
                uiModule.enabled = false;
            if (_runtime != null)
                _runtime.Disable();
            foreach (var reference in _uiReferences)
                if (reference != null)
                    Destroy(reference);
            if (_runtime != null)
                Destroy(_runtime);
        }
    }
}
