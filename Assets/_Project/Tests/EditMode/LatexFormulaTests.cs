using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ARFunctionLab.Tests
{
    public class LatexFormulaTests
    {
        private const double Tolerance = 1e-9;

        [TestCase("x^{2}+1", 3.0, 0.5, 10.0)]
        [TestCase("z=x^{2}-y^{2}", 3.0, 2.0, 5.0)]
        [TestCase("f\\left(x,y\\right)=2xy", 3.0, 2.0, 12.0)]
        [TestCase("\\frac{x}{2}+\\frac{1}{y}", 4.0, 2.0, 2.5)]
        [TestCase("\\dfrac{x+y}{x-y}", 3.0, 1.0, 2.0)]
        [TestCase("\\sqrt{x^{2}+y^{2}}", 3.0, 4.0, 5.0)]
        [TestCase("\\sqrt[3]{x}", 8.0, 0.0, 2.0)]
        [TestCase("\\sin x", 1.5707963267948966, 0.0, 1.0)]
        [TestCase("\\sin\\left(x+y\\right)", 1.0, 0.5707963267948966, 1.0)]
        [TestCase("\\sin x\\cos y", 1.5707963267948966, 0.0, 1.0)]
        [TestCase("\\sin^{2}x+\\cos^{2}x", 0.7, 0.0, 1.0)]
        [TestCase("\\sin 2x", 0.7853981633974483, 0.0, 1.0)]
        [TestCase("\\ln x+\\log_{2}\\left(y\\right)", 2.718281828459045, 8.0, 4.0)]
        [TestCase("\\log x", 100.0, 0.0, 2.0)]
        [TestCase("e^{-x^{2}-y^{2}}", 0.0, 0.0, 1.0)]
        [TestCase("2e-1", 0.0, 0.0, 4.43656365691809)]
        [TestCase("\\mathrm{e}^{x}", 1.0, 0.0, 2.718281828459045)]
        [TestCase("\\left|x\\right|+|y|", -2.0, -3.0, 5.0)]
        [TestCase("2\\pi x", 0.5, 0.0, 3.141592653589793)]
        [TestCase("x\\cdot y\\times 2\\div 4", 3.0, 2.0, 3.0)]
        [TestCase("\\left(x+1\\right)\\left(y-1\\right)", 1.0, 3.0, 4.0)]
        [TestCase("x^{2}y^{3}", 2.0, 1.0, 4.0)]
        [TestCase("\\begin{aligned}z&=\\frac{1}{x^{2}+y^{2}}\\end{aligned}", 1.0, 1.0, 0.5)]
        [TestCase("\\begin{aligned}\\frac{1}{x^{2}+y^{2}}\\\\\\end{aligned}", 1.0, 1.0, 0.5)]
        [TestCase("\\begin{array}{c}x+y\\end{array}", 1.0, 2.0, 3.0)]
        public void ConvertedFormulaEvaluatesLikeTheLatex(string latex, double x, double y, double expected)
        {
            Assert.That(LatexFormula.TryConvert(latex, out string source, out string message), Is.True, message);
            Assert.That(new FormulaParser().TryParse(source, null, out ParsedFormula formula, out FormulaError error),
                Is.True, source + ": " + error?.Message);
            Assert.That(formula.TryEvaluate(x, y, null, out double value, out _), Is.True, source);
            Assert.That(value, Is.EqualTo(expected).Within(Tolerance), source);
        }

        [TestCase("\\frac{x}{2}+\\sqrt{y}", "x/2+sqrt(y)")]
        [TestCase("\\dfrac{x+y}{x-y}", "(x+y)/(x-y)")]
        [TestCase("y\\frac{1}{x}", "y(1/x)")]
        [TestCase("\\sin x\\cos y", "sin(x)cos(y)")]
        [TestCase("x\\sin x", "x*sin(x)")]
        [TestCase("\\log x", "log10(x)")]
        [TestCase("e^{-x^{2}}", "e^(-x^2)")]
        [TestCase("2e-1", "2*e-1")]
        [TestCase("2\\pi x", "2π*x")]
        [TestCase("\\sin^{2}x", "(sin(x))^2")]
        [TestCase("\\begin{aligned}z=\\frac{1}{x^{2}+y^{2}}\\end{aligned}", "z=1/(x^2+y^2)")]
        [TestCase("\\begin{aligned}z=\\sin x\\cdot\\\\\\cos y\\end{aligned}", "z=sin(x)*cos(y)")]
        [TestCase("\\begin{aligned}z=\\sin x\\\\\\times\\cos y\\end{aligned}", "z=sin(x)*cos(y)")]
        [TestCase("\\begin{aligned}&z=\\sin x*\\\\&\\cos y\\\\\\end{aligned}", "z=sin(x)*cos(y)")]
        public void PreviewTextHasNoRedundantBrackets(string latex, string expected)
        {
            Assert.That(LatexFormula.TryConvert(latex, out string source, out string message), Is.True, message);
            Assert.That(source, Is.EqualTo(expected));
        }

        [Test]
        public void ParameterNamesPassThrough()
        {
            Assert.That(LatexFormula.TryConvert("ax^{2}+b", out string source, out _), Is.True);
            Assert.That(new FormulaParser().TryParse(source, new[] { "a", "b" }, out ParsedFormula formula, out _), Is.True);
            Assert.That(formula.TryEvaluate(2, 0, new Dictionary<string, double> { { "a", 3 }, { "b", 1 } },
                out double value, out _), Is.True);
            Assert.That(value, Is.EqualTo(13).Within(Tolerance));
        }

        [TestCase("\\int x")]
        [TestCase("x_{1}")]
        [TestCase("\\frac{x}{2")]
        [TestCase("x\\\\y")]
        [TestCase("\\begin{aligned}z=x\\\\y\\end{aligned}")]
        [TestCase("\\sin")]
        [TestCase("")]
        public void UnsupportedNotationExplainsWhatWasRead(string latex)
        {
            Assert.That(LatexFormula.TryConvert(latex, out _, out string message), Is.False);
            Assert.That(message, Is.Not.Empty);
            if (latex != "") Assert.That(message, Does.StartWith("Read "));
        }
    }

    public class MyScriptRequestTests
    {
        [Test]
        public void SignatureMatchesMyScriptHmacSha512()
        {
            Assert.That(MyScriptMathRecognizer.Sign("{\"a\":1}", "app-key", "hmac-key"), Is.EqualTo(
                "05a06088046e7bf7ef1915637cecd5151de4abb00b52ab53cb163ac8c2e28d40" +
                "c16c687a7fb3486f704d8d94564289458bd2c418db071c281d525ced5e5b16df"));
        }

        [Test]
        public void RequestFlipsInkToScreenCoordinatesAndScalesSymbols()
        {
            // Two board strokes in metres, y up: a high bar and a low bar 0.1 m below it.
            var strokes = new List<List<Vector2>>
            {
                new List<Vector2> { new Vector2(0f, .1f), new Vector2(.1f, .1f) },
                new List<Vector2> { new Vector2(0f, 0f), new Vector2(.1f, 0f) }
            };
            string body = MyScriptMathRecognizer.BuildRequestBody(strokes);

            Assert.That(body, Does.Contain("\"contentType\":\"Math\""));
            Assert.That(body, Does.Contain("\"solver\":{\"enable\":false}"));
            // 0.1 m symbols become 60 px; a 20 px margin surrounds the ink.
            Assert.That(body, Does.Contain("\"width\":100,\"height\":100"));
            Assert.That(body, Does.Contain("{\"x\":[20,80],\"y\":[20,20]"));
            Assert.That(body, Does.Contain("{\"x\":[20,80],\"y\":[80,80]"));
        }

        [Test]
        public void EmptyInkBuildsNoRequest()
        {
            Assert.That(MyScriptMathRecognizer.BuildRequestBody(new List<List<Vector2>>()), Is.Null);
        }
    }
}
