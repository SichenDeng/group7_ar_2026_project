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
            bool linear = true;
            for (int k = 1; k <= 3; k++)
            {
                double t = k * 0.25;
                Vector3 point = Vector3.Lerp(fromMath, toMath, (float)t);
                double sampled;
                EvaluationError error;
                // An undefined or out-of-range sample inside the edge is a gap, not a zero.
                if (!formula.TryEvaluate(point.x, point.y, point.z, parameters, out sampled, out error)
                    || !FunctionCatalog.IsFinite(sampled)
                    || Math.Abs(sampled) > maximumAbsoluteHeight) return false;
                if (Math.Abs(sampled - (fromOutput + (toOutput - fromOutput) * t)) > tolerance)
                    linear = false;
            }
            if (linear) return true;
            // A wavy edge, such as sin(x) on a wide domain where one cell spans much of a
            // period, also strays from the straight line. Follow the sign change down to a tiny
            // interval: at a real zero the two sides meet, at a pole or jump they stay apart.
            return SidesMeet(formula, parameters, fromMath, toMath, fromOutput, toOutput, endpointJump);
        }

        private static bool SidesMeet(
            ParsedFormula formula,
            IDictionary<string, double> parameters,
            Vector3 from,
            Vector3 to,
            double fromOutput,
            double toOutput,
            double endpointJump)
        {
            double low = 0;
            double high = 1;
            double lowOutput = fromOutput;
            double highOutput = toOutput;
            for (int step = 0; step < 40; step++)
            {
                double middle = (low + high) * 0.5;
                double sampled;
                EvaluationError error;
                if (!formula.TryEvaluate(
                        from.x + (double)(to.x - from.x) * middle,
                        from.y + (double)(to.y - from.y) * middle,
                        from.z + (double)(to.z - from.z) * middle,
                        parameters, out sampled, out error)
                    || !FunctionCatalog.IsFinite(sampled)) return false;
                if (sampled == 0) return true;
                if (Math.Sign(sampled) == Math.Sign(lowOutput)) { low = middle; lowOutput = sampled; }
                else { high = middle; highOutput = sampled; }
            }
            return Math.Abs(highOutput - lowOutput) <= Math.Max(1e-9, endpointJump * 1e-3);
        }
    }
}
