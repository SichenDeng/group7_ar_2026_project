using System;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace ARFunctionLab
{
    public class GraphDisplay : MonoBehaviour
    {
        public Material lineMaterial;
        public Bounds LocalBounds { get; private set; }
        private Transform graphics;
        private float span;
        private readonly LineWidths widths = new LineWidths();
        private static readonly Color XColor = new Color(0.95f, 0.4f, 0.4f);
        private static readonly Color YColor = new Color(0.25f, 0.8f, 0.5f);
        private static readonly Color ZColor = new Color(0.4f, 0.65f, 1);
        private static readonly Color TickColor = new Color(0.64f, 0.7f, 0.8f);

        public static double TickStep(double length)
        {
            double magnitude = Math.Pow(10, Math.Floor(Math.Log10(length / 8)));
            double normalized = length / 8 / magnitude;
            return (normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 5 ? 5 : 10) * magnitude;
        }

        public void Build(SurfaceSettings settings, ParsedFormula formula, Bounds surface)
        {
            if (graphics != null)
            {
                graphics.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(graphics.gameObject);
                else DestroyImmediate(graphics.gameObject);
            }
            widths.Clear();
            graphics = new GameObject("Coordinate grid").transform;
            graphics.SetParent(transform, false);
            SurfaceAxis firstAxis;
            SurfaceAxis secondAxis;
            GraphCoordinates.IndependentAxes(formula.DependentAxis, out firstAxis, out secondAxis);
            double firstMin;
            double firstMax;
            double secondMin;
            double secondMax;
            settings.GetDomain(firstAxis, out firstMin, out firstMax);
            settings.GetDomain(secondAxis, out secondMin, out secondMax);
            Vector3 surfaceMin = GraphCoordinates.ToMath(surface.min);
            Vector3 surfaceMax = GraphCoordinates.ToMath(surface.max);
            double outputMin = Math.Min(0, GraphCoordinates.Coordinate(surfaceMin, formula.DependentAxis));
            double outputMax = Math.Max(0, GraphCoordinates.Coordinate(surfaceMax, formula.DependentAxis));
            span = Mathf.Max(
                0.1f,
                Mathf.Max(
                    (float)(firstMax - firstMin),
                    Mathf.Max((float)(secondMax - secondMin), (float)(outputMax - outputMin))));
            outputMin -= span * 0.04f;
            outputMax += span * 0.08f;
            Color grid = new Color(0.35f, 0.45f, 0.6f, 0.35f);
            ForTicks(firstMin, firstMax, value =>
            {
                AddLine(
                    "Grid " + GraphCoordinates.Symbol(firstAxis),
                    Point(firstAxis, value, secondAxis, secondMin, formula.DependentAxis, 0),
                    Point(firstAxis, value, secondAxis, secondMax, formula.DependentAxis, 0),
                    grid,
                    span * 0.0008f);
                if (IsLabelTick(value, firstMax - firstMin))
                    AddLabel(
                        Number(value),
                        Point(firstAxis, value, secondAxis, secondMin - span * 0.055f,
                            formula.DependentAxis, 0),
                        TickColor,
                        false);
            });
            ForTicks(secondMin, secondMax, value =>
            {
                AddLine(
                    "Grid " + GraphCoordinates.Symbol(secondAxis),
                    Point(firstAxis, firstMin, secondAxis, value, formula.DependentAxis, 0),
                    Point(firstAxis, firstMax, secondAxis, value, formula.DependentAxis, 0),
                    grid,
                    span * 0.0008f);
                if (IsLabelTick(value, secondMax - secondMin)
                    && Math.Abs(value - secondMin) > span * 1e-6)
                    AddLabel(
                        Number(value),
                        Point(firstAxis, firstMin - span * 0.055f, secondAxis, value,
                            formula.DependentAxis, 0),
                        TickColor,
                        false);
            });

            Vector3 mathMin = Vector3.zero;
            Vector3 mathMax = Vector3.zero;
            Set(ref mathMin, firstAxis, (float)firstMin);
            Set(ref mathMax, firstAxis, (float)firstMax);
            Set(ref mathMin, secondAxis, (float)secondMin);
            Set(ref mathMax, secondAxis, (float)secondMax);
            Set(ref mathMin, formula.DependentAxis, (float)outputMin);
            Set(ref mathMax, formula.DependentAxis, (float)outputMax);
            AddCoordinateAxis(SurfaceAxis.X, mathMin, mathMax, XColor);
            AddCoordinateAxis(SurfaceAxis.Y, mathMin, mathMax, YColor);
            AddCoordinateAxis(SurfaceAxis.Z, mathMin, mathMax, ZColor);

            Bounds bounds = new Bounds();
            bounds.SetMinMax(
                GraphCoordinates.ToUnity(mathMin.x, mathMin.y, mathMin.z),
                GraphCoordinates.ToUnity(mathMax.x, mathMax.y, mathMax.z));
            bounds.Expand(span * 0.22f);
            LocalBounds = bounds;
        }

        private void AddCoordinateAxis(
            SurfaceAxis axis, Vector3 minimum, Vector3 maximum, Color color)
        {
            SurfaceAxis otherA;
            SurfaceAxis otherB;
            OtherAxes(axis, out otherA, out otherB);
            double otherAMin = GraphCoordinates.Coordinate(minimum, otherA);
            double otherAMax = GraphCoordinates.Coordinate(maximum, otherA);
            double otherBMin = GraphCoordinates.Coordinate(minimum, otherB);
            double otherBMax = GraphCoordinates.Coordinate(maximum, otherB);
            if (otherAMin > 0 || otherAMax < 0 || otherBMin > 0 || otherBMax < 0) return;

            double min = GraphCoordinates.Coordinate(minimum, axis);
            double max = GraphCoordinates.Coordinate(maximum, axis);
            AddLine(
                char.ToUpperInvariant(GraphCoordinates.Symbol(axis)) + " axis",
                Point(axis, min, otherA, 0, otherB, 0),
                Point(axis, max, otherA, 0, otherB, 0),
                color,
                span * 0.003f);
            AddLabel(
                GraphCoordinates.Symbol(axis).ToString(),
                Point(axis, max + span * 0.05f, otherA, 0, otherB, 0),
                color,
                true);
        }

        private static void OtherAxes(
            SurfaceAxis axis, out SurfaceAxis first, out SurfaceAxis second)
        {
            if (axis == SurfaceAxis.X) { first = SurfaceAxis.Y; second = SurfaceAxis.Z; }
            else if (axis == SurfaceAxis.Y) { first = SurfaceAxis.X; second = SurfaceAxis.Z; }
            else { first = SurfaceAxis.X; second = SurfaceAxis.Y; }
        }

        private static Vector3 Point(
            SurfaceAxis firstAxis,
            double first,
            SurfaceAxis secondAxis,
            double second,
            SurfaceAxis thirdAxis,
            double third)
        {
            double x = 0;
            double y = 0;
            double z = 0;
            GraphCoordinates.SetCoordinate(ref x, ref y, ref z, firstAxis, first);
            GraphCoordinates.SetCoordinate(ref x, ref y, ref z, secondAxis, second);
            GraphCoordinates.SetCoordinate(ref x, ref y, ref z, thirdAxis, third);
            return GraphCoordinates.ToUnity(x, y, z);
        }

        private static void Set(ref Vector3 point, SurfaceAxis axis, float value)
        {
            if (axis == SurfaceAxis.X) point.x = value;
            else if (axis == SurfaceAxis.Y) point.y = value;
            else point.z = value;
        }

        private static string Number(double value)
        {
            if (Math.Abs(value) < 1e-12) value = 0;
            return value.ToString("G5", CultureInfo.InvariantCulture);
        }

        private bool IsLabelTick(double value, double axisLength)
        {
            double step = TickStep(Math.Max(axisLength, span * 0.5));
            return Math.Abs(value / step - Math.Round(value / step)) < 1e-5;
        }

        private static void ForTicks(double min, double max, Action<double> draw)
        {
            double step = TickStep(max - min);
            double start = Math.Ceiling(min / step) * step;
            for (int i = 0; i < 32; i++)
            {
                double value = start + i * step;
                if (value > max + step * 1e-6) break;
                draw(value);
            }
        }

        private void AddLine(string label, Vector3 a, Vector3 b, Color color, float width)
        {
            GameObject item = new GameObject(label);
            item.transform.SetParent(graphics, false);
            LineRenderer line = item.AddComponent<LineRenderer>();
            line.sharedMaterial = lineMaterial;
            line.useWorldSpace = false;
            line.positionCount = 2;
            line.SetPosition(0, a);
            line.SetPosition(1, b);
            widths.Add(line, width);
            line.startColor = color;
            line.endColor = color;
        }

        private void LateUpdate()
        {
            widths.Apply(transform.lossyScale.x);
        }

        private void AddLabel(string text, Vector3 position, Color color, bool axis)
        {
            GameObject item = new GameObject("Coordinate " + text);
            item.transform.SetParent(graphics, false);
            item.transform.localPosition = position;
            TextMeshPro label = item.AddComponent<TextMeshPro>();
            label.font = UIFactory.Font;
            label.fontSize = span * (axis ? 0.48f : 0.28f);
            label.text = text;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.overflowMode = TextOverflowModes.Overflow;
            label.rectTransform.sizeDelta = new Vector2(span * 0.15f, span * 0.08f);
            item.AddComponent<FaceCamera>();
        }
    }
}
