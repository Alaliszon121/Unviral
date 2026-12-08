using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace InvestigationGame
{
    /// <summary>
    /// A camera-space, render-only inspection proxy. Never instantiates the original
    /// GameObject or its behaviours, physics, audio, lights, or gameplay state.
    /// </summary>
    public sealed class InspectionPresenter : MonoBehaviour
    {
        [SerializeField, Min(.01f)] private float degreesPerPixel = .35f;
        [SerializeField, Min(0f)] private float enterDuration = .22f;

        private readonly List<Renderer> _hidden = new();
        private Camera _camera;
        private InputModeRouter _input;
        private Transform _pivot;
        private float _originalNear;
        private bool _changedNear;
        private float _fitScale;
        private float _elapsed;
        private Vector3 _targetPosition;
        private Vector2 _lastFrameSize;
        private float _sourceRadius;
        private float _depthFactor = 1f;

        public bool IsActive => _pivot != null;
        public Transform PreviewRoot => _pivot;

        public void Initialize(Camera camera, InputModeRouter input)
        {
            _camera = camera != null ? camera : throw new ArgumentNullException(nameof(camera));
            _input = input ?? throw new ArgumentNullException(nameof(input));
        }

        public bool TryOpen(ClueInteractable clue)
        {
            if (IsActive || _camera == null || _input == null || clue == null ||
                !clue.PhysicalInspection || _camera.orthographic)
                return false;

            Transform source = clue.InspectionVisual;
            if (source == null || _camera.transform.IsChildOf(source) ||
                source.IsChildOf(_camera.transform) || (_camera.cullingMask & (1 << 2)) == 0)
                return false;

            try
            {
                var pivotObject = new GameObject("Inspection Preview");
                pivotObject.layer = 2; // built-in Ignore Raycast; no project layer changes
                _pivot = pivotObject.transform;
                _pivot.SetParent(_camera.transform, false);
                var visual = CopyTree(source, _pivot, true);
                if (visual == null || !TryGetBounds(_pivot, out Bounds bounds))
                {
                    Close();
                    return false;
                }

                _sourceRadius = bounds.extents.magnitude;
                if (!InspectionFraming.TryGetScale(_sourceRadius, _camera.fieldOfView,
                    _camera.aspect, out _fitScale))
                {
                    Close();
                    return false;
                }

                // Bounds are measured in pivot-local coordinates before any fit or rotation.
                visual.localPosition = -bounds.center;
                _pivot.localRotation = Quaternion.Euler(clue.InspectionEulerAngles);
                _elapsed = 0f;
                _originalNear = _camera.nearClipPlane;
                _camera.nearClipPlane = Mathf.Min(_originalNear, InspectionFraming.NearPlane);
                _changedNear = true;
                _depthFactor = 1f;
                UpdateTarget();
                // Normal placement stays very close to the eye. In tight scenery,
                // try an even closer proportional fit before using text-only fallback.
                if (!HasClearance())
                {
                    _depthFactor = .5f;
                    UpdateTarget();
                    if (!HasClearance())
                    {
                        Close();
                        return false;
                    }
                }
                ApplyEntrance(enterDuration <= 0f ? 1f : 0f);

                // Only hide the original world mesh after the proxy is successfully built.
                foreach (var renderer in clue.WorldVisual.GetComponentsInChildren<Renderer>(false))
                {
                    if (renderer == null || !renderer.enabled)
                        continue;
                    _hidden.Add(renderer);
                    renderer.enabled = false;
                }
                return true;
            }
            catch (Exception exception)
            {
                Close();
                Debug.LogWarning("Physical inspection unavailable: " + exception.Message, clue);
                return false;
            }
        }

        private static Transform CopyTree(Transform source, Transform parent, bool root)
        {
            if (!source.gameObject.activeSelf)
                return null;
            var obj = new GameObject(source.name + " (visual)");
            obj.layer = 2;
            var target = obj.transform;
            target.SetParent(parent, false);
            target.localPosition = root ? Vector3.zero : source.localPosition;
            target.localRotation = root ? Quaternion.identity : source.localRotation;
            target.localScale = root ? source.lossyScale : source.localScale;

            // Copy only static, currently visible mesh data. A custom visual prefab can
            // stand in for a skinned/animated or non-mesh world object.
            var filter = source.GetComponent<MeshFilter>();
            var renderer = source.GetComponent<MeshRenderer>();
            var materials = renderer != null ? renderer.sharedMaterials : null;
            if (filter != null && filter.sharedMesh != null && renderer != null &&
                renderer.enabled && !renderer.forceRenderingOff && materials.Length > 0)
            {
                obj.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var copy = obj.AddComponent<MeshRenderer>();
                copy.sharedMaterials = materials;
                copy.shadowCastingMode = ShadowCastingMode.Off;
                copy.receiveShadows = false;
                copy.lightProbeUsage = LightProbeUsage.Off;
                copy.reflectionProbeUsage = ReflectionProbeUsage.Off;
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                if (!block.isEmpty) copy.SetPropertyBlock(block);
                for (int i = 0; i < materials.Length; i++)
                {
                    block.Clear();
                    renderer.GetPropertyBlock(block, i);
                    if (!block.isEmpty) copy.SetPropertyBlock(block, i);
                }
            }

            foreach (Transform child in source)
                CopyTree(child, target, false);

            return target;
        }

        private static bool TryGetBounds(Transform pivot, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            var pivotInverse = pivot.worldToLocalMatrix;
            foreach (var filter in pivot.GetComponentsInChildren<MeshFilter>(false))
            {
                if (filter.sharedMesh == null) continue;
                Bounds local = filter.sharedMesh.bounds;
                Matrix4x4 matrix = pivotInverse * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 offset = new Vector3(
                        (i & 1) == 0 ? -local.extents.x : local.extents.x,
                        (i & 2) == 0 ? -local.extents.y : local.extents.y,
                        (i & 4) == 0 ? -local.extents.z : local.extents.z);
                    Vector3 point = matrix.MultiplyPoint3x4(local.center + offset);
                    if (!InspectionFraming.Finite(point.x) || !InspectionFraming.Finite(point.y) ||
                        !InspectionFraming.Finite(point.z))
                        return false;
                    if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                    else bounds.Encapsulate(point);
                }
            }
            return found;
        }

        private void UpdateTarget()
        {
            _lastFrameSize = new Vector2(_camera.aspect, _camera.fieldOfView);
            _targetPosition = _camera.transform.InverseTransformPoint(_camera.ViewportToWorldPoint(
                new Vector3(.5f, InspectionFraming.ViewportY, InspectionFraming.Depth * _depthFactor)));
        }

        private bool HasClearance()
        {
            Vector3 center = _camera.transform.TransformPoint(_targetPosition);
            Vector3 delta = center - _camera.transform.position;
            float radius = _sourceRadius * _fitScale * _depthFactor;
            return !Physics.CheckSphere(center, radius, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) &&
                !Physics.Raycast(_camera.transform.position, delta.normalized, delta.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void ApplyEntrance(float t)
        {
            float eased = Mathf.SmoothStep(0f, 1f, t);
            _pivot.localPosition = _targetPosition + Vector3.down * (.045f * _depthFactor * (1f - eased));
            _pivot.localScale = Vector3.one * (_fitScale * _depthFactor * Mathf.Lerp(.25f, 1f, eased));
        }

        private void LateUpdate()
        {
            if (!IsActive || _camera == null || _input == null)
                return;

            if (_input.Mode != InputMode.Inspection)
                return;

            if (_lastFrameSize != new Vector2(_camera.aspect, _camera.fieldOfView) &&
                InspectionFraming.TryGetScale(_sourceRadius, _camera.fieldOfView,
                    _camera.aspect, out float fit))
            {
                _fitScale = fit;
                UpdateTarget();
            }

            _elapsed += Time.unscaledDeltaTime;
            ApplyEntrance(enterDuration <= 0f ? 1f : Mathf.Clamp01(_elapsed / enterDuration));
            if (_input.FindGameplayAction("RotateHold")?.IsPressed() == true &&
                _input.FindGameplayAction("RotateHold")?.WasPressedThisFrame() != true)
                TryRotate(_input.FindGameplayAction("Rotate")?.ReadValue<Vector2>() ?? Vector2.zero);
        }

        /// <summary>Camera-relative axes, no Euler clamping and no deltaTime multiplier.</summary>
        public bool TryRotate(Vector2 mouseDelta)
        {
            if (!IsActive || _input == null || _input.Mode != InputMode.Inspection ||
                !InspectionFraming.Finite(mouseDelta.x) || !InspectionFraming.Finite(mouseDelta.y) ||
                mouseDelta.sqrMagnitude <= 0f)
                return false;
            // Limit spikes caused by focus/cursor changes, not the final object orientation.
            mouseDelta = new Vector2(Mathf.Clamp(mouseDelta.x, -500f, 500f),
                Mathf.Clamp(mouseDelta.y, -500f, 500f));
            mouseDelta = Vector2.ClampMagnitude(mouseDelta, 500f);
            float sensitivity = Mathf.Max(.01f, degreesPerPixel);
            Quaternion horizontal = Quaternion.AngleAxis(-mouseDelta.x * sensitivity, Vector3.up);
            Quaternion vertical = Quaternion.AngleAxis(mouseDelta.y * sensitivity, Vector3.right);
            _pivot.localRotation = horizontal * vertical * _pivot.localRotation;
            return true;
        }

        public void Close()
        {
            if (_pivot != null)
            {
                _pivot.gameObject.SetActive(false); // deferred Destroy cannot leave a visible duplicate
                Destroy(_pivot.gameObject);
                _pivot = null;
            }
            foreach (var renderer in _hidden)
                if (renderer != null) renderer.enabled = true;
            _hidden.Clear();

            if (_changedNear && _camera != null)
                _camera.nearClipPlane = _originalNear;
            _changedNear = false;
        }

        private void OnDisable() => Close();
    }
}
