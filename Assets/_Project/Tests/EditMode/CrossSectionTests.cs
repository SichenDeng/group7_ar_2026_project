using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ARFunctionLab.Tests
{
    public class CrossSectionTests
    {
        private const float MeshTolerance = 1e-5f;

        [Test]
        public void FlatSurfaceProducesOneContinuousSegment()
        {
            CrossSectionCurve curve = Sample("0", Settings(), CrossSectionAxis.X, 0, 16);

            Assert.That(curve.Segments.Count, Is.EqualTo(1));
            Assert.That(curve.Segments[0].Count, Is.EqualTo(17), "A sample count of n yields n + 1 points.");
            Assert.That(curve.HasGaps, Is.False);
            Assert.That(curve.Breaks, Is.Empty, "A continuous curve has nothing to mark.");
            foreach (Vector3 point in curve.Segments[0])
            {
                Vector3 math = GraphCoordinates.ToMath(point);
                Assert.That(math.x, Is.EqualTo(0f).Within(MeshTolerance), "x is held fixed by the plane.");
                Assert.That(math.z, Is.EqualTo(0f).Within(MeshTolerance));
            }
        }

        [Test]
        public void ParaboloidCrossSectionMatchesIndependentCalculation()
        {
            CrossSectionCurve curve = Sample("x^2+y^2", Settings(), CrossSectionAxis.X, 1, 8);

            Assert.That(curve.Segments.Count, Is.EqualTo(1));
            foreach (Vector3 point in curve.Segments[0])
            {
                Vector3 math = GraphCoordinates.ToMath(point);
                Assert.That(math.x, Is.EqualTo(1f).Within(MeshTolerance));
                Assert.That(math.z, Is.EqualTo(1f + math.y * math.y).Within(MeshTolerance));
            }
        }

        [Test]
        public void AxisYHoldsTheYCoordinateFixed()
        {
            CrossSectionCurve curve = Sample("x^2+y^2", Settings(), CrossSectionAxis.Y, 1, 8);

            Assert.That(curve.Segments.Count, Is.EqualTo(1));
            foreach (Vector3 point in curve.Segments[0])
            {
                Vector3 math = GraphCoordinates.ToMath(point);
                Assert.That(math.y, Is.EqualTo(1f).Within(MeshTolerance));
                Assert.That(math.z, Is.EqualTo(math.x * math.x + 1f).Within(MeshTolerance));
            }
        }

        [Test]
        public void YExplicitSurfaceCutsAlongXAndSweepsZ()
        {
            SurfaceSettings settings = Settings();
            settings.xMin = -1;
            settings.xMax = 1;
            settings.zMin = -2;
            settings.zMax = 2;

            CrossSectionCurve curve = Sample(
                "y = x^2+z^2", settings, CrossSectionAxis.X, 1, 4);

            Assert.That(curve.Segments.Count, Is.EqualTo(1));
            Assert.That(curve.Segments[0].Count, Is.EqualTo(5));
            foreach (Vector3 point in curve.Segments[0])
            {
                Vector3 math = GraphCoordinates.ToMath(point);
                Assert.That(math.x, Is.EqualTo(1f).Within(MeshTolerance));
                Assert.That(math.y, Is.EqualTo(1f + math.z * math.z).Within(MeshTolerance));
            }
        }

        [Test]
        public void XExplicitSurfaceCutsAlongZAndSweepsY()
        {
            SurfaceSettings settings = Settings();
            settings.yMin = -2;
            settings.yMax = 2;
            settings.zMin = -1;
            settings.zMax = 1;

            CrossSectionCurve curve = Sample(
                "x = y-z", settings, CrossSectionAxis.Z, 1, 4);

            Assert.That(curve.Segments.Count, Is.EqualTo(1));
            Assert.That(curve.Segments[0].Count, Is.EqualTo(5));
            foreach (Vector3 point in curve.Segments[0])
            {
                Vector3 math = GraphCoordinates.ToMath(point);
                Assert.That(math.z, Is.EqualTo(1f).Within(MeshTolerance));
                Assert.That(math.x, Is.EqualTo(math.y - 1f).Within(MeshTolerance));
            }
        }

        [Test]
        public void CuttingAlongTheDependentAxisIsRejected()
        {
            CrossSectionCurve curve = Sample(
                "y = x+z", Settings(), CrossSectionAxis.Y, 0, 8);

            Assert.That(curve.Segments, Is.Empty);
            Assert.That(curve.ValidSamples, Is.Zero);
        }

        [Test]
        public void CutAxisCyclesBetweenTheTwoIndependentVariables()
        {
            FormulaParser parser = new FormulaParser();
            Assert.That(parser.TryParse(
                "y = x+z", null, out ParsedFormula formula, out FormulaError error),
                Is.True, error == null ? "Formula did not parse." : error.Message);

            Assert.That(CrossSectionSettings.FirstIndependentAxis(formula), Is.EqualTo(CrossSectionAxis.X));
            Assert.That(
                CrossSectionSettings.NextIndependentAxis(formula, CrossSectionAxis.X),
                Is.EqualTo(CrossSectionAxis.Z));
            Assert.That(
                CrossSectionSettings.NextIndependentAxis(formula, CrossSectionAxis.Z),
                Is.EqualTo(CrossSectionAxis.X));
        }

        [Test]
        public void EachAxisSweepsItsOwnCoordinate()
        {
            // Deliberately asymmetric so swapping the two ranges would be visible.
            SurfaceSettings settings = Settings();
            settings.xMin = -1;
            settings.xMax = 1;
            settings.yMin = -5;
            settings.yMax = 5;

            List<Vector3> alongY = Sample("0", settings, CrossSectionAxis.X, 0, 4).Segments[0];
            List<Vector3> alongX = Sample("0", settings, CrossSectionAxis.Y, 0, 4).Segments[0];

            Assert.That(GraphCoordinates.ToMath(alongY[0]).y, Is.EqualTo(-5f).Within(MeshTolerance));
            Assert.That(GraphCoordinates.ToMath(alongY[4]).y, Is.EqualTo(5f).Within(MeshTolerance));
            Assert.That(GraphCoordinates.ToMath(alongX[0]).x, Is.EqualTo(-1f).Within(MeshTolerance));
            Assert.That(GraphCoordinates.ToMath(alongX[4]).x, Is.EqualTo(1f).Within(MeshTolerance));
        }

        [Test]
        public void PlaneOutsideTheDomainIsReportedRatherThanSilent()
        {
            CrossSectionCurve above = Sample("0", Settings(), CrossSectionAxis.X, 5, 16);
            CrossSectionCurve below = Sample("0", Settings(), CrossSectionAxis.X, -5, 16);

            Assert.That(above.Segments, Is.Empty);
            Assert.That(above.OutsideDomain, Is.True);
            Assert.That(below.OutsideDomain, Is.True);
        }

        [Test]
        public void UndefinedSampleSplitsTheCurveAndIsMarked()
        {
            SurfaceSettings settings = Settings();
            settings.xMin = -1;
            settings.xMax = 1;
            settings.yMin = -1;
            settings.yMax = 1;

            // Sampling hits y = 0 exactly, where 1/y is a division by zero.
            CrossSectionCurve curve = Sample("1/y", settings, CrossSectionAxis.X, 0, 4);

            Assert.That(curve.Segments.Count, Is.EqualTo(2), "The curve breaks either side of the discontinuity.");
            Assert.That(curve.Segments[0].Count, Is.EqualTo(2));
            Assert.That(curve.Segments[1].Count, Is.EqualTo(2));
            Assert.That(curve.UndefinedSamples, Is.EqualTo(1));
            Assert.That(curve.ExcludedSamples, Is.Zero);
            Assert.That(curve.Breaks.Count, Is.EqualTo(2), "Both sides of the gap are marked.");
        }

        [Test]
        public void SamplesBeyondTheHeightLimitAreDroppedAndMarked()
        {
            SurfaceSettings settings = Settings();
            settings.maximumAbsoluteHeight = 2;

            // z = y^2 over [-2, 2]; the four outermost samples exceed the limit.
            CrossSectionCurve curve = Sample("x^2+y^2", settings, CrossSectionAxis.X, 0, 8);

            Assert.That(curve.Segments.Count, Is.EqualTo(1));
            Assert.That(curve.Segments[0].Count, Is.EqualTo(7),
                "The five interior samples plus two clipped boundary points are visible.");
            Assert.That(curve.ExcludedSamples, Is.EqualTo(4));
            Assert.That(curve.UndefinedSamples, Is.Zero);
            Assert.That(curve.Breaks.Count, Is.EqualTo(2), "Each clipped end is marked.");
            foreach (Vector3 point in curve.Segments[0])
            {
                Assert.That(Mathf.Abs(GraphCoordinates.ToMath(point).z), Is.LessThanOrEqualTo(2f + MeshTolerance));
            }
        }

        [Test]
        public void TangentCrossSectionBreaksAcrossVerticalAsymptote()
        {
            SurfaceSettings settings = Settings();
            settings.xMin = 1;
            settings.xMax = 2;
            settings.yMin = -1;
            settings.yMax = 1;
            settings.maximumAbsoluteHeight = 1000;

            CrossSectionCurve curve = Sample("tan(x)", settings, CrossSectionAxis.Y, 0, 8);

            Assert.That(curve.Segments.Count, Is.EqualTo(2));
            Assert.That(curve.Discontinuities, Is.EqualTo(1));
            Assert.That(curve.Breaks.Count, Is.EqualTo(2));
        }

        [Test]
        public void TeammateTangentCaseDoesNotConnectAcrossAnyAsymptote()
        {
            SurfaceSettings settings = Settings();
            settings.xMin = -10;
            settings.xMax = 10;
            settings.yMin = -10;
            settings.yMax = 10;
            settings.maximumAbsoluteHeight = 100;

            CrossSectionCurve curve = Sample("tan(y)", settings, CrossSectionAxis.X, 0, 256);

            Assert.That(curve.Segments.Count, Is.GreaterThan(1));
            foreach (List<Vector3> segment in curve.Segments)
            {
                for (int i = 1; i < segment.Count; i++)
                {
                    double from = GraphCoordinates.ToMath(segment[i - 1]).y;
                    double to = GraphCoordinates.ToMath(segment[i]).y;
                    Assert.That(CrossesTangentAsymptote(from, to), Is.False,
                        "A curve segment must not bridge a tan(y) asymptote.");
                }
            }
        }

        [Test]
        public void CompleteTangentCutBranchesShareTheSameVisibleHeight()
        {
            SurfaceSettings settings = Settings();
            settings.xMin = -10;
            settings.xMax = 10;
            settings.yMin = -10;
            settings.yMax = 10;
            settings.maximumAbsoluteHeight = 100;

            CrossSectionCurve curve = Sample("tan(y)", settings, CrossSectionAxis.X, 0, 256);

            Assert.That(curve.Segments.Count, Is.GreaterThan(2));
            for (int i = 1; i < curve.Segments.Count - 1; i++)
            {
                List<Vector3> segment = curve.Segments[i];
                Assert.That(segment.Count, Is.GreaterThan(1));
                float first = GraphCoordinates.ToMath(segment[0]).z;
                float last = GraphCoordinates.ToMath(segment[segment.Count - 1]).z;
                Assert.That(Mathf.Abs(first), Is.EqualTo(100f).Within(MeshTolerance),
                    "A complete tangent branch did not start at the shared display limit.");
                Assert.That(Mathf.Abs(last), Is.EqualTo(100f).Within(MeshTolerance),
                    "A complete tangent branch did not end at the shared display limit.");
                Assert.That(Mathf.Sign(first), Is.Not.EqualTo(Mathf.Sign(last)),
                    "The branch should run from one height boundary to the other.");
            }
        }

        [Test]
        public void TeammateParaboloidCaseIsHeightClippedNotUndefined()
        {
            SurfaceSettings settings = Settings();
            settings.xMin = -10;
            settings.xMax = 10;
            settings.yMin = -10;
            settings.yMax = 10;
            settings.maximumAbsoluteHeight = 100;

            CrossSectionCurve curve = Sample("x^2+y^2", settings, CrossSectionAxis.Y, 8, 256);

            Assert.That(curve.UndefinedSamples, Is.Zero);
            Assert.That(curve.ExcludedSamples, Is.GreaterThan(0));
            Assert.That(CrossSectionStatus.Describe(curve),
                Is.EqualTo("The cut extends beyond the display height limit; clipped ends are marked in red."));
        }

        [Test]
        public void NarrowSphereEdgeCutIsFoundByAdaptiveSampling()
        {
            SurfaceSettings settings = Settings();
            settings.xMin = -10;
            settings.xMax = 10;
            settings.yMin = -10;
            settings.yMax = 10;

            FormulaParser parser = new FormulaParser();
            bool parsed = parser.TryParse(
                "sqrt(4-x^2-y^2)", null, out ParsedFormula formula, out FormulaError error);
            Assert.That(parsed, Is.True, error == null ? "Formula did not parse." : error.Message);

            CrossSectionCurve curve = CrossSectionSampler.SampleAdaptive(
                formula,
                settings,
                new Dictionary<string, double>(),
                CrossSectionAxis.X,
                1.999,
                256);

            Assert.That(curve.Segments, Is.Not.Empty,
                "The narrow semicircle near x = 2 must not be discarded as a lone coarse sample.");
            Assert.That(curve.ValidSamples, Is.GreaterThan(1));
            Assert.That(CrossSectionStatus.Describe(curve), Does.Not.StartWith("No cut here"));
            foreach (List<Vector3> segment in curve.Segments)
            {
                foreach (Vector3 point in segment)
                {
                    Vector3 math = GraphCoordinates.ToMath(point);
                    Assert.That(math.x, Is.EqualTo(1.999f).Within(MeshTolerance));
                    Assert.That(math.z * math.z + math.x * math.x + math.y * math.y,
                        Is.EqualTo(4f).Within(2e-4f));
                }
            }
        }

        [Test]
        public void NarrowCutBetweenCoarseSamplesIsStillFound()
        {
            SurfaceSettings settings = Settings();
            settings.xMin = -10;
            settings.xMax = 10;
            settings.yMin = -10;
            settings.yMax = 10;

            CrossSectionCurve curve = SampleAdaptive(
                "sqrt(4-x^2-(y-0.039)^2)", settings, CrossSectionAxis.X, 1.9999, 256);

            Assert.That(curve.Segments, Is.Not.Empty,
                "The valid y interval lies between the 256-sample grid points but is still real.");
            Assert.That(curve.ValidSamples, Is.GreaterThan(1));
        }

        [Test]
        public void NarrowEdgeCutWorksForYAxisPlaneToo()
        {
            SurfaceSettings settings = Settings();
            settings.xMin = -10;
            settings.xMax = 10;
            settings.yMin = -10;
            settings.yMax = 10;

            CrossSectionCurve curve = SampleAdaptive(
                "sqrt(4-x^2-y^2)", settings, CrossSectionAxis.Y, 1.999, 256);

            Assert.That(curve.Segments, Is.Not.Empty);
            foreach (Vector3 point in curve.Segments[0])
                Assert.That(GraphCoordinates.ToMath(point).y, Is.EqualTo(1.999f).Within(MeshTolerance));
        }

        [Test]
        public void TangentPlaneReportsPointContactRatherThanUndefinedLine()
        {
            SurfaceSettings settings = Settings();
            settings.xMin = -10;
            settings.xMax = 10;
            settings.yMin = -10;
            settings.yMax = 10;

            CrossSectionCurve curve = SampleAdaptive(
                "sqrt(4-x^2-y^2)", settings, CrossSectionAxis.X, 2, 256);

            Assert.That(curve.Segments, Is.Empty, "A single tangent point is not a curve segment.");
            Assert.That(curve.ValidSamples, Is.EqualTo(1));
            Assert.That(CrossSectionStatus.Describe(curve),
                Is.EqualTo("No continuous cut is visible at this resolution."));
        }

        [Test]
        public void NarrowHeightLimitedCutBetweenCoarseSamplesIsFoundAdaptively()
        {
            SurfaceSettings settings = Settings();
            settings.yMin = -10;
            settings.yMax = 10;
            settings.maximumAbsoluteHeight = 0.1;

            CrossSectionCurve curve = SampleAdaptive(
                "1000*(y-0.039)^2", settings, CrossSectionAxis.X, 0, 256);

            Assert.That(curve.Segments, Is.Not.Empty);
            Assert.That(curve.ValidSamples, Is.GreaterThan(1));
            Assert.That(curve.UndefinedSamples, Is.Zero);
            Assert.That(curve.ExcludedSamples, Is.GreaterThan(0));
        }

        [Test]
        public void FullyUndefinedCutRemainsEmptyAfterAdaptiveRetry()
        {
            SurfaceSettings settings = Settings();
            settings.xMin = -10;
            settings.xMax = 10;
            settings.yMin = -10;
            settings.yMax = 10;

            CrossSectionCurve curve = SampleAdaptive(
                "sqrt(4-x^2-y^2)", settings, CrossSectionAxis.X, 3, 256);

            Assert.That(curve.Segments, Is.Empty);
            Assert.That(curve.ValidSamples, Is.Zero);
            Assert.That(CrossSectionStatus.Describe(curve),
                Is.EqualTo("No cut here: the surface is undefined along this line."));
        }

        [Test]
        public void ReciprocalCutDoesNotBridgeNearBoundaryAsymptote()
        {
            SurfaceSettings settings = Settings();
            settings.yMin = -2;
            settings.yMax = 2;
            settings.maximumAbsoluteHeight = 1000;

            CrossSectionCurve curve = Sample("1/(y-1.99)", settings, CrossSectionAxis.X, 0, 256);

            foreach (List<Vector3> segment in curve.Segments)
            {
                for (int i = 1; i < segment.Count; i++)
                {
                    double from = GraphCoordinates.ToMath(segment[i - 1]).y;
                    double to = GraphCoordinates.ToMath(segment[i]).y;
                    Assert.That(from < 1.99 && to > 1.99 || from > 1.99 && to < 1.99, Is.False,
                        "No segment may bridge the reciprocal asymptote.");
                }
            }
        }

        [Test]
        public void IsolatedPointDrawsNoLineButStillReportsTheBreak()
        {
            SurfaceSettings settings = Settings();
            settings.xMin = -1;
            settings.xMax = 1;
            settings.yMin = -1;
            settings.yMax = 1;

            // Sampling y = -1, 0, 1 leaves one defined point either side of the discontinuity,
            // and a run of one point cannot be drawn as a line.
            CrossSectionCurve curve = Sample("1/y", settings, CrossSectionAxis.X, 0, 2);

            Assert.That(curve.Segments, Is.Empty);
            Assert.That(curve.HasGaps, Is.True);
            Assert.That(curve.Breaks.Count, Is.EqualTo(2),
                "Nothing is drawable, so the markers are the only feedback the user gets.");
        }

        [Test]
        public void ClampKeepsThePlaneInsideTheDomain()
        {
            SurfaceSettings settings = Settings();
            CrossSectionSettings cut = new CrossSectionSettings { axis = CrossSectionAxis.X, value = 9 };

            cut.ClampToDomain(settings);
            Assert.That(cut.value, Is.EqualTo(2.0));

            cut.value = -9;
            cut.ClampToDomain(settings);
            Assert.That(cut.value, Is.EqualTo(-2.0));
        }

        [Test]
        public void ClampUsesTheFixedAxisDomain()
        {
            SurfaceSettings settings = Settings();
            settings.xMin = -1;
            settings.xMax = 1;
            settings.yMin = -5;
            settings.yMax = 5;

            CrossSectionSettings cut = new CrossSectionSettings { axis = CrossSectionAxis.Y, value = 4 };
            cut.ClampToDomain(settings);
            Assert.That(cut.value, Is.EqualTo(4.0), "y = 4 is inside the y domain.");

            cut.axis = CrossSectionAxis.X;
            cut.ClampToDomain(settings);
            Assert.That(cut.value, Is.EqualTo(1.0), "The same value must clamp to the narrower x domain.");
        }

        [Test]
        public void MissingFormulaCutsNothing()
        {
            CrossSectionCurve curve = CrossSectionSampler.Sample(
                null, Settings(), new Dictionary<string, double>(), CrossSectionAxis.X, 0, 8);

            Assert.That(curve.Segments, Is.Empty);
            Assert.That(curve.OutsideDomain, Is.False);
        }

        private static SurfaceSettings Settings()
        {
            return new SurfaceSettings
            {
                xMin = -2,
                xMax = 2,
                yMin = -2,
                yMax = 2,
                cells = 8,
                maximumAbsoluteHeight = 100
            };
        }

        private static bool CrossesTangentAsymptote(double from, double to)
        {
            double min = System.Math.Min(from, to);
            double max = System.Math.Max(from, to);
            int first = (int)System.Math.Ceiling((min - System.Math.PI * 0.5) / System.Math.PI);
            double asymptote = System.Math.PI * 0.5 + first * System.Math.PI;
            return asymptote > min && asymptote < max;
        }

        private static CrossSectionCurve Sample(
            string source, SurfaceSettings settings, CrossSectionAxis axis, double value, int samples)
        {
            FormulaParser parser = new FormulaParser();
            bool parsed = parser.TryParse(source, null, out ParsedFormula formula, out FormulaError error);
            Assert.That(parsed, Is.True, error == null ? "Formula did not parse." : error.Message);

            return CrossSectionSampler.Sample(
                formula, settings, new Dictionary<string, double>(), axis, value, samples);
        }

        private static CrossSectionCurve SampleAdaptive(
            string source, SurfaceSettings settings, CrossSectionAxis axis, double value, int samples)
        {
            FormulaParser parser = new FormulaParser();
            bool parsed = parser.TryParse(source, null, out ParsedFormula formula, out FormulaError error);
            Assert.That(parsed, Is.True, error == null ? "Formula did not parse." : error.Message);

            return CrossSectionSampler.SampleAdaptive(
                formula, settings, new Dictionary<string, double>(), axis, value, samples);
        }
    }
}
