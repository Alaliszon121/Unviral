using NUnit.Framework;
using UnityEngine;

namespace InvestigationGame.Tests
{
    public sealed class InspectionFramingTests
    {
        [Test]
        public void TypicalModelFitsAboveDialogueWithoutCrossingNearPlane()
        {
            Assert.That(InspectionFraming.TryGetScale(.5f, 60f, 16f / 9f, out float scale), Is.True);
            float radius = .5f * scale;
            Assert.That(radius, Is.GreaterThan(0f));
            Assert.That(InspectionFraming.Depth - radius, Is.GreaterThan(InspectionFraming.NearPlane));
            Assert.That(InspectionFraming.Depth + radius, Is.LessThan(.3f));
        }

        [Test]
        public void DifferentSourceSizesReachTheSameFittedRadius()
        {
            Assert.That(InspectionFraming.TryGetScale(.02f, 60f, 1.7f, out float small), Is.True);
            Assert.That(InspectionFraming.TryGetScale(12f, 60f, 1.7f, out float large), Is.True);
            Assert.That(small, Is.GreaterThan(large));
            Assert.That(.02f * small, Is.EqualTo(12f * large).Within(.00001f));
        }

        [Test]
        public void NarrowViewportFitsMoreConservatively()
        {
            Assert.That(InspectionFraming.TryGetScale(1f, 60f, 16f / 9f, out float wide), Is.True);
            Assert.That(InspectionFraming.TryGetScale(1f, 60f, .4f, out float narrow), Is.True);
            Assert.That(narrow, Is.LessThan(wide));
        }

        [Test]
        public void InvalidOrDegenerateBoundsAndCameraValuesAreRejected()
        {
            Assert.That(InspectionFraming.TryGetScale(0f, 60f, 1f, out _), Is.False);
            Assert.That(InspectionFraming.TryGetScale(float.NaN, 60f, 1f, out _), Is.False);
            Assert.That(InspectionFraming.TryGetScale(1f, 0f, 1f, out _), Is.False);
            Assert.That(InspectionFraming.TryGetScale(1f, 180f, 1f, out _), Is.False);
            Assert.That(InspectionFraming.TryGetScale(1f, 60f, float.PositiveInfinity, out _), Is.False);
            Assert.That(InspectionFraming.TryGetScale(1f, 60f, 0f, out _), Is.False);
        }
    }
}
