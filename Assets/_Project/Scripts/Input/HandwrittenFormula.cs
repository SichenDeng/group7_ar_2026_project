using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ARFunctionLab
{
    /// <summary>Template recognition for single-line handwritten polynomial notation.</summary>
    public sealed class HandwrittenFormula
    {
        private const int SamplesPerStroke = 20;
        public const int MaxStrokes = 96;
        private const float MaxError = 0.23f;

        private sealed class Glyph
        {
            public char Symbol;
            public Rect Bounds;
            public Vector2[][] Strokes;
            public float Aspect => (Bounds.width + 0.08f * Size) / (Bounds.height + 0.08f * Size);
            private float Size => Mathf.Max(Bounds.width, Bounds.height);
        }

        private struct StrokePair
        {
            public int First;
            public int Second;
            public Glyph Glyph;
            public float Error;
        }

        private static readonly Glyph[] Templates =
        {
            Template('x', "0,4 4,0|0,0 4,4"),
            Template('x', "0,4 2,2 4,0|4,4 2,2 0,0"),
            Template('y', "0,4 1,2 2,1|4,4 2,1 1,-1"),
            Template('y', "0,4 1,1 2,0|4,4 2,0 1,-2"),
            Template('y', "0,4 1,2 2,2 4,4 3,1 2,-1 0,-2"),
            Template('z', "0,4 4,4 0,0 4,0"),
            Template('z', "0,3.5 2,4 4,4 3,3 1,1 0,0 2,0 4,.5"),
            Template('=', "0,2 4,2|0,0 4,0"),
            Template('+', "0,2 4,2|2,0 2,4"),
            Template('-', "0,0 4,0"),
            Template('/', "0,0 3,5"),
            Template('^', "0,0 2,3 4,0"),
            Template('(', "2,5 1,4 0,2.5 1,1 2,0"),
            Template(')', "0,5 1,4 2,2.5 1,1 0,0"),
            Template('0', "2,5 1,5 0,4 0,1 1,0 3,0 4,1 4,4 3,5 2,5"),
            Template('1', "0,4 2,5 2,0"),
            Template('1', "0,5 0,0"),
            Template('1', "0,4 2,5 2,0|0,0 4,0"),
            Template('2', "0,4 1,5 3,5 4,4 3,3 0,0 4,0"),
            Template('3', "0,5 3,5 4,4 3,3 2,2.5 3,2.5 4,1.5 4,0.5 3,0 0,0"),
            Template('4', "0,5 0,2 4,2|3,5 3,0"),
            Template('4', "2,5 0,2 4,2|3,5 3,0"),
            Template('5', "4,5 0,5 0,2.5 2,3 4,2 4,1 3,0 0,0"),
            Template('6', "4,5 2,5 1,4 0,2 0,1 1,0 3,0 4,1 4,2 3,3 1,3 0,2"),
            Template('7', "0,5 4,5 1,0"),
            Template('8', "2,5 1,5 0,4 1,3 3,2 4,1 3,0 1,0 0,1 1,2 3,3 4,4 3,5 2,5"),
            Template('9', "4,3 3,5 1,5 0,4 0,3 1,2 3,2 4,3 4,1 3,0 1,0")
        };

        public bool TryRecognize(IReadOnlyList<List<Vector2>> strokes, out string expression, out string message)
        {
            expression = "";
            if (strokes.Count == 0 || strokes.Count > MaxStrokes)
            {
                message = strokes.Count == 0 ? "Write an equation first." : "Too many strokes. Try a shorter equation.";
                return false;
            }

            Rect[] bounds = new Rect[strokes.Count];
            var heights = new List<float>();
            for (int i = 0; i < strokes.Count; i++)
            {
                if (strokes[i].Count == 0)
                {
                    message = "The ink contains an empty stroke.";
                    return false;
                }
                bounds[i] = Bounds(new[] { strokes[i] });
                if (bounds[i].height >= bounds[i].width * 0.45f && bounds[i].height > 0f)
                    heights.Add(bounds[i].height);
            }
            heights.Sort();
            float normalHeight = heights.Count == 0 ? 0f : heights[heights.Count / 2];

            var glyphs = new List<Glyph>();
            var pairs = new List<StrokePair>();
            for (int i = 0; i < strokes.Count; i++)
            {
                for (int j = i + 1; j < strokes.Count; j++)
                {
                    if (!OverlapsColumn(bounds[i], bounds[j])) continue;
                    Glyph pair = Sample(new[] { strokes[i], strokes[j] });
                    float error = Match(pair);
                    if (error >= 0.17f) continue;
                    if (pair.Symbol == '=' && !LooksLikeEquals(bounds[i], bounds[j])) continue;
                    pairs.Add(new StrokePair { First = i, Second = j, Glyph = pair,
                        Error = error + Mathf.Min(.024f, (j - i - 1) * .003f) });
                }
            }

            pairs.Sort((a, b) => a.Error.CompareTo(b.Error));
            var used = new bool[strokes.Count];
            foreach (StrokePair pair in pairs)
            {
                if (used[pair.First] || used[pair.Second]) continue;
                glyphs.Add(pair.Glyph);
                used[pair.First] = used[pair.Second] = true;
            }

            for (int i = 0; i < strokes.Count; i++)
            {
                if (used[i]) continue;
                Glyph glyph = Sample(new[] { strokes[i] });
                float singleError = Match(glyph);
                if (normalHeight > 0f && Mathf.Max(glyph.Bounds.width, glyph.Bounds.height) < normalHeight * 0.15f)
                    glyph.Symbol = '.';
                else if (singleError > MaxError)
                {
                    message = "Couldn't read symbol " + (glyphs.Count + 1) + ". Try writing it larger or more clearly.";
                    return false;
                }
                glyphs.Add(glyph);
            }

            glyphs.Sort((a, b) => a.Bounds.center.x.CompareTo(b.Bounds.center.x));
            var text = new StringBuilder();
            Glyph basis = null;
            bool exponent = false;
            foreach (Glyph glyph in glyphs)
            {
                Rect area = glyph.Bounds;
                bool raised = char.IsDigit(glyph.Symbol) && basis != null &&
                    area.height < basis.Bounds.height * 0.86f &&
                    area.yMin > basis.Bounds.yMin + basis.Bounds.height * 0.36f &&
                    area.xMin < basis.Bounds.xMax + basis.Bounds.height * 0.75f;
                if (exponent && char.IsDigit(glyph.Symbol) &&
                    area.yMin > basis.Bounds.yMin + basis.Bounds.height * 0.36f &&
                    area.height < basis.Bounds.height * 0.86f)
                    raised = true;
                if (raised && !exponent) text.Append('^');
                text.Append(glyph.Symbol);
                exponent = raised;
                if (!raised)
                    basis = char.IsDigit(glyph.Symbol) || glyph.Symbol == 'x' ||
                        glyph.Symbol == 'y' || glyph.Symbol == ')' ? glyph : null;
            }

            expression = text.ToString();
            message = "";
            return true;
        }

        private static bool LooksLikeEquals(Rect a, Rect b)
        {
            float width = Mathf.Max(a.width, b.width);
            float gap = Mathf.Abs(a.center.y - b.center.y);
            return a.height < a.width * .35f && b.height < b.width * .35f &&
                Mathf.Min(a.width, b.width) > width * .58f &&
                gap > width * .1f && gap < width * .8f;
        }

        private static bool OverlapsColumn(Rect a, Rect b)
        {
            float scale = Mathf.Max(Mathf.Max(a.width, a.height), Mathf.Max(b.width, b.height));
            return scale > 0f &&
                Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) >= -scale * 0.08f &&
                Mathf.Abs(a.center.x - b.center.x) <= scale * 0.35f &&
                Mathf.Abs(a.center.y - b.center.y) <= scale * 0.78f;
        }

        private static float Match(Glyph glyph)
        {
            if (glyph.Aspect <= 0f || float.IsNaN(glyph.Aspect)) return float.PositiveInfinity;

            float best = float.PositiveInfinity;
            foreach (Glyph template in Templates)
            {
                if (glyph.Strokes.Length != template.Strokes.Length) continue;
                float distance = StrokeError(glyph.Strokes[0], template.Strokes[0]);
                if (glyph.Strokes.Length == 2)
                    distance = Mathf.Min(distance + StrokeError(glyph.Strokes[1], template.Strokes[1]),
                        StrokeError(glyph.Strokes[0], template.Strokes[1]) +
                        StrokeError(glyph.Strokes[1], template.Strokes[0])) * 0.5f;
                distance += Mathf.Abs(Mathf.Log(glyph.Aspect / template.Aspect)) * 0.057f;
                if (distance >= best) continue;
                best = distance;
                glyph.Symbol = template.Symbol;
            }
            return best;
        }

        private static float StrokeError(Vector2[] input, Vector2[] template)
        {
            float same = 0f, reversed = 0f;
            for (int i = 0; i < SamplesPerStroke; i++)
            {
                same += (input[i] - template[i]).sqrMagnitude;
                reversed += (input[i] - template[SamplesPerStroke - 1 - i]).sqrMagnitude;
            }
            return Mathf.Sqrt(Mathf.Min(same, reversed) / SamplesPerStroke);
        }

        private static Glyph Template(char symbol, string path)
        {
            var strokes = new List<List<Vector2>>();
            foreach (string stroke in path.Split('|'))
            {
                var points = new List<Vector2>();
                foreach (string point in stroke.Split(' '))
                {
                    string[] xy = point.Split(',');
                    points.Add(new Vector2(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture),
                        float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture)));
                }
                strokes.Add(points);
            }
            Glyph glyph = Sample(strokes);
            glyph.Symbol = symbol;
            return glyph;
        }

        private static Rect Bounds(IReadOnlyList<List<Vector2>> strokes)
        {
            Vector2 min = strokes[0][0], max = min;
            foreach (List<Vector2> stroke in strokes)
                foreach (Vector2 point in stroke)
                {
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Glyph Sample(IReadOnlyList<List<Vector2>> strokes)
        {
            Rect bounds = Bounds(strokes);
            float size = Mathf.Max(bounds.width, bounds.height);
            var glyph = new Glyph { Bounds = bounds, Strokes = new Vector2[strokes.Count][] };
            for (int i = 0; i < strokes.Count; i++)
            {
                List<Vector2> stroke = strokes[i];
                var lengths = new float[stroke.Count];
                for (int j = 1; j < stroke.Count; j++)
                    lengths[j] = lengths[j - 1] + Vector2.Distance(stroke[j - 1], stroke[j]);

                var samples = new Vector2[SamplesPerStroke];
                int end = 1;
                for (int j = 0; j < samples.Length; j++)
                {
                    float target = lengths[lengths.Length - 1] * j / (SamplesPerStroke - 1);
                    while (end + 1 < stroke.Count && lengths[end] < target) end++;
                    Vector2 point = stroke[0];
                    if (stroke.Count > 1)
                        point = Vector2.Lerp(stroke[end - 1], stroke[end],
                            Mathf.InverseLerp(lengths[end - 1], lengths[end], target));
                    samples[j] = size > 0f ? (point - bounds.center) / size : Vector2.zero;
                }
                glyph.Strokes[i] = samples;
            }
            return glyph;
        }
    }
}
