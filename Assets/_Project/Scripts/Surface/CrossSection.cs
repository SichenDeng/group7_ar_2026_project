using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARFunctionLab
{
    /// <summary>Which coordinate the cutting plane holds fixed.</summary>
    public enum CrossSectionAxis
    {
        /// <summary>The plane is x = value, so the curve runs along y.</summary>
        X,
        /// <summary>The plane is y = value, so the curve runs along x.</summary>
        Y,
        /// <summary>The plane is z = value, so the curve runs along the other independent axis.</summary>
        Z
    }

    [Serializable]
    public class CrossSectionSettings
    {
        public bool enabled;
        public CrossSectionAxis axis = CrossSectionAxis.X;
        public double value;
        public int samples = 256;

        public CrossSectionSettings Copy()
        {
            return (CrossSectionSettings)MemberwiseClone();
        }

        /// <summary>Domain of the coordinate the plane holds fixed.</summary>
        public static void GetFixedRange(SurfaceSettings surface, CrossSectionAxis axis, out double min, out double max)
        {
            surface.GetDomain(ToSurfaceAxis(axis), out min, out max);
        }

        /// <summary>Domain of the coordinate the curve sweeps across.</summary>
        public static void GetFreeRange(
            SurfaceSettings surface,
            ParsedFormula formula,
            CrossSectionAxis axis,
            out double min,
            out double max)
        {
            SurfaceAxis free = GraphCoordinates.OtherIndependentAxis(
                formula.DependentAxis, ToSurfaceAxis(axis));
            surface.GetDomain(free, out min, out max);
        }

        /// <summary>Keeps the plane inside the plotted domain after the domain changes.</summary>
        public void ClampToDomain(SurfaceSettings surface, ParsedFormula formula = null)
        {
            if (formula != null && ToSurfaceAxis(axis) == formula.DependentAxis)
                axis = FirstIndependentAxis(formula);
            double min;
            double max;
            GetFixedRange(surface, axis, out min, out max);
            if (!FunctionCatalog.IsFinite(value)) value = 0;
            value = Math.Max(min, Math.Min(max, value));
        }

        public static CrossSectionAxis FirstIndependentAxis(ParsedFormula formula)
        {
            SurfaceAxis first;
            SurfaceAxis ignored;
            GraphCoordinates.IndependentAxes(formula.DependentAxis, out first, out ignored);
            return FromSurfaceAxis(first);
        }

        public static CrossSectionAxis NextIndependentAxis(ParsedFormula formula, CrossSectionAxis current)
        {
            SurfaceAxis first;
            SurfaceAxis second;
            GraphCoordinates.IndependentAxes(formula.DependentAxis, out first, out second);
            return ToSurfaceAxis(current) == first ? FromSurfaceAxis(second) : FromSurfaceAxis(first);
        }

        public static SurfaceAxis ToSurfaceAxis(CrossSectionAxis axis)
        {
            if (axis == CrossSectionAxis.X) return SurfaceAxis.X;
            if (axis == CrossSectionAxis.Y) return SurfaceAxis.Y;
            return SurfaceAxis.Z;
        }

        public static CrossSectionAxis FromSurfaceAxis(SurfaceAxis axis)
        {
            if (axis == SurfaceAxis.X) return CrossSectionAxis.X;
            if (axis == SurfaceAxis.Y) return CrossSectionAxis.Y;
            return CrossSectionAxis.Z;
        }
    }

    /// <summary>
    /// The sampled cut, together with enough detail to tell the user why a curve is incomplete
    /// instead of silently drawing nothing.
    /// </summary>
    public class CrossSectionCurve
    {
        /// <summary>One polyline per run of consecutive defined samples.</summary>
        public readonly List<List<Vector3>> Segments = new List<List<Vector3>>();
        /// <summary>Points where a drawable run meets a gap, for marking the discontinuity.</summary>
        public readonly List<Vector3> Breaks = new List<Vector3>();
        /// <summary>Samples the formula could not evaluate, such as a division by zero.</summary>
        public int UndefinedSamples;
        /// <summary>Samples that evaluated past the height limit.</summary>
        public int ExcludedSamples;
        /// <summary>Samples that produced drawable points, including isolated points.</summary>
        public int ValidSamples;
        /// <summary>Edges separated because midpoint sampling found a vertical asymptote.</summary>
        public int Discontinuities;
        /// <summary>True when the plane lies outside the plotted domain, so nothing was sampled.</summary>
        public bool OutsideDomain;

        public bool HasGaps { get { return UndefinedSamples > 0 || ExcludedSamples > 0 || Discontinuities > 0; } }
        public bool IsEmpty { get { return Segments.Count == 0; } }
    }

    public static class CrossSectionSampler
    {
        public const int MinimumSamples = 2;
        public const int MaximumSamples = 2048;

        /// <summary>
        /// Uses the requested resolution normally, but retries at the maximum resolution when the
        /// coarse pass is empty but contains undefined or height-clipped samples. This catches a
        /// very narrow valid interval whether the coarse grid hits one point or misses it entirely.
        /// </summary>
        public static CrossSectionCurve SampleAdaptive(
            ParsedFormula formula,
            SurfaceSettings surface,
            IDictionary<string, double> parameters,
            CrossSectionAxis axis,
            double value,
            int samples)
        {
            CrossSectionCurve curve = Sample(formula, surface, parameters, axis, value, samples);
            int requested = Mathf.Clamp(samples, MinimumSamples, MaximumSamples);
            bool mayContainNarrowInterval = curve.UndefinedSamples > 0 || curve.ExcludedSamples > 0;
            if (!curve.OutsideDomain && curve.IsEmpty && mayContainNarrowInterval && requested < MaximumSamples)
                return Sample(formula, surface, parameters, axis, value, MaximumSamples);
            return curve;
        }

        /// <summary>
        /// Samples the surface along the cutting plane. Undefined samples break the curve. At the
        /// height limit, one clamped boundary point is retained so repeated unbounded branches
        /// terminate at the same visible height. Each boundary between a drawable run and a gap is recorded in
        /// <see cref="CrossSectionCurve.Breaks"/>. Points are in Unity space via
        /// <see cref="GraphCoordinates.ToUnity"/>.
        /// </summary>
        public static CrossSectionCurve Sample(
            ParsedFormula formula,
            SurfaceSettings surface,
            IDictionary<string, double> parameters,
            CrossSectionAxis axis,
            double value,
            int samples)
        {
            CrossSectionCurve curve = new CrossSectionCurve();
            if (formula == null || surface == null) return curve;
            string ignored;
            if (!surface.Validate(out ignored)) return curve;
            if (!FunctionCatalog.IsFinite(value)) return curve;
            SurfaceAxis fixedAxis = CrossSectionSettings.ToSurfaceAxis(axis);
            if (fixedAxis == formula.DependentAxis) return curve;

            double fixedMin;
            double fixedMax;
            CrossSectionSettings.GetFixedRange(surface, axis, out fixedMin, out fixedMax);
            if (value < fixedMin || value > fixedMax)
            {
                curve.OutsideDomain = true;
                return curve;
            }

            double freeMin;
            double freeMax;
            CrossSectionSettings.GetFreeRange(surface, formula, axis, out freeMin, out freeMax);
            SurfaceAxis freeAxis = GraphCoordinates.OtherIndependentAxis(
                formula.DependentAxis, fixedAxis);

            int count = Mathf.Clamp(samples, MinimumSamples, MaximumSamples);
            bool[] defined = new bool[count + 1];
            bool[] visible = new bool[count + 1];
            double[] outputs = new double[count + 1];
            Vector3[] points = new Vector3[count + 1];
            bool[] discontinuityBefore = new bool[count + 1];

            for (int i = 0; i <= count; i++)
            {
                double t = freeMin + (freeMax - freeMin) * i / count;
                double x = 0;
                double y = 0;
                double z = 0;
                GraphCoordinates.SetCoordinate(ref x, ref y, ref z, fixedAxis, value);
                GraphCoordinates.SetCoordinate(ref x, ref y, ref z, freeAxis, t);
                double output;
                EvaluationError error;
                if (!formula.TryEvaluate(x, y, z, parameters, out output, out error))
                {
                    curve.UndefinedSamples++;
                }
                else
                {
                    defined[i] = true;
                    outputs[i] = output;
                    if (Math.Abs(output) > surface.maximumAbsoluteHeight)
                        curve.ExcludedSamples++;
                    else
                    {
                        visible[i] = true;
                        curve.ValidSamples++;
                    }
                    output = Math.Max(
                        -surface.maximumAbsoluteHeight,
                        Math.Min(surface.maximumAbsoluteHeight, output));
                    GraphCoordinates.SetCoordinate(
                        ref x, ref y, ref z, formula.DependentAxis, output);
                    points[i] = GraphCoordinates.ToUnity(x, y, z);
                }
            }

            bool[] originalVisible = (bool[])visible.Clone();
            for (int i = 1; i <= count; i++)
            {
                if (!defined[i - 1] || !defined[i]) continue;
                if (!DiscontinuityDetector.IsContinuous(
                    formula, parameters, points[i - 1], points[i], surface.maximumAbsoluteHeight))
                {
                    SnapToHeightLimit(
                        ref points[i - 1], outputs[i - 1], formula.DependentAxis,
                        surface.maximumAbsoluteHeight);
                    SnapToHeightLimit(
                        ref points[i], outputs[i], formula.DependentAxis,
                        surface.maximumAbsoluteHeight);
                    visible[i - 1] = true;
                    visible[i] = true;
                    discontinuityBefore[i] = true;
                    curve.Discontinuities++;
                }
                else if (originalVisible[i - 1] != originalVisible[i])
                {
                    // Keep one clamped point at a continuous height-limit crossing.
                    if (!originalVisible[i - 1]) visible[i - 1] = true;
                    if (!originalVisible[i]) visible[i] = true;
                }
            }

            List<Vector3> current = null;
            for (int i = 0; i <= count; i++)
            {
                bool previousVisible = i > 0 && visible[i - 1];
                if (discontinuityBefore[i])
                {
                    if (previousVisible) curve.Breaks.Add(points[i - 1]);
                    curve.Breaks.Add(points[i]);
                    current = null;
                }
                else if (i > 0 && previousVisible != visible[i])
                {
                    curve.Breaks.Add(previousVisible ? points[i - 1] : points[i]);
                    if (!visible[i]) current = null;
                }

                if (!visible[i]) continue;
                if (current == null)
                {
                    current = new List<Vector3>();
                    curve.Segments.Add(current);
                }
                current.Add(points[i]);
            }

            // A lone point cannot be drawn as a line, but its break marker is still reported.
            for (int i = curve.Segments.Count - 1; i >= 0; i--)
            {
                if (curve.Segments[i].Count < 2) curve.Segments.RemoveAt(i);
            }
            return curve;
        }

        private static void SnapToHeightLimit(
            ref Vector3 point,
            double output,
            SurfaceAxis dependentAxis,
            double maximumAbsoluteHeight)
        {
            Vector3 math = GraphCoordinates.ToMath(point);
            double x = math.x;
            double y = math.y;
            double z = math.z;
            GraphCoordinates.SetCoordinate(
                ref x, ref y, ref z, dependentAxis,
                output < 0 ? -maximumAbsoluteHeight : maximumAbsoluteHeight);
            point = GraphCoordinates.ToUnity(x, y, z);
        }
    }
}
