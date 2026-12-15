using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARFunctionLab
{
    public class SurfaceResult
    {
        public Mesh Mesh;
        public int TotalSamples;
        public int UndefinedSamples;
        public int ExcludedSamples;
        public int DiscontinuityTriangles;
        public int Triangles;
        public double Milliseconds;
    }

    public class SurfaceGenerator
    {
        public bool TryGenerate(ParsedFormula formula, SurfaceSettings settings, IDictionary<string, double> parameters, out SurfaceResult result, out string message)
        {
            result = null;
            if (!settings.Validate(out message)) return false;
            if (formula == null) { message = "Generate a valid formula first."; return false; }
            if (!formula.ValidateParameters(parameters, out message)) return false;
            System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
            int size = settings.cells + 1;
            int count = size * size;
            Vector3[] samples = new Vector3[count];
            bool[] defined = new bool[count];
            bool[] valid = new bool[count];
            double[] outputs = new double[count];
            int[] vertexMap = new int[count];
            int undefined = 0;
            int excluded = 0;
            int discontinuities = 0;
            SurfaceAxis firstAxis;
            SurfaceAxis secondAxis;
            GraphCoordinates.IndependentAxes(formula.DependentAxis, out firstAxis, out secondAxis);
            double firstMin;
            double firstMax;
            double secondMin;
            double secondMax;
            settings.GetDomain(firstAxis, out firstMin, out firstMax);
            settings.GetDomain(secondAxis, out secondMin, out secondMax);
            for (int j = 0; j < size; j++)
            {
                double second = secondMin + (secondMax - secondMin) * j / settings.cells;
                for (int i = 0; i < size; i++)
                {
                    int index = j * size + i;
                    vertexMap[index] = -1;
                    double first = firstMin + (firstMax - firstMin) * i / settings.cells;
                    double x = 0;
                    double y = 0;
                    double z = 0;
                    GraphCoordinates.SetCoordinate(ref x, ref y, ref z, firstAxis, first);
                    GraphCoordinates.SetCoordinate(ref x, ref y, ref z, secondAxis, second);
                    double output;
                    EvaluationError error;
                    if (!formula.TryEvaluate(x, y, z, parameters, out output, out error)) { undefined++; continue; }
                    defined[index] = true;
                    outputs[index] = output;
                    if (Math.Abs(output) > settings.maximumAbsoluteHeight) excluded++;
                    else valid[index] = true;
                    double displayed = Math.Max(
                        -settings.maximumAbsoluteHeight,
                        Math.Min(settings.maximumAbsoluteHeight, output));
                    GraphCoordinates.SetCoordinate(ref x, ref y, ref z, formula.DependentAxis, displayed);
                    samples[index] = GraphCoordinates.ToUnity(x, y, z);
                }
            }
            Vector3[] continuitySamples = (Vector3[])samples.Clone();
            ExtendToHeightLimit(
                size, defined, valid, outputs, samples, formula, parameters,
                settings.maximumAbsoluteHeight);
            List<Vector3> vertices = new List<Vector3>(count);
            List<Vector2> uv = new List<Vector2>(count);
            List<int> triangles = new List<int>(settings.cells * settings.cells * 6);
            for (int j = 0; j < settings.cells; j++)
            {
                for (int i = 0; i < settings.cells; i++)
                {
                    int a = j * size + i;
                    int b = a + 1;
                    int c = a + size;
                    int d = c + 1;
                    if (AddTriangle(a, c, b, valid, samples, continuitySamples, vertexMap, vertices, uv, triangles, size,
                        formula, parameters, settings.maximumAbsoluteHeight)) discontinuities++;
                    if (AddTriangle(b, c, d, valid, samples, continuitySamples, vertexMap, vertices, uv, triangles, size,
                        formula, parameters, settings.maximumAbsoluteHeight)) discontinuities++;
                }
            }
            if (triangles.Count == 0)
            {
                message = "No visible triangles in this domain. Check the formula, domain or height limit.";
                return false;
            }
            Mesh mesh = new Mesh();
            mesh.name = "Function Surface";
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            timer.Stop();
            result = new SurfaceResult
            {
                Mesh = mesh,
                TotalSamples = count,
                UndefinedSamples = undefined,
                ExcludedSamples = excluded,
                DiscontinuityTriangles = discontinuities,
                Triangles = triangles.Count / 3,
                Milliseconds = timer.Elapsed.TotalMilliseconds
            };
            message = "";
            return true;
        }

        /// <summary>
        /// A uniform grid almost never lands equally close to every vertical asymptote. Without a
        /// boundary sample, repeated branches such as tan(x) therefore appear to have unrelated
        /// heights. Continuous edges get one clipped boundary vertex, while both sides of a
        /// discontinuous edge are snapped to the same display limit. The discontinuity check in
        /// AddTriangle still prevents those two sides from being joined.
        /// </summary>
        private static void ExtendToHeightLimit(
            int size,
            bool[] defined,
            bool[] valid,
            double[] outputs,
            Vector3[] samples,
            ParsedFormula formula,
            IDictionary<string, double> parameters,
            double maximumAbsoluteHeight)
        {
            bool[] originalValid = (bool[])valid.Clone();
            for (int j = 0; j < size; j++)
            {
                for (int i = 0; i < size; i++)
                {
                    int index = j * size + i;
                    if (i + 1 < size)
                        ExtendEdge(
                            index, index + 1, defined, originalValid, valid, outputs, samples,
                            formula, parameters, maximumAbsoluteHeight);
                    if (j + 1 < size)
                        ExtendEdge(
                            index, index + size, defined, originalValid, valid, outputs, samples,
                            formula, parameters, maximumAbsoluteHeight);
                }
            }
        }

        private static void ExtendEdge(
            int a,
            int b,
            bool[] defined,
            bool[] originalValid,
            bool[] valid,
            double[] outputs,
            Vector3[] samples,
            ParsedFormula formula,
            IDictionary<string, double> parameters,
            double maximumAbsoluteHeight)
        {
            if (!defined[a] || !defined[b]) return;
            bool continuous = DiscontinuityDetector.IsContinuous(
                formula, parameters, samples[a], samples[b], maximumAbsoluteHeight);
            if (!continuous)
            {
                SnapToHeightLimit(a, valid, outputs, samples, formula.DependentAxis, maximumAbsoluteHeight);
                SnapToHeightLimit(b, valid, outputs, samples, formula.DependentAxis, maximumAbsoluteHeight);
                return;
            }

            // Add only the first out-of-range row next to visible geometry. This closes the mesh
            // at the height boundary without creating a flat cap over the omitted region.
            if (originalValid[a] && !originalValid[b]) valid[b] = true;
            if (!originalValid[a] && originalValid[b]) valid[a] = true;
        }

        private static void SnapToHeightLimit(
            int index,
            bool[] valid,
            double[] outputs,
            Vector3[] samples,
            SurfaceAxis dependentAxis,
            double maximumAbsoluteHeight)
        {
            valid[index] = true;
            Vector3 math = GraphCoordinates.ToMath(samples[index]);
            double x = math.x;
            double y = math.y;
            double z = math.z;
            double boundary = outputs[index] < 0 ? -maximumAbsoluteHeight : maximumAbsoluteHeight;
            GraphCoordinates.SetCoordinate(ref x, ref y, ref z, dependentAxis, boundary);
            samples[index] = GraphCoordinates.ToUnity(x, y, z);
        }

        private bool AddTriangle(
            int a,
            int b,
            int c,
            bool[] valid,
            Vector3[] samples,
            Vector3[] continuitySamples,
            int[] map,
            List<Vector3> vertices,
            List<Vector2> uv,
            List<int> triangles,
            int size,
            ParsedFormula formula,
            IDictionary<string, double> parameters,
            double maximumAbsoluteHeight)
        {
            if (!valid[a] || !valid[b] || !valid[c]) return false;
            if (!DiscontinuityDetector.IsContinuous(formula, parameters, continuitySamples[a], continuitySamples[b], maximumAbsoluteHeight)
                || !DiscontinuityDetector.IsContinuous(formula, parameters, continuitySamples[b], continuitySamples[c], maximumAbsoluteHeight)
                || !DiscontinuityDetector.IsContinuous(formula, parameters, continuitySamples[c], continuitySamples[a], maximumAbsoluteHeight))
                return true;
            AddVertex(a, samples, map, vertices, uv, triangles, size);
            AddVertex(b, samples, map, vertices, uv, triangles, size);
            AddVertex(c, samples, map, vertices, uv, triangles, size);
            return false;
        }

        private void AddVertex(int index, Vector3[] samples, int[] map, List<Vector3> vertices, List<Vector2> uv, List<int> triangles, int size)
        {
            if (map[index] < 0)
            {
                map[index] = vertices.Count;
                vertices.Add(samples[index]);
                uv.Add(new Vector2((float)(index % size) / (size - 1), (float)(index / size) / (size - 1)));
            }
            triangles.Add(map[index]);
        }
    }
}
