using System.Collections.Generic;
using UnityEngine;

namespace ARFunctionLab
{
    /// <summary>
    /// LineRenderer widths are in world units even when its points are local, so a graph scaled
    /// down to fit the room would otherwise draw metre-wide ribbons. Widths are stored in the
    /// graph's local units and converted with the current world scale whenever it changes.
    /// </summary>
    public sealed class LineWidths
    {
        private static readonly AnimationCurve Unit = AnimationCurve.Constant(0f, 1f, 1f);
        private readonly List<LineRenderer> lines = new List<LineRenderer>();
        private readonly List<float> localWidths = new List<float>();
        private float appliedScale = float.NaN;

        public void Clear()
        {
            lines.Clear();
            localWidths.Clear();
            appliedScale = float.NaN;
        }

        public void Add(LineRenderer line, float localWidth)
        {
            line.widthCurve = Unit;
            lines.Add(line);
            localWidths.Add(localWidth);
            appliedScale = float.NaN;
        }

        public void Apply(float worldScale)
        {
            if (worldScale == appliedScale) return;
            appliedScale = worldScale;
            for (int i = 0; i < lines.Count; i++)
                if (lines[i] != null) lines[i].widthMultiplier = localWidths[i] * Mathf.Abs(worldScale);
        }

        /// <summary>World width of a line, for tests.</summary>
        public static float WorldWidth(LineRenderer line) => line.widthMultiplier * line.widthCurve.Evaluate(0f);
    }
}
