using NUnit.Framework;
using UnityEngine;

namespace ARFunctionLab.Tests
{
    public class WhiteboardControllerRayTests
    {
        [TestCase(1f, 1f, 0f, 1f, 6f, true)]
        [TestCase(3.1f, 1f, 0f, 1f, 6f, false)]
        [TestCase(1f, 2f, 0f, 1f, 6f, false)]
        [TestCase(1f, 1f, 4f, -1f, 6f, false)]
        [TestCase(1f, 1f, 0f, 1f, 2f, false)]
        public void OnlyFrontFacingRaysInRangeAndInsideWritingAreaCanWrite(
            float x, float y, float z, float direction, float range, bool expected)
        {
            Ray ray = new Ray(new Vector3(x, y, z), Vector3.forward * direction);
            bool hit = WhiteboardInk.TryProjectRay(ray, range, Vector3.forward * 3f,
                Vector3.right * 6f, Vector3.up * 1.71f, Vector3.back, .5f,
                out Vector2 point, out float distance);
            Assert.That(hit, Is.EqualTo(expected));
            if (hit)
            {
                Assert.That(point, Is.EqualTo(new Vector2(x, y)));
                Assert.That(distance, Is.EqualTo(3f));
            }
        }
    }
}
