using NUnit.Framework;
using UnityEngine;

namespace ARFunctionLab.Tests
{
    public class GraphCoordinatesTests
    {
        [Test]
        public void MathPointRoundTripsThroughUnityCoordinates()
        {
            Vector3 unityPoint = GraphCoordinates.ToUnity(1.25, -2.5, 7.75);
            Vector3 mathPoint = GraphCoordinates.ToMath(unityPoint);

            Assert.That(mathPoint.x, Is.EqualTo(1.25f));
            Assert.That(mathPoint.y, Is.EqualTo(-2.5f));
            Assert.That(mathPoint.z, Is.EqualTo(7.75f));
        }

        [Test]
        public void FormulaHeightMapsToUnityVerticalAxis()
        {
            Vector3 unityPoint = GraphCoordinates.ToUnity(2.0, 3.0, 5.0);

            Assert.That(unityPoint, Is.EqualTo(new Vector3(2f, 5f, 3f)));
        }

        [TestCase(SurfaceAxis.X, 4.0)]
        [TestCase(SurfaceAxis.Y, 5.0)]
        [TestCase(SurfaceAxis.Z, 6.0)]
        public void CoordinateReadsTheRequestedMathAxis(SurfaceAxis axis, double expected)
        {
            Vector3 mathPoint = new Vector3(4, 5, 6);

            Assert.That(GraphCoordinates.Coordinate(mathPoint, axis), Is.EqualTo(expected));
        }

        [TestCase(SurfaceAxis.X, SurfaceAxis.Y, SurfaceAxis.Z)]
        [TestCase(SurfaceAxis.Y, SurfaceAxis.X, SurfaceAxis.Z)]
        [TestCase(SurfaceAxis.Z, SurfaceAxis.X, SurfaceAxis.Y)]
        public void IndependentAxesExcludeTheDependentAxis(
            SurfaceAxis dependent, SurfaceAxis expectedFirst, SurfaceAxis expectedSecond)
        {
            GraphCoordinates.IndependentAxes(dependent, out SurfaceAxis first, out SurfaceAxis second);

            Assert.That(first, Is.EqualTo(expectedFirst));
            Assert.That(second, Is.EqualTo(expectedSecond));
        }

        [Test]
        public void SpatialLabelsStayUprightWhenHeadIsTilted()
        {
            Vector3 cameraForward = new Vector3(1f, -0.75f, 1f).normalized;
            Quaternion rotation = FaceCamera.UprightRotation(cameraForward, Quaternion.identity);

            Vector3 labelUp = rotation * Vector3.up;
            Vector3 labelForward = rotation * Vector3.forward;
            Vector3 expectedForward = Vector3.ProjectOnPlane(cameraForward, Vector3.up).normalized;
            Assert.That(Vector3.Dot(labelUp, Vector3.up), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(Vector3.Dot(labelForward, expectedForward), Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void SpatialLabelsKeepTheirOrientationWhenLookingStraightUp()
        {
            Quaternion fallback = Quaternion.Euler(0, 37, 0);
            Quaternion rotation = FaceCamera.UprightRotation(Vector3.up, fallback);

            Assert.That(Quaternion.Angle(rotation, fallback), Is.LessThan(1e-5f));
        }
    }
}
