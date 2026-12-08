using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using InvestigationGame.Editor;
using Object = UnityEngine.Object;

namespace InvestigationGame.Tests
{
    public sealed class EditableUiTests
    {
        [OneTimeSetUp]
        public void EnsurePrefabs() => EditableUiSetup.CreateMissing();

        [Test]
        public void AllSharedLayoutsHaveValidBindings()
        {
            Assert.DoesNotThrow(EditableUiSetup.ValidateAssets);
            foreach (string name in EditableUiSetup.PrefabNames)
            {
                var path = EditableUiSetup.PathFor(name);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(asset, Is.Not.Null, path);
                Assert.That(asset.GetComponent<UiLayout>(), Is.Not.Null, path);
            }
        }

        [Test]
        public void RunningSetupAgainDoesNotRewriteExistingDesignerAssets()
        {
            var names = EditableUiSetup.PrefabNames;
            var bytes = new byte[names.Length][];
            for (int i = 0; i < names.Length; i++)
                bytes[i] = File.ReadAllBytes(EditableUiSetup.PathFor(names[i]));
            EditableUiSetup.CreateMissing();
            for (int i = 0; i < names.Length; i++)
                CollectionAssert.AreEqual(bytes[i], File.ReadAllBytes(EditableUiSetup.PathFor(names[i])), names[i]);
        }

        [TestCase("MainMenu", "cases", "caseTemplate")]
        [TestCase("Dialogue", "choices", "choiceTemplate")]
        [TestCase("InvestigationHUD", "inventory", "itemTemplate")]
        public void PreviewRowsAreHiddenAndClonesAreEditableInstances(string name, string parent, string template)
        {
            var owner = new GameObject("Test UI");
            try
            {
                var layout = UiLayout.Spawn(owner.transform, null, name);
                var source = layout.Get<UiLayout>(template);
                Assert.That(source.gameObject.activeSelf, Is.False);
                var row = layout.SpawnRow(template, layout.Get<RectTransform>(parent));
                Assert.That(row.gameObject.activeSelf, Is.True);
                Assert.That(row, Is.Not.SameAs(source));
                Assert.That(row.Get<Component>("label").transform.IsChildOf(row.transform), Is.True);
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test]
        public void ColliderBoundsFollowScaledOffsetMeshesWithoutReplacingProp()
        {
            var root = new GameObject("Prop");
            try
            {
                var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mesh.transform.SetParent(root.transform, false);
                mesh.transform.localPosition = new Vector3(2, 1, 0);
                mesh.transform.localScale = new Vector3(4, 2, 1);
                Assert.That(EditablePropTools.TryGetMeshBounds(root.transform, root.transform, out var bounds), Is.True);
                Assert.That(bounds.center, Is.EqualTo(new Vector3(2, 1, 0)));
                Assert.That(bounds.size, Is.EqualTo(new Vector3(4, 2, 1)));
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
