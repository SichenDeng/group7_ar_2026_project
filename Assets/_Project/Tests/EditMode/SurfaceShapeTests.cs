using System;
using NUnit.Framework;
using UnityEngine;

namespace ARFunctionLab.Tests
{
    /// <summary>Classic quadric surfaces render whole, reach their rims and keep their true size.</summary>
    public class SurfaceShapeTests
    {
        private static Mesh Generate(string source, double half, out SurfaceResult result)
        {
            Assert.That(new FormulaParser().TryParse(source, null, out ParsedFormula formula, out FormulaError error),
                Is.True, error?.Message);
            var settings = new SurfaceSettings
            {
                xMin = -half, xMax = half, yMin = -half, yMax = half, zMin = -half, zMax = half, cells = 96
            };
            Assert.That(new SurfaceGenerator().TryGenerate(formula, settings, null, out result, out string message),
                Is.True, message);
            return result.Mesh;
        }

        private static void MathRange(Mesh mesh, out Vector3 min, out Vector3 max)
        {
            min = Vector3.positiveInfinity;
            max = Vector3.negativeInfinity;
            foreach (Vector3 vertex in mesh.vertices)
            {
                Vector3 math = GraphCoordinates.ToMath(vertex);
                Assert.That(float.IsNaN(math.x) || float.IsNaN(math.y) || float.IsNaN(math.z), Is.False);
                min = Vector3.Min(min, math);
                max = Vector3.Max(max, math);
            }
        }

        [TestCase("z=sqrt(16-x^2-y^2)", 1)]
        [TestCase("z=-sqrt(16-x^2-y^2)", -1)]
        public void HemisphereReachesItsRimAndPole(string source, int sign)
        {
            Mesh mesh = Generate(source, 5, out _);
            MathRange(mesh, out Vector3 min, out Vector3 max);
            float pole = sign > 0 ? max.z : -min.z;
            float rim = sign > 0 ? min.z : -max.z;
            Assert.That(pole, Is.EqualTo(4f).Within(0.01f));
            Assert.That(rim, Is.LessThan(0.05f), "the rim should touch z = 0 instead of stopping a cell short");
            float widest = 0f;
            foreach (Vector3 vertex in mesh.vertices)
            {
                Vector3 math = GraphCoordinates.ToMath(vertex);
                float radius = Mathf.Sqrt(math.x * math.x + math.y * math.y + math.z * math.z);
                Assert.That(radius, Is.EqualTo(4f).Within(0.01f), "every vertex lies on the sphere");
                widest = Mathf.Max(widest, Mathf.Sqrt(math.x * math.x + math.y * math.y));
            }
            Assert.That(widest, Is.GreaterThan(3.99f));
        }

        [Test]
        public void UpperEllipsoidKeepsItsSemiAxes()
        {
            Mesh mesh = Generate("z=3sqrt(1-x^2/16-y^2/9)", 5, out _);
            MathRange(mesh, out Vector3 min, out Vector3 max);
            Assert.That(max.z, Is.EqualTo(3f).Within(0.01f));
            Assert.That(min.z, Is.LessThan(0.05f));
            Assert.That(max.x, Is.EqualTo(4f).Within(0.01f));
            Assert.That(-min.x, Is.EqualTo(4f).Within(0.01f));
            Assert.That(max.y, Is.EqualTo(3f).Within(0.01f));
            Assert.That(-min.y, Is.EqualTo(3f).Within(0.01f));
        }

        [Test]
        public void HemisphereAlongXUsesTheOtherTwoAxes()
        {
            Mesh mesh = Generate("x=sqrt(9-y^2-z^2)", 4, out _);
            MathRange(mesh, out Vector3 min, out Vector3 max);
            Assert.That(max.x, Is.EqualTo(3f).Within(0.01f));
            Assert.That(min.x, Is.LessThan(0.05f));
            Assert.That(max.y, Is.EqualTo(3f).Within(0.01f));
            Assert.That(max.z, Is.EqualTo(3f).Within(0.01f));
        }

