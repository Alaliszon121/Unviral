using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationGame
{
    [CreateAssetMenu(menuName = "UNVIRAL/Narrative/Dialogue Node", fileName = "Dialogue_New")]
    public sealed class DialogueNode : ScriptableObject
    {
        [SerializeField] private string speaker;
        [Tooltip("Optional portrait for this dialogue node. Leave empty to hide it.")]
        [SerializeField] private Sprite avatar;
        [TextArea(3, 8)] [SerializeField] private string text;
        [SerializeField] private AudioClip voice;
        [SerializeField] private DialogueAdvanceMode advanceMode;
        [Min(.1f)] [SerializeField] private float noVoiceDelay = 2f;

        [Header("Routing")]
        [Tooltip("All listed clues must have been found. Otherwise skip to Fallback.")]
        [SerializeField] private ClueDefinition[] requiredClues = Array.Empty<ClueDefinition>();
        [Tooltip("Used if this node is hidden or all of its choices are hidden. Empty ends dialogue.")]
        [SerializeField] private DialogueNode fallback;
        [Tooltip("Used only for a linear node. Empty ends dialogue.")]
        [SerializeField] private DialogueNode next;
        [SerializeField] private DialogueChoice[] choices = Array.Empty<DialogueChoice>();

        public string Speaker => speaker;
        public Sprite Avatar => avatar;
        public string Text => text;
        public AudioClip Voice => voice;
        public DialogueAdvanceMode AdvanceMode => advanceMode;
        public float NoVoiceDelay => Mathf.Max(.1f, noVoiceDelay);
        public IReadOnlyList<ClueDefinition> RequiredClues => requiredClues;
        public DialogueNode Fallback => fallback;
        public DialogueNode Next => next;
        public IReadOnlyList<DialogueChoice> Choices => choices ?? Array.Empty<DialogueChoice>();

        internal static DialogueNode CreateTransient(string speaker, string text)
        {
            var node = CreateInstance<DialogueNode>();
            node.name = "Runtime fallback line";
            node.hideFlags = HideFlags.DontSave;
            node.speaker = speaker;
            node.text = string.IsNullOrWhiteSpace(text) ? "Continue." : text;
            return node;
        }
    }
}
