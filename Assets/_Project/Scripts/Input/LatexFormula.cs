using System;
using System.Collections.Generic;
using System.Text;

namespace ARFunctionLab
{
    /// <summary>Converts the LaTeX returned by handwriting recognition into FormulaParser notation.</summary>
    public static class LatexFormula
    {
        private static readonly Dictionary<string, string> Functions = new Dictionary<string, string>
        {
            { "sin", "sin" }, { "cos", "cos" }, { "tan", "tan" },
            { "arcsin", "asin" }, { "arccos", "acos" }, { "arctan", "atan" },
            { "asin", "asin" }, { "acos", "acos" }, { "atan", "atan" },
            { "ln", "ln" }, { "log", "log" }, { "exp", "exp" }, { "abs", "abs" }, { "sqrt", "sqrt" }
        };

        private static readonly HashSet<string> Ignored = new HashSet<string>
        {
            "left", "right", "big", "Big", "bigg", "Bigg", ",", ";", ":", "!", " ", "quad", "qquad", "displaystyle"
        };

        private sealed class Reader
        {
            private readonly List<string> tokens;
            private int index;
            public string Error;

            public Reader(List<string> tokens) { this.tokens = tokens; }

            public bool AtEnd => index >= tokens.Count;
            public string Peek => index < tokens.Count ? tokens[index] : "";
            public string Next() => index < tokens.Count ? tokens[index++] : "";

            public void SkipIgnored()
            {
                while (!AtEnd && Peek.Length > 1 && Peek[0] == '\\' && Ignored.Contains(Peek.Substring(1)))
                {
                    string command = Next().Substring(1);
                    if ((command == "left" || command == "right") && Peek == ".") index++;
                }
            }

            public bool Fail(string message)
            {
                if (Error == null) Error = message;
                return false;
            }
        }

        public static bool TryConvert(string latex, out string source, out string message)
        {
            source = "";
            message = "";
            if (string.IsNullOrWhiteSpace(latex))
            {
                message = "Nothing was recognized.";
                return false;
            }
            var reader = new Reader(Tokenize(latex.Trim()));
            string text = Sequence(reader, "");
            if (reader.Error == null && !reader.AtEnd) reader.Fail("Unexpected " + reader.Peek + ".");
            if (reader.Error != null)
            {
                message = "Read " + latex.Trim() + ". " + reader.Error;
                return false;
            }
            source = text;
            return true;
        }

        private static List<string> Tokenize(string latex)
        {
            var tokens = new List<string>();
            for (int i = 0; i < latex.Length; i++)
            {
                char c = latex[i];
                if (char.IsWhiteSpace(c)) continue;
                if (c != '\\')
                {
                    tokens.Add(c.ToString());
                    continue;
                }
                int start = i + 1;
                if (start >= latex.Length) { tokens.Add("\\"); break; }
                if (!char.IsLetter(latex[start]))
                {
                    tokens.Add("\\" + latex[start]);
                    i = start;
                    continue;
                }
                int end = start;
                while (end < latex.Length && char.IsLetter(latex[end])) end++;
                tokens.Add("\\" + latex.Substring(start, end - start));
                i = end - 1;
            }
            return tokens;
        }

        /// <summary>Reads until the closing token; the closing token itself is consumed.</summary>
        private static string Sequence(Reader reader, string close)
        {
            var text = new StringBuilder();
            while (reader.Error == null)
            {
                reader.SkipIgnored();
                if (reader.AtEnd)
                {
                    if (close != "") reader.Fail("Missing " + close + ".");
                    break;
                }
                string token = reader.Peek;
                if (token == close) { reader.Next(); break; }
                if (token == "}" || token == ")" || token == "]")
                {
                    reader.Fail("Unbalanced " + token + ".");
                    break;
                }
                if ("+-*/=,".Contains(token) && token.Length == 1)
                {
                    text.Append(reader.Next());
                    continue;
                }
                if (token == "\\cdot" || token == "\\times" || token == "\\ast") { reader.Next(); text.Append('*'); continue; }
                if (token == "\\div") { reader.Next(); text.Append('/'); continue; }
                if (token == "^")
                {
                    reader.Next();
                    text.Append("^(").Append(Argument(reader)).Append(')');
                    continue;
                }
                text.Append(Primary(reader));
            }
            return text.ToString();
        }

        /// <summary>A brace group or a single symbol, as used by ^, \frac and \sqrt.</summary>
        private static string Argument(Reader reader)
        {
            reader.SkipIgnored();
            if (reader.Peek == "{")
            {
                reader.Next();
                return Sequence(reader, "}");
            }
            if (reader.AtEnd) { reader.Fail("Missing argument."); return ""; }
            return Primary(reader);
        }

