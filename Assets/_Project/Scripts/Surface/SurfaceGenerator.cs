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
            bool[] valid = new bool[count];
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
                    if (Math.Abs(output) > settings.maximumAbsoluteHeight) { excluded++; continue; }
                    GraphCoordinates.SetCoordinate(ref x, ref y, ref z, formula.DependentAxis, output);
                    samples[index] = GraphCoordinates.ToUnity(x, y, z);
                    valid[index] = true;
                }
            }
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
                    if (AddTriangle(a, c, b, valid, samples, vertexMap, vertices, uv, triangles, size,
                        formula, parameters, settings.maximumAbsoluteHeight)) discontinuities++;
                    if (AddTriangle(b, c, d, valid, samples, vertexMap, vertices, uv, triangles, size,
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

        private bool AddTriangle(
            int a,
            int b,
            int c,
            bool[] valid,
            Vector3[] samples,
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
            if (!DiscontinuityDetector.IsContinuous(formula, parameters, samples[a], samples[b], maximumAbsoluteHeight)
                || !DiscontinuityDetector.IsContinuous(formula, parameters, samples[b], samples[c], maximumAbsoluteHeight)
                || !DiscontinuityDetector.IsContinuous(formula, parameters, samples[c], samples[a], maximumAbsoluteHeight))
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
