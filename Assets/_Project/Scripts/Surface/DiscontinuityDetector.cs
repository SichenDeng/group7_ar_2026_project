using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARFunctionLab
{
    /// <summary>
    /// Detects an apparent sign change caused by a vertical asymptote rather than a genuine zero.
    /// The midpoint check is only needed for sign-changing edges, so ordinary surface generation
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
            double fromHeight = from.y;
            double toHeight = to.y;
            if (fromHeight == 0 || toHeight == 0 || Math.Sign(fromHeight) == Math.Sign(toHeight))
                return true;

            double x = (from.x + to.x) * 0.5;
            double y = (from.z + to.z) * 0.5;
            double midpoint;
            EvaluationError error;
            if (!formula.TryEvaluate(x, y, parameters, out midpoint, out error)) return false;
            if (!FunctionCatalog.IsFinite(midpoint) || Math.Abs(midpoint) > maximumAbsoluteHeight) return false;

            double linearMidpoint = (fromHeight + toHeight) * 0.5;
            double endpointJump = Math.Abs(fromHeight - toHeight);
            double midpointError = Math.Abs(midpoint - linearMidpoint);
            return midpointError <= Math.Max(1e-6, endpointJump * 0.55);
        }
    }
}
