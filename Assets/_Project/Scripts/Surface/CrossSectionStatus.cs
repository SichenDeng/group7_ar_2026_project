namespace ARFunctionLab
{
    /// <summary>Explains why a sampled cut is incomplete without confusing clipping with undefined math.</summary>
    public static class CrossSectionStatus
    {
        public static string Describe(CrossSectionCurve curve)
        {
            if (curve == null) return "";
            if (curve.OutsideDomain)
                return "No cut here: the plane is outside the plotted domain.";

            if (curve.IsEmpty)
            {
                if (curve.ValidSamples > 0)
                    return "No continuous cut is visible at this resolution.";
                if (curve.UndefinedSamples > 0)
                    return "No cut here: the surface is undefined along this line.";
                if (curve.ExcludedSamples > 0)
                    return "No visible cut here: it lies outside the display height limit.";
                if (curve.Discontinuities > 0)
                    return "No continuous cut is visible at this resolution.";
                return "";
            }

            if (curve.Discontinuities > 0)
                return "The cut separates at discontinuities, marked in red.";
            if (curve.UndefinedSamples > 0)
                return "The cut breaks where the surface is undefined, marked in red.";
            if (curve.ExcludedSamples > 0)
                return "The cut extends beyond the display height limit; clipped ends are marked in red.";
            return "";
        }
    }
}
