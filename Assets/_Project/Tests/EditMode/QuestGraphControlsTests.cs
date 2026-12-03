using NUnit.Framework;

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
    }
}
