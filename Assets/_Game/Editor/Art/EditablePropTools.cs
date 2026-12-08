using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace InvestigationGame.Editor
{
    /// <summary>Designer tools for existing and generated props. No runtime components or scene replacement.</summary>
    public static class EditablePropTools
    {
        [MenuItem("Tools/UNVIRAL/Art/Fit Selected Prop Box Collider", true)]
        public static bool CanFitSelected()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return false;
            var selected = Selection.activeGameObject;
            if (selected == null || EditorUtility.IsPersistent(selected)) return false;
            var prop = selected.GetComponentInParent<Interactable>();
            return prop != null && prop.GetComponent<BoxCollider>() != null;
        }

        [MenuItem("Tools/UNVIRAL/Art/Fit Selected Prop Box Collider")]
        public static void FitSelected()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before fitting a prop collider.");
            var selected = Selection.activeGameObject;
            if (selected == null || EditorUtility.IsPersistent(selected))
                throw new InvalidOperationException("Select a scene prop or open a prefab in Prefab Mode.");
            var prop = selected.GetComponentInParent<Interactable>();
            if (prop == null)
                throw new InvalidOperationException("Select an interactable prop or one of its visual children.");
            var box = prop.GetComponent<BoxCollider>();
            if (box == null)
                throw new InvalidOperationException("The interactable needs a BoxCollider on its root. Existing custom colliders are not altered.");

            Transform visual = prop is ClueInteractable clue ? clue.WorldVisual : prop.transform.Find("Visual");
            if (visual == null) visual = prop.transform;
            if (!TryGetMeshBounds(visual, box.transform, out Bounds bounds))
                throw new InvalidOperationException("No static meshes were found in the prop visual.");

            Undo.RecordObject(box, "Fit prop box collider");
            box.center = bounds.center;
            box.size = bounds.size;
            PrefabUtility.RecordPrefabInstancePropertyModifications(box);
            EditorSceneManager.MarkSceneDirty(box.gameObject.scene);
            Selection.activeGameObject = prop.gameObject;
        }

        public static bool TryGetMeshBounds(Transform visual, Transform relativeTo, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (var filter in visual.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                Bounds local = filter.sharedMesh.bounds;
                Matrix4x4 matrix = relativeTo.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 sign = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                    Vector3 point = matrix.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, sign));
                    if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                    else bounds.Encapsulate(point);
                }
            }
            return found;
        }
    }
}
