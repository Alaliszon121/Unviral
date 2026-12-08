using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace InvestigationGame.Editor
{
    /// <summary>Editor-only positions and draft node membership; links live exclusively in DialogueNode assets.</summary>
    public sealed class NarrativeGraphLayout : ScriptableObject
    {
        [Serializable]
        private sealed class Entry
        {
            public DialogueNode node;
            public Vector2 position;
        }

        [SerializeField, HideInInspector] private DialogueNode root;
        [SerializeField, HideInInspector] private List<Entry> entries = new();

        public DialogueNode Root => root;
        public IEnumerable<DialogueNode> Members => entries.Where(entry => entry != null && entry.node != null)
            .Select(entry => entry.node).Distinct();

        public void Initialize(DialogueNode start)
        {
            if (start == null) throw new ArgumentNullException(nameof(start));
            if (root != null) throw new InvalidOperationException("A layout is bound to one dialogue root.");
            root = start;
            entries.Clear();
            foreach (var pair in NarrativeGraphModel.AutoLayout(root, Array.Empty<DialogueNode>()))
                entries.Add(new Entry { node = pair.Key, position = pair.Value });
            EditorUtility.SetDirty(this);
        }

        public Dictionary<DialogueNode, Vector2> Positions()
        {
            var positions = new Dictionary<DialogueNode, Vector2>();
            foreach (var entry in entries)
                if (entry != null && entry.node != null && IsFinite(entry.position))
                    positions[entry.node] = entry.position;

            // New links made in the normal Inspector appear without mutating this layout on redraw.
            float right = positions.Count == 0 ? 0f : positions.Values.Max(value => value.x) + NarrativeGraphModel.NodeWidth + 95f;
            float y = 0f;
            foreach (var node in NarrativeGraphModel.Collect(new[] { root }.Concat(Members)))
            {
                if (positions.ContainsKey(node)) continue;
                positions[node] = new Vector2(right, y);
                y += NarrativeGraphModel.Height(node) + 40f;
            }
            return positions;
        }

        private static bool IsFinite(Vector2 value) =>
            !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
            !float.IsNaN(value.y) && !float.IsInfinity(value.y);

        public void SetPosition(DialogueNode node, Vector2 position)
        {
            if (node == null || !IsFinite(position)) return;
            Undo.RecordObject(this, "Move narrative node");
            var entry = entries.Find(value => value != null && value.node == node);
            if (entry == null) entries.Add(new Entry { node = node, position = position });
            else entry.position = position;
            EditorUtility.SetDirty(this);
        }

        public void RememberVisibleNodes()
        {
            var missing = Positions().Where(pair => !entries.Any(entry => entry != null && entry.node == pair.Key)).ToArray();
            if (missing.Length == 0) return;
            Undo.RecordObject(this, "Remember narrative nodes");
            foreach (var pair in missing) entries.Add(new Entry { node = pair.Key, position = pair.Value });
            EditorUtility.SetDirty(this);
        }

        public void Arrange()
        {
            var positions = NarrativeGraphModel.AutoLayout(root, Members);
            Undo.RecordObject(this, "Auto layout narrative graph");
            entries = positions.Select(pair => new Entry { node = pair.Key, position = pair.Value }).ToList();
            EditorUtility.SetDirty(this);
        }

        /// <summary>Forget one detached card, never delete its asset. Other cards may still link to it.</summary>
        public bool CanForget(DialogueNode node)
        {
            if (node == null || node == root || !Members.Contains(node)) return false;
            // If reachable from any other visible seed, removing it would not hide it.
            return !NarrativeGraphModel.Collect(new[] { root }.Concat(Members.Where(member => member != node))).Contains(node);
        }

        public bool Forget(DialogueNode node)
        {
            if (!CanForget(node)) return false;
            Undo.RecordObject(this, "Hide detached narrative node");
            entries.RemoveAll(entry => entry != null && entry.node == node);
            EditorUtility.SetDirty(this);
            return true;
        }
    }
}
