using System;
using System.Collections.Generic;

namespace ARFunctionLab
{
    [Serializable]
    public class FormulaParameter
    {
        public string name = "a";
        public double value = 1;
    }

    [Serializable]
    public class SurfaceSettings
    {
        public const int MaximumParameters = 3;
        public const double ParameterSliderMinimum = -10;
        public const double ParameterSliderMaximum = 10;

        public double xMin = -10;
        public double xMax = 10;
        public double yMin = -10;
        public double yMax = 10;
        public double zMin = -10;
        public double zMax = 10;
        public int cells = 128;
        public double maximumAbsoluteHeight = 100;
        /// <summary>
        /// Display clip chosen for the current formula (see SurfaceGenerator.SuggestHeightLimit).
        /// Zero means no extra clip, so only maximumAbsoluteHeight applies.
        /// </summary>
        [NonSerialized] public double displayHeightLimit;

        /// <summary>The height beyond which surface and cut samples are clipped.</summary>
        public double HeightLimit => displayHeightLimit > 0
            ? Math.Min(displayHeightLimit, maximumAbsoluteHeight)
            : maximumAbsoluteHeight;
        public List<FormulaParameter> parameters = new List<FormulaParameter>();

        public bool TryAddParameter(out FormulaParameter parameter)
        {
            parameter = null;
            if (parameters == null) parameters = new List<FormulaParameter>();
            if (parameters.Count >= MaximumParameters) return false;
            string name = NextAvailableParameterName(parameters, "");
            if (name == "") return false;
            parameter = new FormulaParameter { name = name, value = 1 };
            parameters.Add(parameter);
            return true;
        }

        public bool TryCycleParameterName(int index)
        {
            if (parameters == null || index < 0 || index >= parameters.Count || parameters[index] == null)
                return false;
            string next = NextAvailableParameterName(parameters, parameters[index].name);
            if (next == "") return false;
            parameters[index].name = next;
            return true;
        }

        public static string NextAvailableParameterName(IList<FormulaParameter> existing, string after)
        {
            int start = !string.IsNullOrEmpty(after) ? after[0] - 'a' + 1 : 0;
            for (int offset = 0; offset < 23; offset++)
            {
                char candidate = (char)('a' + (start + offset) % 23);
                string name = candidate.ToString();
                if (!FormulaParser.IsParameterName(name)) continue;
                bool used = false;
                if (existing != null)
                {
                    for (int i = 0; i < existing.Count; i++)
                    {
                        FormulaParameter item = existing[i];
                        if (item != null && item.name == name && item.name != after)
                        {
                            used = true;
                            break;
                        }
                    }
                }
                if (!used) return name;
            }
            return "";
        }

        public static double ParameterSliderValue(double value)
        {
            value = Math.Max(ParameterSliderMinimum, Math.Min(ParameterSliderMaximum, value));
            return Math.Round(value * 10, MidpointRounding.AwayFromZero) / 10;
        }

        public SurfaceSettings Copy()
        {
            SurfaceSettings copy = (SurfaceSettings)MemberwiseClone();
            copy.parameters = new List<FormulaParameter>();
            foreach (FormulaParameter parameter in parameters)
                copy.parameters.Add(parameter == null ? null : new FormulaParameter { name = parameter.name, value = parameter.value });
            return copy;
        }

        public bool TryGetParameters(out Dictionary<string, double> values, out string message)
        {
            values = new Dictionary<string, double>();
            message = "";
            for (int i = 0; i < parameters.Count; i++)
            {
                FormulaParameter parameter = parameters[i];
                if (parameter == null || !FormulaParser.IsParameterName(parameter.name))
                {
                    message = "Parameters must use a single lowercase letter, excluding e, x, y and z.";
                    return false;
                }
                if (!FunctionCatalog.IsFinite(parameter.value) || values.ContainsKey(parameter.name))
                {
                    message = "Parameter values must be finite and names must be unique.";
                    return false;
                }
                values.Add(parameter.name, parameter.value);
            }
            return true;
        }

        public bool Validate(out string message)
        {
            message = "";
            if (!FunctionCatalog.IsFinite(xMin) || !FunctionCatalog.IsFinite(xMax)
                || !FunctionCatalog.IsFinite(yMin) || !FunctionCatalog.IsFinite(yMax)
                || !FunctionCatalog.IsFinite(zMin) || !FunctionCatalog.IsFinite(zMax)
                || xMin >= xMax || yMin >= yMax || zMin >= zMax)
                message = "Each domain minimum must be smaller than its maximum.";
            else if (Math.Abs(xMin) > 10000 || Math.Abs(xMax) > 10000
                || Math.Abs(yMin) > 10000 || Math.Abs(yMax) > 10000
                || Math.Abs(zMin) > 10000 || Math.Abs(zMax) > 10000)
                message = "Domain limits must be within -10000 and 10000.";
            else if ((float)xMin >= (float)xMax || (float)yMin >= (float)yMax
                || (float)zMin >= (float)zMax)
                message = "This range is too narrow to display at these coordinates.";
            else if (cells < 2 || cells > 256) message = "Resolution must be between 2 and 256 cells.";
            else if (!FunctionCatalog.IsFinite(maximumAbsoluteHeight) || maximumAbsoluteHeight <= 0 || maximumAbsoluteHeight > 1000000)
                message = "Height limit must be greater than zero and at most 1000000.";
            return message == "";
        }

        public void GetDomain(SurfaceAxis axis, out double min, out double max)
        {
            if (axis == SurfaceAxis.X) { min = xMin; max = xMax; }
            else if (axis == SurfaceAxis.Y) { min = yMin; max = yMax; }
            else { min = zMin; max = zMax; }
        }

        public void SetDomain(SurfaceAxis axis, double min, double max)
        {
            if (axis == SurfaceAxis.X) { xMin = min; xMax = max; }
            else if (axis == SurfaceAxis.Y) { yMin = min; yMax = max; }
            else { zMin = min; zMax = max; }
        }
    }
}
