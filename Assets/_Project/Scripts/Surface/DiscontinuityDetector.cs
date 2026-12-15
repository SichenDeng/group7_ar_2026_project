using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARFunctionLab
{
    /// <summary>
    /// Detects an apparent sign change caused by a vertical asymptote rather than a genuine zero.
    /// Extra edge checks are only needed for sign-changing edges, so ordinary surface generation
    /// keeps the same cost while tan, reciprocal and similar functions do not bridge their gaps.
    /// </summary>
    public static class DiscontinuityDetector
    {
        public static bool IsContinuous(
            ParsedFormula formula,
            IDictionary<string, double> parameters,
            Vector3 from,
            Vector3 to,
            double maximumAbsoluteHeight)
        {
            Vector3 fromMath = GraphCoordinates.ToMath(from);
            Vector3 toMath = GraphCoordinates.ToMath(to);
            double fromOutput = GraphCoordinates.Coordinate(fromMath, formula.DependentAxis);
            double toOutput = GraphCoordinates.Coordinate(toMath, formula.DependentAxis);
            if (fromOutput == 0 || toOutput == 0 || Math.Sign(fromOutput) == Math.Sign(toOutput))
                return true;

            double endpointJump = Math.Abs(fromOutput - toOutput);
            double tolerance = Math.Max(1e-6, endpointJump * 0.55);
            return MatchesEdge(
                       formula, parameters, fromMath, toMath, fromOutput, toOutput,
                       0.25, tolerance, maximumAbsoluteHeight)
                   && MatchesEdge(
                       formula, parameters, fromMath, toMath, fromOutput, toOutput,
                       0.5, tolerance, maximumAbsoluteHeight)
                   && MatchesEdge(
                       formula, parameters, fromMath, toMath, fromOutput, toOutput,
                       0.75, tolerance, maximumAbsoluteHeight);
        }

        private static bool MatchesEdge(
            ParsedFormula formula,
            IDictionary<string, double> parameters,
            Vector3 from,
            Vector3 to,
            double fromOutput,
            double toOutput,
            double t,
            double tolerance,
            double maximumAbsoluteHeight)
        {
            Vector3 point = Vector3.Lerp(from, to, (float)t);
            double sampled;
            EvaluationError error;
            if (!formula.TryEvaluate(
                point.x, point.y, point.z, parameters, out sampled, out error)) return false;
            if (!FunctionCatalog.IsFinite(sampled) || Math.Abs(sampled) > maximumAbsoluteHeight)
                return false;
            double linear = fromOutput + (toOutput - fromOutput) * t;
            return Math.Abs(sampled - linear) <= tolerance;
        }
    }
}
