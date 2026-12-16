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
            List<string> tokens = RemoveLayout(Tokenize(latex.Trim()));
            if (tokens.Contains("\\\\"))
            {
                message = "Read " + latex.Trim() + ". Write the equation on one line.";
                return false;
            }
            var reader = new Reader(tokens);
            string text = Strip(Sequence(reader, ""));
            if (reader.Error == null && !reader.AtEnd) reader.Fail("Unexpected " + reader.Peek + ".");
            if (reader.Error != null)
            {
                message = "Read " + latex.Trim() + ". " + reader.Error;
                return false;
            }
            source = text;
            return true;
        }

        /// <summary>A brace group as an operand: brackets only if it holds more than one symbol.</summary>
        private static string Group(string inner) => Wrap(inner);

        private static string Strip(string text) =>
            text.Length > 0 && text[0] == CompoundMark ? text.Substring(1) : text;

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

        /// <summary>
        /// Drops layout that recognition adds around a formula, such as
        /// \begin{aligned} ... \end{aligned}, alignment marks and line breaks (\\), so a
        /// tall fraction that was read as an aligned block still becomes one equation.
        /// </summary>
        private static List<string> RemoveLayout(List<string> tokens)
        {
            var kept = new List<string>(tokens.Count);
            bool lineBreak = false;
            for (int i = 0; i < tokens.Count; i++)
            {
                string token = tokens[i];
                if (token == "\\begin" || token == "\\end")
                {
                    i = SkipGroup(tokens, i + 1);
                    // array and similar environments carry a column spec: \begin{array}{cc}.
                    if (token == "\\begin" && i + 1 < tokens.Count && tokens[i + 1] == "{"
                        && IsColumnSpec(tokens, i + 1)) i = SkipGroup(tokens, i + 1);
                    continue;
                }
                if (token == "&") continue;
                if (token == "\\\\" || token == "\\newline")
                {
                    // A break before or after the formula is harmless; one inside it is kept
                    // so the caller can ask for a single line.
                    lineBreak = kept.Count > 0;
                    continue;
                }
                // Handwriting that drifts down after an operator is read as a second row:
                // z=\sin x\cdot \\ \cos y. An operator on either side of the break joins the rows.
                if (lineBreak && !IsOperator(kept[kept.Count - 1]) && !IsOperator(token)) kept.Add("\\\\");
                lineBreak = false;
                kept.Add(token);
            }
            return kept;
        }

        private static bool IsOperator(string token) =>
            (token.Length == 1 && "+-*/=".Contains(token)) ||
            token == "\\cdot" || token == "\\times" || token == "\\ast" || token == "\\div";

        /// <summary>Returns the index of the closing brace of the group that opens at start.</summary>
        private static int SkipGroup(List<string> tokens, int start)
        {
            if (start >= tokens.Count || tokens[start] != "{") return start - 1;
            int depth = 0;
            for (int i = start; i < tokens.Count; i++)
            {
                if (tokens[i] == "{") depth++;
                else if (tokens[i] == "}" && --depth == 0) return i;
            }
            return tokens.Count - 1;
        }

        private static bool IsColumnSpec(List<string> tokens, int start)
        {
            int end = SkipGroup(tokens, start);
            if (end <= start + 1) return false;
            for (int i = start + 1; i < end; i++)
                if (tokens[i] != "l" && tokens[i] != "c" && tokens[i] != "r" && tokens[i] != "|") return false;
            return true;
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
                    text.Append('^').Append(Wrap(Argument(reader)));
                    continue;
                }
                Append(text, Primary(reader));
            }
            return text.ToString();
        }

        /// <summary>A fraction result, which needs brackets unless it starts a term.</summary>
        private const char CompoundMark = '\u0001';

        /// <summary>
        /// Joins a converted piece so the parser reads it as intended: letters of a function name or
        /// π must not merge with a preceding variable, e must not follow a digit as an exponent,
        /// and a fraction keeps brackets unless it starts a term.
        /// </summary>
        private static void Append(StringBuilder text, string piece)
        {
            if (piece.Length == 0) return;
            char last = text.Length > 0 ? text[text.Length - 1] : '\0';
            if (piece[0] == CompoundMark)
            {
                piece = piece.Substring(1);
                bool startsTerm = last == '\0' || "+-*=(,".IndexOf(last) >= 0;
                text.Append(startsTerm ? piece : "(" + piece + ")");
                return;
            }
            if (char.IsLetter(last) && char.IsLetter(piece[0]) && (piece.Length > 1 || piece == "π" || last == 'π'))
                text.Append('*');
            else if (char.IsDigit(last) && piece == "e")
                text.Append('*');
            text.Append(piece);
        }

        /// <summary>Brackets an operand unless it is a single number, letter or π.</summary>
        private static string Wrap(string operand)
        {
            if (operand.Length > 0 && operand[0] == CompoundMark) operand = operand.Substring(1);
            bool number = operand.Length > 0;
            foreach (char c in operand) number &= char.IsDigit(c) || c == '.';
            if (number || (operand.Length == 1 && char.IsLetter(operand[0]))) return operand;
            return "(" + operand + ")";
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
                if (char.IsLetterOrDigit(c) || c == '.') return token;
                if (c == '{') return Group(Sequence(reader, "}"));
                if (c == '(') return "(" + Sequence(reader, ")") + ")";
                if (c == '[') return "(" + Sequence(reader, "]") + ")";
                if (c == '|') return "abs(" + Sequence(reader, "|") + ")";
                reader.Fail("Unsupported symbol " + token + ".");
                return "";
            }
            if (token == "\\pi") return "π";
            if (token == "\\frac" || token == "\\dfrac" || token == "\\tfrac")
            {
                string top = Argument(reader);
                string bottom = Argument(reader);
                return CompoundMark + Wrap(top) + "/" + Wrap(bottom);
            }
            if (token == "\\sqrt")
            {
                reader.SkipIgnored();
                if (reader.Peek == "[")
                {
                    reader.Next();
                    string degree = Sequence(reader, "]");
                    return "root(" + degree + "," + Strip(Argument(reader)) + ")";
                }
                return "sqrt(" + Strip(Argument(reader)) + ")";
            }
            if (token == "\\lvert") return "abs(" + Sequence(reader, "\\rvert") + ")";
            if (token == "\\vert") return "abs(" + Sequence(reader, "\\vert") + ")";
            string name = token.Substring(1);
            if (name == "mathrm" || name == "operatorname" || name == "text" || name == "mathit")
            {
                reader.SkipIgnored();
                if (reader.Next() != "{") { reader.Fail("Expected { after " + token + "."); return ""; }
                var word = new StringBuilder();
                while (!reader.AtEnd && reader.Peek != "}") word.Append(reader.Next());
                if (reader.Next() != "}") { reader.Fail("Missing }."); return ""; }
                if (Functions.ContainsKey(word.ToString())) return Function(reader, word.ToString());
                return word.ToString();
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
                else if (reader.Peek == "_" && name == "log" && logBase == null) { reader.Next(); logBase = Strip(Argument(reader)); }
            }

            string argument = FunctionArgument(reader);
            if (reader.Error != null) return "";
            string call;
            if (name == "log") call = logBase == null ? "log10(" + argument + ")" : "log(" + logBase + "," + argument + ")";
            else call = name + "(" + argument + ")";
            return power == null ? call : "(" + call + ")^" + Wrap(power);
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
                    text.Append('^').Append(Wrap(Argument(reader)));
                    continue;
                }
                Append(text, Primary(reader));
            }
            if (text.Length == 0) reader.Fail("A function is missing its argument.");
            return text.ToString();
        }
    }
}
