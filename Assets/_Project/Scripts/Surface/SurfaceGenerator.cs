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
                    if (Math.Abs(output) > settings.HeightLimit) excluded++;
                    else valid[index] = true;
                    double displayed = Math.Max(
                        -settings.HeightLimit,
                        Math.Min(settings.HeightLimit, output));
                    GraphCoordinates.SetCoordinate(ref x, ref y, ref z, formula.DependentAxis, displayed);
                    samples[index] = GraphCoordinates.ToUnity(x, y, z);
                }
            }
            SnapToDomainBoundary(
                size, defined, valid, outputs, samples, formula, parameters, settings.HeightLimit,
                firstAxis, firstMin, firstMax, secondAxis, secondMin, secondMax);
            Vector3[] continuitySamples = (Vector3[])samples.Clone();
            ExtendToHeightLimit(
                size, defined, valid, outputs, samples, formula, parameters,
                settings.HeightLimit);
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
                        formula, parameters, settings.HeightLimit)) discontinuities++;
                    if (AddTriangle(b, c, d, valid, samples, continuitySamples, vertexMap, vertices, uv, triangles, size,
                        formula, parameters, settings.HeightLimit)) discontinuities++;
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
        /// Chooses a display clip for formulas with vertical asymptotes, such as tan(x) or 1/x.
        /// Without it their samples reach the full height limit and the graph becomes a tall
        /// stack of walls. The clip covers 95% of the sampled heights with some headroom, and
        /// is never lower than half the widest domain. Formulas without a sign-changing
        /// asymptote on a coarse grid keep the full limit, so ordinary peaks and bowls stay whole.
        /// Returns 0 when no extra clip applies.
        /// </summary>
        public static double SuggestHeightLimit(
            ParsedFormula formula, SurfaceSettings settings, IDictionary<string, double> parameters)
        {
            if (formula == null || settings == null) return 0;
            const int steps = 64;
            SurfaceAxis firstAxis;
            SurfaceAxis secondAxis;
            GraphCoordinates.IndependentAxes(formula.DependentAxis, out firstAxis, out secondAxis);
            double firstMin;
            double firstMax;
            double secondMin;
            double secondMax;
            settings.GetDomain(firstAxis, out firstMin, out firstMax);
            settings.GetDomain(secondAxis, out secondMin, out secondMax);
            int size = steps + 1;
            var magnitudes = new List<double>(size * size);
            var points = new Vector3[size * size];
            var defined = new bool[size * size];
            for (int j = 0; j < size; j++)
            {
                for (int i = 0; i < size; i++)
                {
                    double x = 0;
                    double y = 0;
                    double z = 0;
                    GraphCoordinates.SetCoordinate(ref x, ref y, ref z, firstAxis,
                        firstMin + (firstMax - firstMin) * i / steps);
                    GraphCoordinates.SetCoordinate(ref x, ref y, ref z, secondAxis,
                        secondMin + (secondMax - secondMin) * j / steps);
                    double output;
                    EvaluationError error;
                    if (!formula.TryEvaluate(x, y, z, parameters, out output, out error)
                        || !FunctionCatalog.IsFinite(output)) continue;
                    magnitudes.Add(Math.Abs(output));
                    defined[j * size + i] = true;
                    GraphCoordinates.SetCoordinate(ref x, ref y, ref z, formula.DependentAxis,
                        Math.Max(-settings.maximumAbsoluteHeight, Math.Min(settings.maximumAbsoluteHeight, output)));
                    points[j * size + i] = GraphCoordinates.ToUnity(x, y, z);
                }
            }
            if (magnitudes.Count == 0 || !HasAsymptote(size, defined, points, formula, parameters,
                    settings.maximumAbsoluteHeight)) return 0;
            magnitudes.Sort();
            double typical = magnitudes[(int)Math.Floor(0.95 * (magnitudes.Count - 1))];
            double halfDomain = Math.Max(firstMax - firstMin, secondMax - secondMin) * 0.5;
            double limit = Math.Max(typical * 1.25, halfDomain);
            return limit < settings.maximumAbsoluteHeight ? limit : 0;
        }

        private static bool HasAsymptote(
            int size,
            bool[] defined,
            Vector3[] points,
            ParsedFormula formula,
            IDictionary<string, double> parameters,
            double maximumAbsoluteHeight)
        {
            for (int j = 0; j < size; j++)
            {
                for (int i = 0; i < size; i++)
                {
                    int index = j * size + i;
                    if (!defined[index]) continue;
                    // Also look across one undefined sample, which is where a grid point lands
                    // exactly on a pole such as x = 0 for 1/x.
                    for (int reach = 1; reach <= 2; reach++)
                    {
                        if (i + reach < size && defined[index + reach]
                            && (reach == 1 || !defined[index + 1])
                            && !DiscontinuityDetector.IsContinuous(
                                formula, parameters, points[index], points[index + reach], maximumAbsoluteHeight))
                            return true;
                        if (j + reach < size && defined[index + reach * size]
                            && (reach == 1 || !defined[index + size])
                            && !DiscontinuityDetector.IsContinuous(
                                formula, parameters, points[index], points[index + reach * size], maximumAbsoluteHeight))
                            return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Grid points just outside a domain edge, such as the rim of sqrt(16 - x^2 - y^2), move
        /// onto the edge itself. A bisection along the grid edge toward a defined neighbour finds
        /// the last defined point, so hemispheres and ellipsoids reach their rim instead of
        /// stopping one cell short with a jagged edge.
        /// </summary>
        private static void SnapToDomainBoundary(
            int size,
            bool[] defined,
            bool[] valid,
            double[] outputs,
            Vector3[] samples,
            ParsedFormula formula,
            IDictionary<string, double> parameters,
            double heightLimit,
            SurfaceAxis firstAxis,
            double firstMin,
            double firstMax,
            SurfaceAxis secondAxis,
            double secondMin,
            double secondMax)
        {
            bool[] originalDefined = (bool[])defined.Clone();
            int cells = size - 1;
            for (int j = 0; j < size; j++)
            {
                for (int i = 0; i < size; i++)
                {
                    int index = j * size + i;
                    if (originalDefined[index]) continue;
                    double outsideFirst = firstMin + (firstMax - firstMin) * i / cells;
                    double outsideSecond = secondMin + (secondMax - secondMin) * j / cells;
                    double bestGap = double.MaxValue;
                    double bestFirst = 0;
                    double bestSecond = 0;
                    double bestOutput = 0;
                    // Side neighbours first, then diagonals, so cells whose only defined corner is
                    // diagonal still close at the rim.
                    for (int n = 0; n < 8; n++)
                    {
                        int ni = i + NeighbourI[n];
                        int nj = j + NeighbourJ[n];
                        if (n >= 4 && bestGap != double.MaxValue) break;
                        if (ni < 0 || nj < 0 || ni >= size || nj >= size || !originalDefined[nj * size + ni])
                            continue;
                        double insideFirst = firstMin + (firstMax - firstMin) * ni / cells;
                        double insideSecond = secondMin + (secondMax - secondMin) * nj / cells;
                        double insideOutput = outputs[nj * size + ni];
                        double outFirst = outsideFirst;
                        double outSecond = outsideSecond;
                        for (int step = 0; step < 30; step++)
                        {
                            double midFirst = (insideFirst + outFirst) * 0.5;
                            double midSecond = (insideSecond + outSecond) * 0.5;
                            double midOutput;
                            if (TryEvaluate(formula, parameters, firstAxis, midFirst, secondAxis, midSecond, out midOutput))
                            {
                                insideFirst = midFirst;
                                insideSecond = midSecond;
                                insideOutput = midOutput;
                            }
                            else
                            {
                                outFirst = midFirst;
                                outSecond = midSecond;
                            }
                        }
                        double gap = Math.Abs(outsideFirst - insideFirst) + Math.Abs(outsideSecond - insideSecond);
                        double moved = Math.Abs(insideFirst - (firstMin + (firstMax - firstMin) * ni / cells))
                            + Math.Abs(insideSecond - (secondMin + (secondMax - secondMin) * nj / cells));
                        double cellSize = Math.Abs(firstMax - firstMin) / cells + Math.Abs(secondMax - secondMin) / cells;
                        // An edge on the grid line itself (asin at y = 1) needs no extra vertex, and
                        // one would coincide with its neighbour and leave zero-area triangles.
                        if (moved < cellSize * 1e-3) continue;
                        if (gap < bestGap)
                        {
                            bestGap = gap;
                            bestFirst = insideFirst;
                            bestSecond = insideSecond;
                            bestOutput = insideOutput;
                        }
                    }
                    if (bestGap == double.MaxValue) continue;

                    defined[index] = true;
                    outputs[index] = bestOutput;
                    valid[index] = Math.Abs(bestOutput) <= heightLimit;
                    double x = 0;
                    double y = 0;
                    double z = 0;
                    GraphCoordinates.SetCoordinate(ref x, ref y, ref z, firstAxis, bestFirst);
                    GraphCoordinates.SetCoordinate(ref x, ref y, ref z, secondAxis, bestSecond);
                    GraphCoordinates.SetCoordinate(ref x, ref y, ref z, formula.DependentAxis,
                        Math.Max(-heightLimit, Math.Min(heightLimit, bestOutput)));
                    samples[index] = GraphCoordinates.ToUnity(x, y, z);
                }
            }
        }

        private static readonly int[] NeighbourI = { -1, 1, 0, 0, -1, 1, -1, 1 };
        private static readonly int[] NeighbourJ = { 0, 0, -1, 1, -1, -1, 1, 1 };

        private static bool TryEvaluate(
            ParsedFormula formula,
            IDictionary<string, double> parameters,
            SurfaceAxis firstAxis,
            double first,
            SurfaceAxis secondAxis,
            double second,
            out double output)
        {
            double x = 0;
            double y = 0;
            double z = 0;
            GraphCoordinates.SetCoordinate(ref x, ref y, ref z, firstAxis, first);
            GraphCoordinates.SetCoordinate(ref x, ref y, ref z, secondAxis, second);
            EvaluationError error;
            return formula.TryEvaluate(x, y, z, parameters, out output, out error)
                && FunctionCatalog.IsFinite(output);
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
            // Rim vertices snapped onto a domain edge can line up with their neighbours.
            if (Vector3.Cross(samples[b] - samples[a], samples[c] - samples[a]).sqrMagnitude < 1e-16f) return false;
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
