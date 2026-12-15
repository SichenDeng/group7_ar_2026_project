using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ARFunctionLab.Tests
{
    public class SurfaceGeneratorTests
    {
        private const float MeshTolerance = 1e-5f;

        [Test]
        public void ZeroSurfaceCoversRequestedDomain()
        {
            SurfaceSettings settings = ValidSettings(cells: 2);
            settings.xMin = -1;
            settings.xMax = 1;
            settings.yMin = -2;
            settings.yMax = 2;

            SurfaceResult result = Generate("0", settings);
            try
            {
                Assert.That(result.TotalSamples, Is.EqualTo(9));
                Assert.That(result.UndefinedSamples, Is.Zero);
                Assert.That(result.ExcludedSamples, Is.Zero);
                Assert.That(result.Triangles, Is.EqualTo(8));
                Assert.That(result.Mesh.vertexCount, Is.EqualTo(9));

                HashSet<int> xCoordinates = new HashSet<int>();
                HashSet<int> yCoordinates = new HashSet<int>();
                foreach (Vector3 vertex in result.Mesh.vertices)
                {
                    Vector3 point = GraphCoordinates.ToMath(vertex);
                    Assert.That(point.z, Is.EqualTo(0f).Within(MeshTolerance));
                    xCoordinates.Add(Mathf.RoundToInt(point.x * 1000));
                    yCoordinates.Add(Mathf.RoundToInt(point.y * 1000));
                }

                CollectionAssert.AreEquivalent(new[] { -1000, 0, 1000 }, xCoordinates);
                CollectionAssert.AreEquivalent(new[] { -2000, 0, 2000 }, yCoordinates);
            }
            finally
            {
                Object.DestroyImmediate(result.Mesh);
            }
        }

        [Test]
        public void ParaboloidVerticesMatchIndependentCalculation()
        {
            SurfaceSettings settings = ValidSettings(cells: 4);
            settings.xMin = -1;
            settings.xMax = 1;
            settings.yMin = -1;
            settings.yMax = 1;

            SurfaceResult result = Generate("x^2+y^2", settings);
            try
            {
                Assert.That(result.TotalSamples, Is.EqualTo(25));
                Assert.That(result.Triangles, Is.EqualTo(32));
                Assert.That(result.Mesh.vertexCount, Is.EqualTo(25));

                foreach (Vector3 vertex in result.Mesh.vertices)
                {
                    Vector3 point = GraphCoordinates.ToMath(vertex);
                    float expected = point.x * point.x + point.y * point.y;
                    Assert.That(point.z, Is.EqualTo(expected).Within(MeshTolerance));
                }
            }
            finally
            {
                Object.DestroyImmediate(result.Mesh);
            }
        }

        [Test]
        public void TangentSurfaceDoesNotBridgeAcrossVerticalAsymptote()
        {
            SurfaceSettings settings = ValidSettings(cells: 8);
            settings.xMin = 1;
            settings.xMax = 2;
            settings.yMin = -1;
            settings.yMax = 1;
            settings.maximumAbsoluteHeight = 1000;

            SurfaceResult result = Generate("tan(x)", settings);
            try
            {
                float asymptote = Mathf.PI * 0.5f;
                int[] triangles = result.Mesh.triangles;
                Vector3[] vertices = result.Mesh.vertices;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    float x0 = vertices[triangles[i]].x;
                    float x1 = vertices[triangles[i + 1]].x;
                    float x2 = vertices[triangles[i + 2]].x;
                    float minimum = Mathf.Min(x0, Mathf.Min(x1, x2));
                    float maximum = Mathf.Max(x0, Mathf.Max(x1, x2));
                    Assert.That(minimum < asymptote && maximum > asymptote, Is.False,
                        "A triangle crossed the tan(x) asymptote.");
                }
                Assert.That(result.DiscontinuityTriangles, Is.GreaterThan(0));
            }
            finally
            {
                Object.DestroyImmediate(result.Mesh);
            }
        }

        [Test]
        public void EveryCompleteTangentBranchReachesTheSameHeightLimit()
        {
            SurfaceSettings settings = ValidSettings(cells: 128);
            settings.xMin = -10;
            settings.xMax = 10;
            settings.yMin = -1;
            settings.yMax = 1;
            settings.maximumAbsoluteHeight = 100;

            SurfaceResult result = Generate("tan(x)", settings);
            try
            {
                Vector3[] vertices = result.Mesh.vertices;
                for (int branch = -2; branch <= 2; branch++)
                {
                    double minimumX = branch * System.Math.PI - System.Math.PI * 0.5;
                    double maximumX = branch * System.Math.PI + System.Math.PI * 0.5;
                    float minimumZ = float.PositiveInfinity;
                    float maximumZ = float.NegativeInfinity;
                    foreach (Vector3 vertex in vertices)
                    {
                        Vector3 point = GraphCoordinates.ToMath(vertex);
                        if (point.x <= minimumX || point.x >= maximumX) continue;
                        minimumZ = Mathf.Min(minimumZ, point.z);
                        maximumZ = Mathf.Max(maximumZ, point.z);
                    }
                    Assert.That(minimumZ, Is.EqualTo(-100f).Within(MeshTolerance),
                        "A complete tan(x) branch did not reach the lower display limit.");
                    Assert.That(maximumZ, Is.EqualTo(100f).Within(MeshTolerance),
                        "A complete tan(x) branch did not reach the upper display limit.");
                }
            }
            finally
            {
                Object.DestroyImmediate(result.Mesh);
            }
        }

        [TestCase("z = x + 2*y", SurfaceAxis.Z)]
        [TestCase("y = x + 2*z", SurfaceAxis.Y)]
        [TestCase("x = y + 2*z", SurfaceAxis.X)]
        public void EveryExplicitOrientationProducesMathematicallyCorrectVertices(
            string source, SurfaceAxis dependentAxis)
        {
            SurfaceSettings settings = ValidSettings(cells: 2);
            settings.xMin = -1;
            settings.xMax = 1;
            settings.yMin = -2;
            settings.yMax = 2;
            settings.zMin = -3;
            settings.zMax = 3;

            SurfaceResult result = Generate(source, settings);
            try
            {
                Assert.That(result.TotalSamples, Is.EqualTo(9));
                Assert.That(result.Mesh.vertexCount, Is.EqualTo(9));
                Assert.That(result.Triangles, Is.EqualTo(8));
                foreach (Vector3 vertex in result.Mesh.vertices)
                {
                    Vector3 point = GraphCoordinates.ToMath(vertex);
                    double expected;
                    double actual = GraphCoordinates.Coordinate(point, dependentAxis);
                    if (dependentAxis == SurfaceAxis.Z) expected = point.x + 2 * point.y;
                    else if (dependentAxis == SurfaceAxis.Y) expected = point.x + 2 * point.z;
                    else expected = point.y + 2 * point.z;
                    Assert.That(actual, Is.EqualTo(expected).Within(MeshTolerance),
                        "A generated vertex does not satisfy " + source + ".");
                }

                int[] triangles = result.Mesh.triangles;
                Vector3[] vertices = result.Mesh.vertices;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = vertices[triangles[i]];
                    Vector3 b = vertices[triangles[i + 1]];
                    Vector3 c = vertices[triangles[i + 2]];
                    Assert.That(Vector3.Cross(b - a, c - a).sqrMagnitude, Is.GreaterThan(1e-10f),
                        "Every rendered triangle needs a non-zero area.");
                }
                foreach (Vector3 normal in result.Mesh.normals)
                    Assert.That(normal.sqrMagnitude, Is.GreaterThan(0.99f),
                        "Every vertex needs a usable render normal.");
            }
            finally
            {
                Object.DestroyImmediate(result.Mesh);
            }
        }

        [TestCase("y = tan(x)", SurfaceAxis.X)]
        [TestCase("x = tan(y)", SurfaceAxis.Y)]
        public void SidewaysSurfaceDoesNotBridgeAnAsymptote(
            string source, SurfaceAxis asymptoteAxis)
        {
            SurfaceSettings settings = ValidSettings(cells: 8);
            settings.xMin = 1;
            settings.xMax = 2;
            settings.yMin = 1;
            settings.yMax = 2;
            settings.zMin = -1;
            settings.zMax = 1;
            settings.maximumAbsoluteHeight = 1000;

            SurfaceResult result = Generate(source, settings);
            try
            {
                float asymptote = Mathf.PI * 0.5f;
                int[] triangles = result.Mesh.triangles;
                Vector3[] vertices = result.Mesh.vertices;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = GraphCoordinates.ToMath(vertices[triangles[i]]);
                    Vector3 b = GraphCoordinates.ToMath(vertices[triangles[i + 1]]);
                    Vector3 c = GraphCoordinates.ToMath(vertices[triangles[i + 2]]);
                    float p0 = (float)GraphCoordinates.Coordinate(a, asymptoteAxis);
                    float p1 = (float)GraphCoordinates.Coordinate(b, asymptoteAxis);
                    float p2 = (float)GraphCoordinates.Coordinate(c, asymptoteAxis);
                    float minimum = Mathf.Min(p0, Mathf.Min(p1, p2));
                    float maximum = Mathf.Max(p0, Mathf.Max(p1, p2));
                    Assert.That(minimum < asymptote && maximum > asymptote, Is.False,
                        "A triangle crossed the sideways tan asymptote.");
                }
                Assert.That(result.DiscontinuityTriangles, Is.GreaterThan(0));
            }
            finally
            {
                Object.DestroyImmediate(result.Mesh);
            }
        }

        private static SurfaceSettings ValidSettings(int cells)
        {
            return new SurfaceSettings
            {
                xMin = -1,
                xMax = 1,
                yMin = -1,
                yMax = 1,
                cells = cells,
                maximumAbsoluteHeight = 100
            };
        }

        private static SurfaceResult Generate(string source, SurfaceSettings settings)
        {
            FormulaParser parser = new FormulaParser();
            bool parsed = parser.TryParse(source, null, out ParsedFormula formula, out FormulaError parseError);
            Assert.That(parsed, Is.True, parseError == null ? "Formula did not parse." : parseError.Message);

            SurfaceGenerator generator = new SurfaceGenerator();
            bool generated = generator.TryGenerate(
                formula,
                settings,
                new Dictionary<string, double>(),
                out SurfaceResult result,
                out string message);

            Assert.That(generated, Is.True, message);
            return result;
        }
    }
}
