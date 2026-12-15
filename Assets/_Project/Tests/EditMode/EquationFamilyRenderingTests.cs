using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ARFunctionLab.Tests
{
    public class EquationFamilyRenderingTests
    {
        private const double ValueTolerance = 2e-4;

        [TestCase("z = 2*x-3*y+1", SurfaceAxis.Z, "linear")]
        [TestCase("y = x^2-z^2", SurfaceAxis.Y, "saddle")]
        [TestCase("x = sin(pi*y)+cos(z)", SurfaceAxis.X, "trig")]
        [TestCase("z = exp(x/2)+y", SurfaceAxis.Z, "exponential")]
        [TestCase("y = abs(x-z)", SurfaceAxis.Y, "absolute")]
        [TestCase("x = atan(y)+z", SurfaceAxis.X, "atan")]
        [TestCase("z = root(3,x)+y", SurfaceAxis.Z, "cubeRoot")]
        [TestCase("y = a*x+b*z", SurfaceAxis.Y, "parameters")]
        [TestCase("y = sqrt(4-x^2-z^2)", SurfaceAxis.Y, "squareRoot")]
        [TestCase("z = asin(x/2)+y", SurfaceAxis.Z, "asin")]
        [TestCase("x = acos(y/2)+z", SurfaceAxis.X, "acos")]
        [TestCase("z = ln(x+2)+y", SurfaceAxis.Z, "naturalLog")]
        [TestCase("x = log10(y+2)+z", SurfaceAxis.X, "baseTenLog")]
        [TestCase("y = log(2,x+2)+z", SurfaceAxis.Y, "baseTwoLog")]
        public void SmoothEquationFamiliesProduceCorrectRenderableMeshes(
            string source, SurfaceAxis dependentAxis, string family)
        {
            SurfaceSettings settings = Settings(-1, 1, 20);
            var parameters = new Dictionary<string, double> { { "a", 1.75 }, { "b", -0.5 } };

            SurfaceResult result = Generate(source, settings, parameters);
            try
            {
                Assert.That(result.UndefinedSamples, Is.Zero, source);
                Assert.That(result.ExcludedSamples, Is.Zero, source);
                AssertRenderable(result, source);
                foreach (Vector3 vertex in result.Mesh.vertices)
                {
                    Vector3 point = GraphCoordinates.ToMath(vertex);
                    double actual = GraphCoordinates.Coordinate(point, dependentAxis);
                    double expected = Expected(family, point, parameters);
                    Assert.That(actual, Is.EqualTo(expected).Within(ValueTolerance),
                        source + " produced a vertex that does not satisfy the equation.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(result.Mesh);
            }
        }

        [TestCase("z = sqrt(1-x^2-y^2)", SurfaceAxis.Z, "sphere")]
        [TestCase("y = sqrt(1-x^2-z^2)", SurfaceAxis.Y, "sphere")]
        [TestCase("x = sqrt(1-y^2-z^2)", SurfaceAxis.X, "sphere")]
        [TestCase("y = ln(x)+z", SurfaceAxis.Y, "positiveX")]
        [TestCase("x = asin(y)+z", SurfaceAxis.X, "unitY")]
        [TestCase("z = x^0.5+y", SurfaceAxis.Z, "positiveX")]
        public void RestrictedDomainsOmitInvalidRegionsAndKeepTheValidMesh(
            string source, SurfaceAxis dependentAxis, string domain)
        {
            SurfaceSettings settings = Settings(-2, 2, 32);

            SurfaceResult result = Generate(source, settings, EmptyParameters());
            try
            {
                Assert.That(result.UndefinedSamples, Is.GreaterThan(0), source);
                Assert.That(result.Triangles, Is.GreaterThan(0), source);
                AssertRenderable(result, source);
                foreach (Vector3 vertex in result.Mesh.vertices)
                {
                    Vector3 point = GraphCoordinates.ToMath(vertex);
                    double output = GraphCoordinates.Coordinate(point, dependentAxis);
                    if (domain == "sphere")
                    {
                        Assert.That(output, Is.GreaterThanOrEqualTo(-ValueTolerance));
                        Assert.That(point.x * point.x + point.y * point.y + point.z * point.z,
                            Is.EqualTo(1).Within(3e-4), source);
                    }
                    else if (domain == "positiveX")
                    {
                        Assert.That(point.x, Is.GreaterThanOrEqualTo(0));
                    }
                    else
                    {
                        Assert.That(point.y, Is.InRange(-1f, 1f));
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(result.Mesh);
            }
        }

        [TestCase("z = 1/(x-0.13)+y", SurfaceAxis.X, 0.13)]
        [TestCase("y = 1/(z-0.13)+x", SurfaceAxis.Z, 0.13)]
        [TestCase("x = tan(y)+z", SurfaceAxis.Y, 1.5707963267948966)]
        public void AsymptotesNeverReceiveBridgingTriangles(
            string source, SurfaceAxis poleAxis, double pole)
        {
            SurfaceSettings settings = Settings(-2, 2, 32);
            settings.maximumAbsoluteHeight = 1000;

            SurfaceResult result = Generate(source, settings, EmptyParameters());
            try
            {
                AssertRenderable(result, source);
                int[] triangles = result.Mesh.triangles;
                Vector3[] vertices = result.Mesh.vertices;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    double a = Axis(vertices[triangles[i]], poleAxis);
                    double b = Axis(vertices[triangles[i + 1]], poleAxis);
                    double c = Axis(vertices[triangles[i + 2]], poleAxis);
                    double min = Math.Min(a, Math.Min(b, c));
                    double max = Math.Max(a, Math.Max(b, c));
                    Assert.That(min < pole && max > pole, Is.False,
                        source + " drew a triangle across its asymptote.");
                }
                Assert.That(result.DiscontinuityTriangles + result.UndefinedSamples + result.ExcludedSamples,
                    Is.GreaterThan(0), source + " should report the separated region.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(result.Mesh);
            }
        }

        [TestCase("z = exp(x)+y", SurfaceAxis.Z)]
        [TestCase("y = exp(z)+x", SurfaceAxis.Y)]
        [TestCase("x = exp(y)+z", SurfaceAxis.X)]
        public void FastGrowingExponentialsAreClippedWithoutInvalidGeometry(
            string source, SurfaceAxis dependentAxis)
        {
            SurfaceSettings settings = Settings(-2, 8, 32);
            settings.maximumAbsoluteHeight = 50;

            SurfaceResult result = Generate(source, settings, EmptyParameters());
            try
            {
                Assert.That(result.ExcludedSamples, Is.GreaterThan(0), source);
                AssertRenderable(result, source);
                foreach (Vector3 vertex in result.Mesh.vertices)
                {
                    Vector3 point = GraphCoordinates.ToMath(vertex);
                    Assert.That(
                        Math.Abs(GraphCoordinates.Coordinate(point, dependentAxis)),
                        Is.LessThanOrEqualTo(settings.maximumAbsoluteHeight + ValueTolerance));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(result.Mesh);
            }
        }

        [TestCase("z = sin(8*x)*cos(8*y)")]
        [TestCase("y = sin(8*x)*cos(8*z)")]
        [TestCase("x = sin(8*y)*cos(8*z)")]
        public void OscillatingSurfacesRemainFiniteAndRenderable(string source)
        {
            SurfaceResult result = Generate(source, Settings(-Math.PI, Math.PI, 64), EmptyParameters());
            try
            {
                Assert.That(result.UndefinedSamples, Is.Zero);
                Assert.That(result.ExcludedSamples, Is.Zero);
                AssertRenderable(result, source);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(result.Mesh);
            }
        }

        [Test]
        public void RationalCrossSectionSplitsAtItsPole()
        {
            SurfaceSettings settings = Settings(-2, 2, 32);
            ParsedFormula formula = Parse("y = 1/x+z", null);

            CrossSectionCurve curve = CrossSectionSampler.Sample(
                formula, settings, EmptyParameters(), CrossSectionAxis.Z, 0, 32);

            Assert.That(curve.Segments.Count, Is.EqualTo(2));
            Assert.That(curve.UndefinedSamples, Is.EqualTo(1));
            foreach (List<Vector3> segment in curve.Segments)
            {
                for (int i = 1; i < segment.Count; i++)
                {
                    double from = GraphCoordinates.ToMath(segment[i - 1]).x;
                    double to = GraphCoordinates.ToMath(segment[i]).x;
                    Assert.That(from < 0 && to > 0 || from > 0 && to < 0, Is.False);
                }
            }
        }

        private static double Expected(
            string family, Vector3 point, IDictionary<string, double> parameters)
        {
            if (family == "linear") return 2 * point.x - 3 * point.y + 1;
            if (family == "saddle") return point.x * point.x - point.z * point.z;
            if (family == "trig") return Math.Sin(Math.PI * point.y) + Math.Cos(point.z);
            if (family == "exponential") return Math.Exp(point.x / 2) + point.y;
            if (family == "absolute") return Math.Abs(point.x - point.z);
            if (family == "atan") return Math.Atan(point.y) + point.z;
            if (family == "cubeRoot")
                return (point.x < 0 ? -Math.Pow(-point.x, 1.0 / 3.0) : Math.Pow(point.x, 1.0 / 3.0)) + point.y;
            if (family == "parameters") return parameters["a"] * point.x + parameters["b"] * point.z;
            if (family == "squareRoot") return Math.Sqrt(4 - point.x * point.x - point.z * point.z);
            if (family == "asin") return Math.Asin(point.x / 2) + point.y;
            if (family == "acos") return Math.Acos(point.y / 2) + point.z;
            if (family == "naturalLog") return Math.Log(point.x + 2) + point.y;
            if (family == "baseTenLog") return Math.Log10(point.y + 2) + point.z;
            return Math.Log(point.x + 2, 2) + point.z;
        }

        private static void AssertRenderable(SurfaceResult result, string source)
        {
            Assert.That(result.Mesh, Is.Not.Null, source);
            Assert.That(result.Mesh.vertexCount, Is.GreaterThan(0), source);
            Assert.That(result.Triangles, Is.GreaterThan(0), source);
            foreach (Vector3 vertex in result.Mesh.vertices)
            {
                Assert.That(IsFinite(vertex.x) && IsFinite(vertex.y) && IsFinite(vertex.z), Is.True,
                    source + " created a non-finite vertex.");
            }

            Vector3[] vertices = result.Mesh.vertices;
            int[] triangles = result.Mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]];
                Vector3 b = vertices[triangles[i + 1]];
                Vector3 c = vertices[triangles[i + 2]];
                Assert.That(Vector3.Cross(b - a, c - a).sqrMagnitude, Is.GreaterThan(1e-12f),
                    source + " created a zero-area triangle.");
            }
            foreach (Vector3 normal in result.Mesh.normals)
            {
                Assert.That(IsFinite(normal.x) && IsFinite(normal.y) && IsFinite(normal.z), Is.True,
                    source + " created a non-finite normal.");
                Assert.That(normal.sqrMagnitude, Is.GreaterThan(0.9f),
                    source + " created an unusable normal.");
            }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static double Axis(Vector3 unityPoint, SurfaceAxis axis)
        {
            return GraphCoordinates.Coordinate(GraphCoordinates.ToMath(unityPoint), axis);
        }

        private static SurfaceSettings Settings(double min, double max, int cells)
        {
            return new SurfaceSettings
            {
                xMin = min,
                xMax = max,
                yMin = min,
                yMax = max,
                zMin = min,
                zMax = max,
                cells = cells,
                maximumAbsoluteHeight = 100
            };
        }

        private static Dictionary<string, double> EmptyParameters()
        {
            return new Dictionary<string, double>();
        }

        private static ParsedFormula Parse(string source, IEnumerable<string> parameterNames)
        {
            FormulaParser parser = new FormulaParser();
            bool parsed = parser.TryParse(
                source, parameterNames, out ParsedFormula formula, out FormulaError error);
            Assert.That(parsed, Is.True, error == null ? "Formula did not parse." : error.Message);
            return formula;
        }

        private static SurfaceResult Generate(
            string source,
            SurfaceSettings settings,
            IDictionary<string, double> parameters)
        {
            ParsedFormula formula = Parse(source, parameters.Keys);
            bool generated = new SurfaceGenerator().TryGenerate(
                formula, settings, parameters, out SurfaceResult result, out string message);
            Assert.That(generated, Is.True, source + ": " + message);
            return result;
        }
    }
}
