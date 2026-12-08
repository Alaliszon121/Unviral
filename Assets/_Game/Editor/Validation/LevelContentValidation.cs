using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace InvestigationGame.Editor
{
    /// <summary>Side-effect-free checks on scene content and authored narrative assets.</summary>
    public static class LevelContentValidation
    {
        public static HashSet<ClueDefinition> ValidateWorld(LevelDefinition level,
            IEnumerable<ClueInteractable> clues, IEnumerable<ItemPickup> pickups,
            IEnumerable<DoorInteractable> doors, IEnumerable<ExitInteractable> exits,
            LevelValidationReport report)
        {
            string location = level.name;
            var placed = new HashSet<ClueDefinition>();
            foreach (var clue in clues)
            {
                if (clue.Definition == null)
                    report.Error("CLUE_MISSING", clue.name, "Assign a ClueDefinition.");
                else if (!placed.Add(clue.Definition))
                    report.Warning("CLUE_DUPLICATE", clue.name,
                        "The same ClueDefinition is placed more than once; it counts only once.");
                if (clue.PhysicalInspection && !clue.InspectionVisual.GetComponentsInChildren<MeshFilter>(true)
                    .Any(mesh => mesh.sharedMesh != null && mesh.GetComponent<MeshRenderer>() != null))
                    report.Warning("CLUE_NO_MESH", clue.name,
                        "No static mesh found. This clue will use text/audio fallback.");
            }

            int qualifying = placed.Count(clue => clue.CountsTowardExit);
            if (qualifying < level.MinimumClues)
                report.Error("EXIT_UNREACHABLE", location,
                    $"Only {qualifying} distinct qualifying clue(s) placed; exit requires {level.MinimumClues}.");
            var exitList = exits.ToArray();
            if (exitList.Length == 0)
                report.Error("EXIT_MISSING", location, "The crime scene needs an ExitInteractable.");
            else if (!exitList.Any(exit => exit.enabled && exit.gameObject.activeInHierarchy))
                report.Warning("EXIT_INACTIVE", location, "Every exit starts inactive or disabled; verify puzzle activation.");

            var items = new HashSet<ItemDefinition>();
            foreach (var pickup in pickups)
            {
                if (pickup.Definition == null)
                    report.Error("ITEM_MISSING", pickup.name, "Assign an ItemDefinition.");
                else
                    items.Add(pickup.Definition);
            }
            foreach (var door in doors)
                if (door.RequiredItem != null && !items.Contains(door.RequiredItem))
                    report.Error("KEY_MISSING", door.name,
                        $"No ItemPickup for required item '{door.RequiredItem.DisplayName}' exists in this crime scene.");
            return placed;
        }

        public static void ValidateNarrative(LevelDefinition level, IEnumerable<ClueDefinition> placedClues,
            LevelValidationReport report)
        {
            string location = level.name;
            var placed = new HashSet<ClueDefinition>(placedClues.Where(clue => clue != null));
            var recorded = new List<DialogueChoice>();
            var roots = new List<DialogueNode>();
            foreach (var clue in placed)
            {
                if (clue.Dialogue == null)
                    report.Warning("CLUE_DIALOGUE_MISSING", clue.name, "No dialogue asset; the interactable's fallback text will be used.");
                else roots.Add(clue.Dialogue);
            }
            if (level.FriendConversation == null)
                report.Warning("FRIEND_DIALOGUE_MISSING", location, "No friend conversation; generic fallback line will be used.");
            else roots.Add(level.FriendConversation);

            // Only decisions made before ending selection can satisfy its requirements.
            ValidateGraph(roots, placed, recorded, report);

            var endingRoots = new List<DialogueNode>();
            var visitedEndings = new HashSet<EndingDefinition>();
            bool unconditionalSeen = false;
            foreach (var ending in level.Endings)
            {
                if (ending == null)
                {
                    report.Error("ENDING_NULL", location, "Endings array contains a missing reference.");
                    continue;
                }
                if (!visitedEndings.Add(ending))
                    report.Warning("ENDING_DUPLICATE", ending.name, "This ending appears more than once.");
                if (unconditionalSeen)
                    report.Warning("ENDING_SHADOWED", ending.name, "An earlier unconditional ending always wins.");
                ValidateEnding(ending, placed, recorded, report);
                unconditionalSeen |= IsUnconditional(ending);
                if (ending.Narration != null) endingRoots.Add(ending.Narration);
            }
            if (level.FallbackEnding == null)
                report.Warning("ENDING_FALLBACK_MISSING", location, "Set a fallback ending to cover unmatched decisions.");
            else
            {
                if (!IsUnconditional(level.FallbackEnding))
                    report.Warning("FALLBACK_IGNORES_RULES", level.FallbackEnding.name,
                        "Fallback ending conditions are ignored. Leave them empty.");
                if (level.FallbackEnding.Narration == null)
                    report.Warning("ENDING_NARRATION_MISSING", level.FallbackEnding.name, "No narration assigned.");
                else endingRoots.Add(level.FallbackEnding.Narration);
            }
            ValidateGraph(endingRoots, placed, null, report);
        }

        private static void ValidateEnding(EndingDefinition ending, HashSet<ClueDefinition> placed,
            List<DialogueChoice> recorded, LevelValidationReport report)
        {
            if (ending.Narration == null)
                report.Warning("ENDING_NARRATION_MISSING", ending.name, "No narration assigned.");
            CheckClues(ending.RequiredClues, placed, ending.name, report);
            CheckClues(ending.ForbiddenClues, placed, ending.name, report, forbidden: true);
            if (ending.RequiredClues != null && ending.ForbiddenClues != null &&
                ending.RequiredClues.Any(clue => clue != null && ending.ForbiddenClues.Contains(clue)))
                report.Error("ENDING_CONFLICT", ending.name, "A clue is required and forbidden by the same ending.");

            if (ending.RequiredDecisions == null) return;
            foreach (var rule in ending.RequiredDecisions)
            {
                if (rule == null || string.IsNullOrWhiteSpace(rule.TopicId) ||
                    !Enum.IsDefined(typeof(ClaimAccuracy), rule.Accuracy))
                {
                    report.Error("ENDING_DECISION_INVALID", ending.name, "A decision rule needs a valid topic and accuracy.");
                    continue;
                }
                if (!recorded.Any(choice => choice.TopicId == rule.TopicId && choice.Accuracy == rule.Accuracy &&
                    (string.IsNullOrWhiteSpace(rule.ChoiceId) || choice.ChoiceId == rule.ChoiceId)))
                    report.Error("ENDING_DECISION_UNKNOWN", ending.name,
                        $"No structurally linked pre-ending choice matches topic '{rule.TopicId}', accuracy '{rule.Accuracy}', choice '{rule.ChoiceId}'.");
            }
            foreach (var group in ending.RequiredDecisions.Where(rule => rule != null).GroupBy(rule => rule.TopicId))
            {
                if (group.Select(rule => rule.Accuracy).Distinct().Count() > 1 ||
                    group.Where(rule => !string.IsNullOrWhiteSpace(rule.ChoiceId))
                        .Select(rule => rule.ChoiceId).Distinct().Count() > 1)
                    report.Error("ENDING_DECISION_CONFLICT", ending.name,
                        $"Conflicting requirements for topic '{group.Key}'; only the latest answer is stored.");
            }
        }

        private static bool IsUnconditional(EndingDefinition ending) =>
            (ending.RequiredClues?.Count ?? 0) == 0 && (ending.ForbiddenClues?.Count ?? 0) == 0 &&
            (ending.RequiredDecisions?.Count ?? 0) == 0;

        /// <summary>Structural graph validation. Use Validate Project for actual placed clue checks.</summary>
        public static void ValidateDialogueGraph(IEnumerable<DialogueNode> roots,
            IEnumerable<ClueDefinition> knownClueAssets, LevelValidationReport report)
        {
            ValidateGraph(roots, new HashSet<ClueDefinition>(knownClueAssets.Where(clue => clue != null)), null, report);
        }

        private static void ValidateGraph(IEnumerable<DialogueNode> roots, HashSet<ClueDefinition> placed,
            List<DialogueChoice> recorded, LevelValidationReport report)
        {
            var pending = new Stack<DialogueNode>(roots);
            var visited = new HashSet<DialogueNode>();
            var decisions = new Dictionary<(string, string), ClaimAccuracy>();
            while (pending.Count > 0)
            {
                var node = pending.Pop();
                if (node == null || !visited.Add(node)) continue;
                string location = node.name;
                if (string.IsNullOrWhiteSpace(node.Text))
                    report.Warning("DIALOGUE_EMPTY", location, "Dialogue text is blank.");
                CheckClues(node.RequiredClues, placed, location, report);
                if ((node.RequiredClues?.Count ?? 0) > 0 && node.Fallback == null)
                    report.Warning("DIALOGUE_NO_FALLBACK", location, "A hidden node ends this conversation without a fallback.");
                if (node.Choices.Count > 0 && node.Next != null)
                    report.Warning("DIALOGUE_NEXT_IGNORED", location, "Next is ignored when Choices are present.");

                bool anyUnconditional = false;
                foreach (var choice in node.Choices)
                {
                    if (choice == null || string.IsNullOrWhiteSpace(choice.Label))
                    {
                        report.Error("CHOICE_EMPTY", location, "A choice needs a nonempty label.");
                        continue;
                    }
                    CheckClues(choice.RequiredClues, placed, location + "/" + choice.Label, report);
                    anyUnconditional |= (choice.RequiredClues?.Count ?? 0) == 0;
                    if (choice.RecordsDecision)
                    {
                        if (string.IsNullOrWhiteSpace(choice.TopicId) || string.IsNullOrWhiteSpace(choice.ChoiceId) ||
                            !Enum.IsDefined(typeof(ClaimAccuracy), choice.Accuracy))
                            report.Error("CHOICE_ID_INVALID", location, "Recorded choice needs valid topic, choice ID and accuracy.");
                        else
                        {
                            var key = (choice.TopicId, choice.ChoiceId);
                            if (decisions.TryGetValue(key, out var previous) && previous != choice.Accuracy)
                                report.Error("CHOICE_ID_CONFLICT", location, $"Choice '{key.Item1}/{key.Item2}' has conflicting accuracy.");
                            decisions[key] = choice.Accuracy;
                            recorded?.Add(choice);
                        }
                    }
                    if (choice.Next != null) pending.Push(choice.Next);
                }
                if (node.Choices.Count > 0 && !anyUnconditional && node.Fallback == null)
                    report.Warning("CHOICE_NO_FALLBACK", location, "All choices may be hidden; provide a fallback or unconditional answer.");
                if (HasCycle(node, n => n.Fallback))
                    report.Warning("FALLBACK_CYCLE", location, "Fallback links contain a potential invisible cycle.");
                if (HasCycle(node, n => n.AdvanceMode == DialogueAdvanceMode.AfterVoice && n.Choices.Count == 0 ? n.Next : null))
                    report.Warning("AUTO_CYCLE", location, "Automatic linear dialogue can loop indefinitely; add a terminating path.");
                if (node.Next != null && node.Choices.Count == 0) pending.Push(node.Next);
                if (node.Fallback != null) pending.Push(node.Fallback);
            }
        }

        private static bool HasCycle(DialogueNode node, Func<DialogueNode, DialogueNode> next)
        {
            var seen = new HashSet<DialogueNode>();
            while (node != null)
            {
                if (!seen.Add(node)) return true;
                node = next(node);
            }
            return false;
        }

        private static void CheckClues(IReadOnlyList<ClueDefinition> requirements,
            HashSet<ClueDefinition> placed, string location, LevelValidationReport report, bool forbidden = false)
        {
            if (requirements == null) return;
            foreach (var clue in requirements)
            {
                if (clue == null)
                    report.Error("REQUIRED_CLUE_NULL", location, "A clue requirement contains an empty reference.");
                else if (!placed.Contains(clue))
                {
                    if (forbidden)
                        report.Warning("FORBIDDEN_CLUE_UNPLACED", location, $"Forbidden clue '{clue.name}' is not placed in the level.");
                    else
                        report.Error("REQUIRED_CLUE_UNPLACED", location, $"Required clue '{clue.name}' is not placed in the level.");
                }
            }
        }
    }
}
