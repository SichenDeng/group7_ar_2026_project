using NUnit.Framework;

namespace ARFunctionLab.Tests
{
    public class CrossSectionEquationTests
    {
        [Test]
        public void FixedXIsSubstitutedIntoTheDisplayedEquation()
        {
            ParsedFormula formula = Parse("x^2+y^2");

            string equation = CrossSectionEquation.Format(formula, CrossSectionAxis.X, 2);

            Assert.That(equation, Is.EqualTo("x = 2   →   z = (2)^2+y^2"));
        }

        [TestCase("x+y", "z = x+y")]
        [TestCase("z = x^2+y^2", "z = x^2+y^2")]
        [TestCase("f(x,y) = sin(x)", "z = sin(x)")]
        [TestCase("y = x^2+z^2", "y = x^2+z^2")]
        [TestCase("x = sin(y)+z", "x = sin(y)+z")]
        public void SurfaceEquationUsesOnlyTheExpression(string source, string expected)
        {
            ParsedFormula formula = Parse(source);

            Assert.That(CrossSectionEquation.FormatSurface(formula), Is.EqualTo(expected));
        }

        [TestCase(CrossSectionAxis.X, 2, "Cut: x = 2")]
        [TestCase(CrossSectionAxis.Y, -1.5, "Cut: y = -1.5")]
        [TestCase(CrossSectionAxis.Z, 0.25, "Cut: z = 0.25")]
        public void GraphCardUsesACompactCutLabel(CrossSectionAxis axis, double value, string expected)
        {
            Assert.That(CrossSectionEquation.FormatCutLabel(axis, value), Is.EqualTo(expected));
        }

        [Test]
        public void NegativeFixedYIsGroupedBeforeExponentiation()
        {
            ParsedFormula formula = Parse("z = x^2 + y^2");

            string equation = CrossSectionEquation.Format(formula, CrossSectionAxis.Y, -1.5);

            Assert.That(equation, Is.EqualTo("y = -1.5   →   z = x^2 + (-1.5)^2"));
        }

        [Test]
        public void FunctionNamesAreNotChangedDuringSubstitution()
        {
            ParsedFormula formula = Parse("f(x,y) = exp(x)+sin(y)");

            string equation = CrossSectionEquation.Format(formula, CrossSectionAxis.X, 1);

            Assert.That(equation, Is.EqualTo("x = 1   →   z = exp(1)+sin(y)"));
        }

        [Test]
        public void ImplicitMultiplicationStaysUnambiguous()
        {
            ParsedFormula formula = Parse("2x+y");

            string equation = CrossSectionEquation.Format(formula, CrossSectionAxis.X, 3);

            Assert.That(equation, Is.EqualTo("x = 3   →   z = 2(3)+y"));
        }

        [Test]
        public void SidewaysSurfaceDisplaysItsActualOutputAxis()
        {
            ParsedFormula formula = Parse("y = x^2+z^2");

            string equation = CrossSectionEquation.Format(formula, CrossSectionAxis.Z, -2);

            Assert.That(equation, Is.EqualTo("z = -2   →   y = x^2+(-2)^2"));
        }

        private static ParsedFormula Parse(string source)
        {
            FormulaParser parser = new FormulaParser();
            bool success = parser.TryParse(source, null, out ParsedFormula formula, out FormulaError error);
            Assert.That(success, Is.True, error == null ? "Formula did not parse." : error.Message);
            return formula;
        }
    }
}
