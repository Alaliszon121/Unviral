using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

namespace InvestigationGame
{
    [CreateAssetMenu(menuName = "UNVIRAL/Scenario Definition", fileName = "Level_New")]
    public sealed class LevelDefinition : ScriptableObject
    {
        [SerializeField] private string displayName;
        [Tooltip("Full build scene path, including Assets/ and .unity.")]
        [SerializeField] private string apartmentScenePath;
        [Tooltip("Full build scene path, including Assets/ and .unity.")]
        [SerializeField] private string crimeScenePath;
        [Min(1)]
        [SerializeField] private int minimumClues = 1;

        [Header("Cinematics")]
        [SerializeField] private VideoClip introVideo;
        [SerializeField] private VideoClip outroVideo;
        [SerializeField] private VideoClip endVideo;
        [Tooltip("Optional artwork displayed while the intro video has no decoded frame.")]
        [SerializeField] private Texture2D introFallbackArt;
        [Tooltip("Optional artwork displayed while the outro video has no decoded frame.")]
        [SerializeField] private Texture2D outroFallbackArt;
        public Texture2D IntroFallbackArt => introFallbackArt;
        public Texture2D OutroFallbackArt => outroFallbackArt;

        public VideoClip IntroVideo => introVideo;
        public VideoClip OutroVideo => outroVideo;
        
        public VideoClip EndVideo => endVideo;

        [Header("Teacher")]
        [SerializeField] private string teacherDescription = "Pomocny tekst dla nauczyciela.";
        [Header("Narrative")]
        [SerializeField] private DialogueNode friendConversation;
        [Header("Fallback dialogue (only when no dialogue asset is assigned)")]
        [SerializeField] private string fallbackFriendSpeaker = "Friend";
        [SerializeField, TextArea] private string fallbackFriendText = "What did you discover?";
        [SerializeField] private string fallbackEndingSpeaker = "Consequences";
        [SerializeField, TextArea] private string fallbackEndingText = "Your conversation has ended.";
        public string TeacherDescription => teacherDescription;
        public string FallbackFriendSpeaker => fallbackFriendSpeaker;
        public string FallbackFriendText => fallbackFriendText;
        public string FallbackEndingSpeaker => fallbackEndingSpeaker;
        public string FallbackEndingText => fallbackEndingText;
        [Tooltip("First matching ending wins, top to bottom.")]
        [SerializeField] private EndingDefinition[] endings = Array.Empty<EndingDefinition>();
        [SerializeField] private EndingDefinition fallbackEnding;

        public DialogueNode FriendConversation => friendConversation;
        public IReadOnlyList<EndingDefinition> Endings => endings ?? Array.Empty<EndingDefinition>();
        public EndingDefinition FallbackEnding => fallbackEnding;

        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public string ApartmentScenePath => apartmentScenePath;
        public string CrimeScenePath => crimeScenePath;
        public int MinimumClues => Mathf.Max(1, minimumClues);
    }
}
