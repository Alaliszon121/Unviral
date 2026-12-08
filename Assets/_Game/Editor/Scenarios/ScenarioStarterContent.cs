using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace InvestigationGame.Editor
{
    /// <summary>Generic editable scenario scaffold. All conditions use standard narrative assets.</summary>
    internal sealed class ScenarioStarterContent
    {
        public ClueDefinition Clue1, Clue2, Clue3, Clue4;
        public ItemDefinition Item1;
        public DialogueNode Friend;
        public EndingDefinition[] Endings;
        public EndingDefinition Fallback;

        public static ScenarioStarterContent Create(ScenarioPaths paths, ScenarioAssetTransaction transaction)
        {
            var result = new ScenarioStarterContent();
            string dialogues = paths.Folder + "/Dialogues/";
            string endings = paths.Folder + "/Endings/";
            var clue1Line = Node(transaction, dialogues + "Clue_01_Examination.asset", "Investigator",
                "Clue 1 description");
            var clue1Detail = Node(transaction, dialogues + "Clue_01_Detail.asset", "Investigator",
                "Clue 1 additional description");
            SetReference(clue1Line, "next", clue1Detail);
            result.Clue1 = Clue(transaction, paths.Folder, "01", "Clue 1", true, clue1Line);
            result.Clue2 = Clue(transaction, paths.Folder, "02", "Clue 2", false,
                Node(transaction, dialogues + "Clue_02_Examination.asset", "Investigator", "Clue 2 description"));
            result.Clue3 = Clue(transaction, paths.Folder, "03", "Clue 3", true,
                Node(transaction, dialogues + "Clue_03_Examination.asset", "Investigator", "Clue 3 description"));
            result.Clue4 = Clue(transaction, paths.Folder, "04", "Clue 4", true,
                Node(transaction, dialogues + "Clue_04_Examination.asset", "Investigator", "Clue 4 description"));
            result.Item1 = transaction.Create<ItemDefinition>(paths.Folder + "/Items/Item_01.asset", asset =>
                Edit(asset, data => data.FindProperty("displayName").stringValue = "Item 1"));

            DialogueNode N(string name, string line) => Node(transaction, dialogues + "Friend_" + name + ".asset", "Friend", line);
            var closing = N("12_Closing", "Example closing dialogue");
            var response3A = N("09_Topic03_Accurate", "Example accurate response");
            var response3B = N("10_Topic03_Inaccurate", "Example inaccurate response");
            var response3C = N("11_Topic03_Uncertain", "Example uncertain response");
            foreach (var response in new[] { response3A, response3B, response3C }) SetReference(response, "next", closing);
            var topic3 = N("08_Topic03_Question", "Example dialogue content 3");
            Choices(topic3,
                new Answer("Accurate answer", "topic_3", "accurate", ClaimAccuracy.Accurate, response3A),
                new Answer("Inaccurate answer", "topic_3", "inaccurate", ClaimAccuracy.Inaccurate, response3B),
                new Answer("Uncertain answer", "topic_3", "uncertain", ClaimAccuracy.Uncertain, response3C));

            var response2A = N("06_Topic02_Accurate", "Example accurate response");
            var response2B = N("07_Topic02_Inaccurate", "Example inaccurate response");
            var topic2 = N("05_Topic02_Question", "Example dialogue content 2");
            SetReference(response2A, "next", topic3);
            SetReference(response2B, "next", topic3);
            Edit(topic2, data =>
            {
                References(data.FindProperty("requiredClues"), new[] { result.Clue3 });
                data.FindProperty("fallback").objectReferenceValue = topic3;
            });
            Choices(topic2,
                new Answer("Accurate answer", "topic_2", "accurate", ClaimAccuracy.Accurate, response2A),
                new Answer("Inaccurate answer", "topic_2", "inaccurate", ClaimAccuracy.Inaccurate, response2B),
                new Answer("Continue", "", "", ClaimAccuracy.Uncertain, topic3));

            var response1A = N("02_Topic01_Accurate", "Example accurate response");
            var response1B = N("03_Topic01_Inaccurate", "Example inaccurate response");
            var response1C = N("04_Topic01_Uncertain", "Example uncertain response");
            foreach (var response in new[] { response1A, response1B, response1C }) SetReference(response, "next", topic2);
            var topic1 = N("01_Topic01_Question", "Example dialogue content 1");
            Choices(topic1,
                new Answer("Accurate answer", "topic_1", "accurate", ClaimAccuracy.Accurate, response1A, result.Clue1, result.Clue4),
                new Answer("Inaccurate answer", "topic_1", "inaccurate", ClaimAccuracy.Inaccurate, response1B),
                new Answer("Uncertain answer", "topic_1", "uncertain", ClaimAccuracy.Uncertain, response1C));
            result.Friend = N("00_Introduction", "Example introductory dialogue");
            SetReference(result.Friend, "next", topic1);

            EndingDefinition E(string name, string title, string line, ClueDefinition[] required, params (string topic, ClaimAccuracy accuracy)[] rules) =>
                Ending(transaction, endings + "Ending_" + name + ".asset", title,
                    Node(transaction, dialogues + "Ending_" + name + "_Narration.asset", "Consequences", line), required, rules);
            result.Endings = new[]
            {
                E("01_Inaccurate", "Inaccurate ending", "Example inaccurate ending dialogue",
                    Array.Empty<ClueDefinition>(), ("topic_3", ClaimAccuracy.Inaccurate)),
                E("02_Accurate", "Accurate ending", "Example accurate ending dialogue",
                    new[] { result.Clue1, result.Clue4, result.Clue3 }, ("topic_1", ClaimAccuracy.Accurate), ("topic_2", ClaimAccuracy.Accurate), ("topic_3", ClaimAccuracy.Accurate)),
                E("03_Partial", "Partial ending", "Example partial ending dialogue",
                    Array.Empty<ClueDefinition>(), ("topic_3", ClaimAccuracy.Accurate))
            };
            result.Fallback = E("04_Fallback", "Fallback ending", "Example fallback ending dialogue", Array.Empty<ClueDefinition>());
            return result;
        }

        internal static ClueDefinition Clue(ScenarioAssetTransaction tx, string folder, string stem, string displayName, bool counts, DialogueNode examination) =>
            tx.Create<ClueDefinition>(folder + "/Clues/Clue_" + stem + ".asset", asset => Edit(asset, data =>
            {
                data.FindProperty("displayName").stringValue = displayName;
                data.FindProperty("countsTowardExit").boolValue = counts;
                data.FindProperty("dialogue").objectReferenceValue = examination;
            }));

        internal static DialogueNode Node(ScenarioAssetTransaction tx, string path, string speaker, string text) =>
            tx.Create<DialogueNode>(path, node => Edit(node, data =>
            {
                data.FindProperty("speaker").stringValue = speaker;
                data.FindProperty("text").stringValue = text;
            }));

        private sealed class Answer
        {
            public readonly string Label, Topic, Id;
            public readonly ClaimAccuracy Accuracy;
            public readonly DialogueNode Next;
            public readonly ClueDefinition[] Required;
            public Answer(string label, string topic, string id, ClaimAccuracy accuracy, DialogueNode next, params ClueDefinition[] required)
            { Label = label; Topic = topic; Id = id; Accuracy = accuracy; Next = next; Required = required; }
        }

        private static void Choices(DialogueNode node, params Answer[] answers) => Edit(node, data =>
        {
            var choices = data.FindProperty("choices");
            choices.arraySize = answers.Length;
            for (int i = 0; i < answers.Length; i++)
            {
                var answer = answers[i];
                var choice = choices.GetArrayElementAtIndex(i);
                choice.FindPropertyRelative("label").stringValue = answer.Label;
                choice.FindPropertyRelative("next").objectReferenceValue = answer.Next;
                choice.FindPropertyRelative("recordsDecision").boolValue = !string.IsNullOrEmpty(answer.Topic);
                choice.FindPropertyRelative("topicId").stringValue = answer.Topic;
                choice.FindPropertyRelative("choiceId").stringValue = answer.Id;
                choice.FindPropertyRelative("accuracy").enumValueIndex = (int)answer.Accuracy;
                References(choice.FindPropertyRelative("requiredClues"), answer.Required);
            }
        });

        private static EndingDefinition Ending(ScenarioAssetTransaction tx, string path, string title, DialogueNode narration,
            ClueDefinition[] required, (string topic, ClaimAccuracy accuracy)[] rules) =>
            tx.Create<EndingDefinition>(path, ending => Edit(ending, data =>
            {
                data.FindProperty("title").stringValue = title;
                data.FindProperty("narration").objectReferenceValue = narration;
                References(data.FindProperty("requiredClues"), required);
                var decisions = data.FindProperty("requiredDecisions");
                decisions.arraySize = rules.Length;
                for (int i = 0; i < rules.Length; i++)
                {
                    var rule = decisions.GetArrayElementAtIndex(i);
                    rule.FindPropertyRelative("topicId").stringValue = rules[i].topic;
                    rule.FindPropertyRelative("choiceId").stringValue = "";
                    rule.FindPropertyRelative("accuracy").enumValueIndex = (int)rules[i].accuracy;
                }
            }));

        private static void References(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        internal static void Edit(Object target, Action<SerializedObject> configure)
        {
            using var data = new SerializedObject(target);
            data.Update();
            configure(data);
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
            if (target is ScriptableObject && EditorUtility.IsPersistent(target)) AssetDatabase.SaveAssetIfDirty(target);
        }

        internal static void SetReference(Object target, string field, Object value) =>
            Edit(target, data =>
            {
                var property = data.FindProperty(field);
                if (property == null) throw new InvalidOperationException($"Missing serialized field {target.GetType().Name}.{field}");
                property.objectReferenceValue = value;
            });
    }
}
