using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace InvestigationGame.Editor
{
    /// <summary>Editor adapter over the actual serialized dialogue assets, never a second graph model.</summary>
    public static class NarrativeGraphModel
    {
        public const int Next = -1;
        public const int Fallback = -2;
        public const float NodeWidth = 280f;
        public const float HeaderHeight = 96f;
        public const float PortHeight = 26f;

        public readonly struct Link
        {
            public readonly DialogueNode Source;
            public readonly int Slot;
            public readonly DialogueNode Target;
            public Link(DialogueNode source, int slot, DialogueNode target)
            {
                Source = source; Slot = slot; Target = target;
            }
        }

        public static IEnumerable<Link> Links(DialogueNode node)
        {
            if (node == null) yield break;
            yield return new Link(node, Next, node.Next);
            yield return new Link(node, Fallback, node.Fallback);
            for (int i = 0; i < node.Choices.Count; i++)
                yield return new Link(node, i, node.Choices[i]?.Next);
        }

        // Includes ignored Next links so existing authoring mistakes remain inspectable.
        public static List<DialogueNode> Collect(IEnumerable<DialogueNode> roots)
        {
            var result = new List<DialogueNode>();
            var visited = new HashSet<DialogueNode>();
            var queue = new Queue<DialogueNode>();
            foreach (var root in roots)
                if (root != null && visited.Add(root)) queue.Enqueue(root);
            while (queue.Count > 0)
            {
                var node = queue.Dequeue();
                result.Add(node);
                foreach (var link in Links(node))
                    if (link.Target != null && visited.Add(link.Target)) queue.Enqueue(link.Target);
            }
            return result;
        }

        public static float Height(DialogueNode node) =>
            HeaderHeight + PortHeight * (2 + node.Choices.Count) + 10f;

        public static Dictionary<DialogueNode, Vector2> AutoLayout(DialogueNode root, IEnumerable<DialogueNode> extra)
        {
            var positions = new Dictionary<DialogueNode, Vector2>();
            var depths = new Dictionary<DialogueNode, int>();
            var nodes = new List<DialogueNode>();
            int startDepth = 0;
            foreach (var seed in new[] { root }.Concat(extra))
            {
                if (seed == null || depths.ContainsKey(seed)) continue;
                var queue = new Queue<DialogueNode>();
                depths.Add(seed, startDepth);
                queue.Enqueue(seed);
                int maxDepth = startDepth;
                while (queue.Count > 0)
                {
                    var node = queue.Dequeue();
                    nodes.Add(node);
                    int depth = depths[node];
                    maxDepth = Mathf.Max(maxDepth, depth);
                    foreach (var link in Links(node))
                    {
                        if (link.Target == null || depths.ContainsKey(link.Target)) continue;
                        depths.Add(link.Target, depth + 1);
                        queue.Enqueue(link.Target);
                    }
                }
                startDepth = maxDepth + 1;
            }

            var rows = new Dictionary<int, float>();
            foreach (var node in nodes)
            {
                int col = depths[node];
                rows.TryGetValue(col, out float y);
                positions[node] = new Vector2(col * (NodeWidth + 95f), y);
                rows[col] = y + Height(node) + 40f;
            }
            return positions;
        }

        public static bool SetLink(DialogueNode source, int slot, DialogueNode target)
        {
            if (source == null || (slot != Next && slot != Fallback &&
                (slot < 0 || slot >= source.Choices.Count || source.Choices[slot] == null))) return false;
            using var data = new SerializedObject(source);
            var property = slot == Next ? data.FindProperty("next") :
                slot == Fallback ? data.FindProperty("fallback") :
                data.FindProperty("choices").GetArrayElementAtIndex(slot).FindPropertyRelative("next");
            if (property == null || property.objectReferenceValue == target) return false;
            Undo.SetCurrentGroupName(target != null ? "Connect dialogue" : "Disconnect dialogue");
            property.objectReferenceValue = target;
            return data.ApplyModifiedProperties();
        }

        public static bool AddChoice(DialogueNode node)
        {
            if (node == null) return false;
            using var data = new SerializedObject(node);
            Undo.SetCurrentGroupName("Add dialogue answer");
            var choices = data.FindProperty("choices");
            int index = choices.arraySize;
            choices.arraySize++;
            var choice = choices.GetArrayElementAtIndex(index);
            // Unity may duplicate the previous array element on expansion. Reset every field.
            choice.FindPropertyRelative("label").stringValue = "New answer";
            choice.FindPropertyRelative("requiredClues").arraySize = 0;
            choice.FindPropertyRelative("next").objectReferenceValue = null;
            choice.FindPropertyRelative("recordsDecision").boolValue = false;
            choice.FindPropertyRelative("topicId").stringValue = "";
            choice.FindPropertyRelative("choiceId").stringValue = "";
            choice.FindPropertyRelative("accuracy").enumValueIndex = (int)ClaimAccuracy.Uncertain;
            return data.ApplyModifiedProperties();
        }

        public static bool RemoveChoice(DialogueNode node, int index)
        {
            if (node == null || index < 0 || index >= node.Choices.Count) return false;
            using var data = new SerializedObject(node);
            Undo.SetCurrentGroupName("Remove dialogue answer");
            data.FindProperty("choices").DeleteArrayElementAtIndex(index);
            return data.ApplyModifiedProperties();
        }

        public static bool MoveChoice(DialogueNode node, int from, int to)
        {
            if (node == null || from == to || from < 0 || to < 0 ||
                from >= node.Choices.Count || to >= node.Choices.Count) return false;
            using var data = new SerializedObject(node);
            Undo.SetCurrentGroupName("Reorder dialogue answers");
            data.FindProperty("choices").MoveArrayElement(from, to);
            return data.ApplyModifiedProperties();
        }
    }
}
