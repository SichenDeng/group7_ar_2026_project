using NUnit.Framework;
using UnityEngine;

namespace ARFunctionLab.Tests
{
    public class QuestGraphControlsTests
    {
        [TestCase(0f)]
        [TestCase(0.2f)]
        [TestCase(-0.25f)]
        public void ThumbstickNoiseInsideDeadZoneDoesNotRotate(float horizontal)
        {
            Assert.That(QuestGraphControls.RotationDelta(horizontal, 1f), Is.Zero);
        }

        [TestCase(1f, 0.5f, 27.5f)]
        [TestCase(-1f, 1f, -55f)]
        [TestCase(0.5f, 2f, 55f)]
        public void ThumbstickRotationUsesDirectionStrengthAndTime(
            float horizontal,
            float seconds,
            float expected)
        {
            Assert.That(QuestGraphControls.RotationDelta(horizontal, seconds), Is.EqualTo(expected).Within(1e-5f));
        }

        [TestCase(0.1f, GraphViewport.MinimumScale)]
        [TestCase(1f, 1f)]
        [TestCase(3f, GraphViewport.MaximumScale)]
        public void GraphSizeIsClampedToComfortableLimits(float value, float expected)
        {
            Assert.That(GraphViewport.ClampScale(value), Is.EqualTo(expected).Within(1e-5f));
        }

        [TestCase(false, false, false)]
        [TestCase(false, true, false)]
        [TestCase(true, false, true)]
        [TestCase(true, true, false)]
        public void PointerNeedsTrackingAndYieldsToMatchingController(
            bool sourceTracked,
            bool controllerTracked,
            bool expected)
        {
            Assert.That(PointerPresence.ShouldEnable(sourceTracked, controllerTracked), Is.EqualTo(expected));
        }

        [Test]
        public void HandPointerIsHiddenDuringTwoHandGraphGesture()
        {
            Assert.That(PointerPresence.ShouldEnable(true, false, true), Is.False);
        }

        [TestCase(false, 0.71f, 0.9f, false)]
        [TestCase(false, 0.72f, 0.72f, true)]
        [TestCase(true, 0.5f, 0.48f, true)]
        [TestCase(true, 0.47f, 0.9f, false)]
        public void TwoHandGestureUsesPinchHysteresis(
            bool active,
            float leftPinch,
            float rightPinch,
            bool expected)
        {
            Assert.That(
                QuestGraphControls.ShouldUseHandGesture(active, true, true, leftPinch, rightPinch),
                Is.EqualTo(expected));
        }

        [Test]
        public void TwoHandGestureRequiresBothTrackedHands()
        {
            Assert.That(QuestGraphControls.ShouldUseHandGesture(false, true, false, 1, 1), Is.False);
        }

        [Test]
        public void SpreadingHandsEnlargesGraph()
        {
            float factor = QuestGraphControls.HandScaleFactor(Vector3.right * 0.4f, Vector3.right * 0.42f);

            Assert.That(factor, Is.EqualTo(1.05f).Within(1e-5f));
        }

        [Test]
        public void TurningHandsProducesRotation()
        {
            float delta = QuestGraphControls.HandRotationDelta(
                Vector3.right,
                new Vector3(Mathf.Cos(10 * Mathf.Deg2Rad), 0, Mathf.Sin(10 * Mathf.Deg2Rad)));

            Assert.That(delta, Is.EqualTo(10f).Within(1e-4f));
        }
    }
}
