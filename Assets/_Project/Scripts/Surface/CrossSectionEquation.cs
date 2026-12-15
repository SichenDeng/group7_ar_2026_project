using System.Globalization;
using System.Text;

namespace ARFunctionLab
{
    public static class CrossSectionEquation
    {
        public static string FormatSurface(ParsedFormula formula)
        {
            return formula == null ? "" : GraphCoordinates.Symbol(formula.DependentAxis)
                + " = " + RightHandSide(formula.Source).Trim();
        }

        public static string FormatCutLabel(CrossSectionAxis axis, double value)
        {
            char fixedVariable = GraphCoordinates.Symbol(
                CrossSectionSettings.ToSurfaceAxis(axis));
            return "Cut: " + fixedVariable + " = " + value.ToString("G6", CultureInfo.InvariantCulture);
        }

        public static string Format(ParsedFormula formula, CrossSectionAxis axis, double value)
        {
            if (formula == null) return "";
            string source = RightHandSide(formula.Source);
            char fixedVariable = GraphCoordinates.Symbol(
                CrossSectionSettings.ToSurfaceAxis(axis));
            char outputVariable = GraphCoordinates.Symbol(formula.DependentAxis);
            string number = value.ToString("G6", CultureInfo.InvariantCulture);
            string expression = Substitute(source, fixedVariable, number);
            return fixedVariable + " = " + number + "   →   "
                + outputVariable + " = " + expression.Trim();
        }

        private static string RightHandSide(string source)
        {
            if (string.IsNullOrWhiteSpace(source)) return "";
            int equals = source.IndexOf('=');
            return equals >= 0 ? source.Substring(equals + 1) : source;
        }

        private static string Substitute(string source, char variable, string value)
        {
            StringBuilder result = new StringBuilder(source.Length + 8);
            for (int i = 0; i < source.Length;)
            {
                int functionLength = FunctionLength(source, i);
                if (functionLength > 0)
                {
                    result.Append(source, i, functionLength);
                    i += functionLength;
                    continue;
                }

                if (source[i] == variable)
                {
                    result.Append(IsAlreadyGrouped(source, i) ? value : "(" + value + ")");
                    i++;
                    continue;
                }

                result.Append(source[i]);
                i++;
            }
            return result.ToString();
        }

        private static int FunctionLength(string source, int start)
        {
            if (start > 0 && char.IsLetter(source[start - 1])) return 0;
            int longest = 0;
            for (int i = 0; i < FunctionCatalog.Names.Length; i++)
            {
                string name = FunctionCatalog.Names[i];
                if (name.Length <= longest || start + name.Length > source.Length) continue;
                if (string.CompareOrdinal(source, start, name, 0, name.Length) != 0) continue;
                int after = start + name.Length;
                while (after < source.Length && char.IsWhiteSpace(source[after])) after++;
                if (after < source.Length && source[after] == '(') longest = name.Length;
            }
            return longest;
        }

        private static bool IsAlreadyGrouped(string source, int index)
        {
            int before = index - 1;
            while (before >= 0 && char.IsWhiteSpace(source[before])) before--;
            int after = index + 1;
            while (after < source.Length && char.IsWhiteSpace(source[after])) after++;
            return before >= 0 && source[before] == '(' && after < source.Length && source[after] == ')';
        }
    }
}