        private static string Primary(Reader reader)
        {
            reader.SkipIgnored();
            string token = reader.Next();
            if (token.Length == 1)
            {
                char c = token[0];
                // Keep Euler's e apart from digits so that 2e-1 is not read as scientific notation.
                if (c == 'e') return "(e)";
                if (char.IsLetterOrDigit(c) || c == '.') return token;
                if (c == '{') return "(" + Sequence(reader, "}") + ")";
                if (c == '(') return "(" + Sequence(reader, ")") + ")";
                if (c == '[') return "(" + Sequence(reader, "]") + ")";
                if (c == '|') return "(abs(" + Sequence(reader, "|") + "))";
                reader.Fail("Unsupported symbol " + token + ".");
                return "";
            }
            if (token == "\\pi") return "(pi)";
            if (token == "\\frac" || token == "\\dfrac" || token == "\\tfrac")
            {
                string top = Argument(reader);
                string bottom = Argument(reader);
                return "((" + top + ")/(" + bottom + "))";
            }
            if (token == "\\sqrt")
            {
                reader.SkipIgnored();
                if (reader.Peek == "[")
                {
                    reader.Next();
                    string degree = Sequence(reader, "]");
                    return "(root(" + degree + "," + Argument(reader) + "))";
                }
                return "(sqrt(" + Argument(reader) + "))";
            }
            if (token == "\\lvert") return "(abs(" + Sequence(reader, "\\rvert") + "))";
            if (token == "\\vert") return "(abs(" + Sequence(reader, "\\vert") + "))";
            string name = token.Substring(1);
            if (name == "mathrm" || name == "operatorname" || name == "text" || name == "mathit")
            {
                reader.SkipIgnored();
                if (reader.Next() != "{") { reader.Fail("Expected { after " + token + "."); return ""; }
                var word = new StringBuilder();
                while (!reader.AtEnd && reader.Peek != "}") word.Append(reader.Next());
                if (reader.Next() != "}") { reader.Fail("Missing }."); return ""; }
                if (Functions.ContainsKey(word.ToString())) return Function(reader, word.ToString());
                if (word.ToString() == "e") return "(e)";
                return word.Length == 1 ? word.ToString() : "(" + word + ")";
            }
            if (Functions.ContainsKey(name)) return Function(reader, name);
            reader.Fail("Unsupported notation " + token + ".");
            return "";
        }

        private static string Function(Reader reader, string latexName)
        {
            string name = Functions[latexName];
            string power = null;
            string logBase = null;
            for (int i = 0; i < 2; i++)
            {
                reader.SkipIgnored();
                if (reader.Peek == "^" && power == null) { reader.Next(); power = Argument(reader); }
                else if (reader.Peek == "_" && name == "log" && logBase == null) { reader.Next(); logBase = Argument(reader); }
            }

            string argument = FunctionArgument(reader);
            if (reader.Error != null) return "";
            string call;
            if (name == "log") call = logBase == null ? "log10(" + argument + ")" : "log(" + logBase + "," + argument + ")";
            else call = name + "(" + argument + ")";
            return power == null ? "(" + call + ")" : "((" + call + ")^(" + power + "))";
        }

        /// <summary>Parenthesized argument, or the implicit product that follows \sin x y.</summary>
        private static string FunctionArgument(Reader reader)
        {
            reader.SkipIgnored();
            if (reader.Peek == "(" || reader.Peek == "[" || reader.Peek == "{")
            {
                string open = reader.Next();
                return Sequence(reader, open == "(" ? ")" : open == "[" ? "]" : "}");
            }

            var text = new StringBuilder();
            while (reader.Error == null)
            {
                reader.SkipIgnored();
                string token = reader.Peek;
                if (reader.AtEnd || token == "}" || token == ")" || token == "]" || token == "|" ||
                    (token.Length == 1 && "+-*/=,".Contains(token)) ||
                    token == "\\cdot" || token == "\\times" || token == "\\div" ||
                    (token.Length > 1 && Functions.ContainsKey(token.Substring(1)) && text.Length > 0))
                    break;
                if (token == "^")
                {
                    reader.Next();
                    text.Append("^(").Append(Argument(reader)).Append(')');
                    continue;
                }
                text.Append(Primary(reader));
            }
            if (text.Length == 0) reader.Fail("A function is missing its argument.");
            return text.ToString();
        }
    }
}