        [TestCase("z=x^2-y^2", -9f, 9f)]
        [TestCase("z=x^2+y^2", 0f, 18f)]
        [TestCase("z=sqrt(x^2+y^2)", 0f, 4.2426f)]
        [TestCase("z=x*y", -9f, 9f)]
        public void ContinuousQuadricsKeepEveryCell(string source, float low, float high)
        {
            Mesh mesh = Generate(source, 3, out SurfaceResult result);
            Assert.That(result.Triangles, Is.EqualTo(96 * 96 * 2), "no cell is dropped on a smooth surface");
            Assert.That(result.UndefinedSamples + result.ExcludedSamples, Is.Zero);
            MathRange(mesh, out Vector3 min, out Vector3 max);
            Assert.That(min.z, Is.EqualTo(low).Within(0.01f));
            Assert.That(max.z, Is.EqualTo(high).Within(0.01f));
        }

        [TestCase("z=tan(x)", 20.0)]
        [TestCase("z=tan(x)+tan(y)", 20.0)]
        [TestCase("z=1/x", 20.0)]
        public void AsymptotesGetADisplayClipNearTheDomainSize(string source, double half)
        {
            Assert.That(new FormulaParser().TryParse(source, null, out ParsedFormula formula, out _), Is.True);
            var settings = new SurfaceSettings { xMin = -half, xMax = half, yMin = -half, yMax = half };
            double limit = SurfaceGenerator.SuggestHeightLimit(formula, settings, null);
            Assert.That(limit, Is.GreaterThanOrEqualTo(half));
            Assert.That(limit, Is.LessThan(2 * half), "an asymptote should not stretch the graph to the full limit");

            settings.displayHeightLimit = limit;
            Assert.That(new SurfaceGenerator().TryGenerate(formula, settings, null, out SurfaceResult result, out _), Is.True);
            MathRange(result.Mesh, out Vector3 min, out Vector3 max);
            Assert.That(max.z, Is.LessThanOrEqualTo(limit + 1e-3));
            Assert.That(min.z, Is.GreaterThanOrEqualTo(-limit - 1e-3));
        }

        [TestCase("z=sin(x)cos(y)")]
        [TestCase("z=30exp(-(x^2+y^2))")]
        [TestCase("z=x^2-y^2")]
        [TestCase("z=sqrt(16-x^2-y^2)")]
        public void SmoothSurfacesAndPeaksAreNotClipped(string source)
        {
            Assert.That(new FormulaParser().TryParse(source, null, out ParsedFormula formula, out _), Is.True);
            var settings = new SurfaceSettings { xMin = -20, xMax = 20, yMin = -20, yMax = 20 };
            Assert.That(SurfaceGenerator.SuggestHeightLimit(formula, settings, null), Is.Zero);
        }

        [TestCase("z=sin(x)+cos(y)", 40.0, 2f)]
        [TestCase("z=sin(x)+cos(y)", 80.0, 2f)]
        [TestCase("z=sin(x)cos(y)", 40.0, 1f)]
        [TestCase("z=sin(x^2+y^2)", 10.0, 1f)]
        public void WavesOnAWideDomainStayWaves(string source, double half, float amplitude)
        {
            Assert.That(new FormulaParser().TryParse(source, null, out ParsedFormula formula, out _), Is.True);
            var settings = new SurfaceSettings { xMin = -half, xMax = half, yMin = -half, yMax = half };
            Assert.That(SurfaceGenerator.SuggestHeightLimit(formula, settings, null), Is.Zero);
            Assert.That(new SurfaceGenerator().TryGenerate(formula, settings, null, out SurfaceResult result, out _), Is.True);
            Assert.That(result.DiscontinuityTriangles, Is.Zero, "zero crossings are not asymptotes");
            MathRange(result.Mesh, out Vector3 min, out Vector3 max);
            Assert.That(max.z, Is.LessThanOrEqualTo(amplitude + 1e-3f), "no wall should be raised to the height limit");
            Assert.That(min.z, Is.GreaterThanOrEqualTo(-amplitude - 1e-3f));
        }
    }

    public class GraphLineWidthTests
    {
        [Test]
        public void LineWidthFollowsTheGraphWorldScale()
        {
            var item = new GameObject("Line");
            try
            {
                LineRenderer line = item.AddComponent<LineRenderer>();
                var widths = new LineWidths();
                widths.Add(line, 0.5f);
                widths.Apply(0.004f);
                Assert.That(LineWidths.WorldWidth(line), Is.EqualTo(0.002f).Within(1e-6f),
                    "a 0.5-unit axis on a graph scaled to 0.004 is 2 mm wide, not half a metre");
                widths.Apply(0.008f);
                Assert.That(LineWidths.WorldWidth(line), Is.EqualTo(0.004f).Within(1e-6f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(item);
            }
        }
    }
}
