using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace InvestigationGame.Editor
{
    internal static class DialogueAuthoringValidation
    {
        [MenuItem("Tools/UNVIRAL/Validation/Validate Selected Dialogue", true)]
        [MenuItem("Assets/UNVIRAL/Validate Selected Dialogue", true)]
        private static bool CanValidate() => Selection.objects.OfType<DialogueNode>().Any();

        [MenuItem("Tools/UNVIRAL/Validation/Validate Selected Dialogue")]
        [MenuItem("Assets/UNVIRAL/Validate Selected Dialogue")]
        private static void Validate()
        {
            var remaining = new Stack<DialogueNode>(Selection.objects.OfType<DialogueNode>());
            var visited = new HashSet<DialogueNode>();
            int warnings = 0;
            while (remaining.Count > 0)
            {
                DialogueNode node = remaining.Pop();
                if (node == null || !visited.Add(node))
                    continue;

                void Warn(string message)
                {
                    warnings++;
                    Debug.LogWarning($"{node.name}: {message}", node);
                }

                if (string.IsNullOrWhiteSpace(node.Text))
                    Warn("Dialogue text is empty.");
                if (node.RequiredClues != null && node.RequiredClues.Any(clue => clue == null))
                    Warn("Required Clues contains an empty reference.");
                if (node.RequiredClues != null && node.RequiredClues.Count > 0 && node.Fallback == null)
                    Warn("Hidden node ends the dialogue because no Fallback is assigned.");
                if (node.Choices.Count > 0 && node.Next != null)
                    Warn("Next is ignored on a node with choices. Wire the choices individually.");

                bool hasUnconditionalChoice = false;
                foreach (var choice in node.Choices)
                {
                    if (choice == null)
                    {
                        Warn("Choices contains a missing element.");
                        continue;
                    }
                    if (string.IsNullOrWhiteSpace(choice.Label))
                        Warn("A choice has an empty label and will not be shown.");
                    else if (choice.RequiredClues == null || choice.RequiredClues.Count == 0)
                        hasUnconditionalChoice = true;
                    if (choice.RequiredClues != null && choice.RequiredClues.Any(clue => clue == null))
                        Warn($"Choice '{choice.Label}' has an empty clue reference.");
                    if (choice.RecordsDecision &&
                        (string.IsNullOrWhiteSpace(choice.TopicId) || string.IsNullOrWhiteSpace(choice.ChoiceId)))
                        Warn($"Choice '{choice.Label}' records a decision but has missing IDs.");
                    if (choice.Next != null)
                        remaining.Push(choice.Next);
                }
                if (node.Choices.Count > 0 && !hasUnconditionalChoice && node.Fallback == null)
                    Warn("All choices can be hidden; no Fallback is assigned, so dialogue may end.");

                // Visible cycles may be deliberate. A cycle of fallback links can
                // become an invisible loop, and is always worth reviewing.
                var fallbackChain = new HashSet<DialogueNode>();
                DialogueNode link = node;
                while (link != null)
                {
                    if (!fallbackChain.Add(link))
                    {
                        Warn("Fallback links contain a cycle; check conditions.");
                        break;
                    }
                    link = link.Fallback;
                }

                if (node.Next != null)
                    remaining.Push(node.Next);
                if (node.Fallback != null)
                    remaining.Push(node.Fallback);
            }

            Debug.Log($"Dialogue authoring validation: {visited.Count} node(s), {warnings} warning(s).");
        }
    }
}
