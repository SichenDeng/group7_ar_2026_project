using System.Collections.Generic;
using UnityEngine;

namespace ARFunctionLab
{
    /// <summary>
    /// Draws the intersection of the surface with a cutting plane: a highlighted curve, a
    /// translucent quad showing where the cut was taken, and a grab handle on the quad's top edge.
    /// Lives in the same local space as the generated surface mesh, so sampled points need no
    /// extra transform.
    /// Objects are created once and reused, because dragging rebuilds the cut every frame and
    /// creating a GameObject per frame would churn the collector.
    /// </summary>
    public class CrossSectionDisplay : MonoBehaviour
    {
        public Material lineMaterial;
        public static readonly Color CurveColor = new Color(0.82f, 0.27f, 0.035f);
        public static readonly Color BreakColor = new Color(0.93f, 0.26f, 0.26f);
        private static readonly Color PlaneColor = new Color(1f, 0.90f, 0.20f, 0.055f);
        private static readonly Color HandleColor = new Color(1f, 0.74f, 0.12f, 0.95f);

        /// <summary>The most recent sample, so the panel can explain an incomplete curve.</summary>
        public CrossSectionCurve LastCurve { get; private set; }
        /// <summary>Grab targets, exposed so the interactor can recognise its own colliders.</summary>
        public Collider HandleCollider { get; private set; }
        public Collider PlaneCollider { get; private set; }

        /// <summary>Centre of the grab handle, in this component's local space.</summary>
        public Vector3 HandleCentre { get; private set; }

        private Transform root;
        private Mesh planeMesh;
        private Mesh handleMesh;
        private MeshCollider planeMeshCollider;
        private BoxCollider handleBoxCollider;
        private Material planeMaterial;
        private Material handleMaterial;
        private Material curveMaterial;
        private readonly List<LineRenderer> curvePool = new List<LineRenderer>();
        private readonly List<LineRenderer> breakPool = new List<LineRenderer>();
        private readonly LineWidths widths = new LineWidths();

        public void Build(
            ParsedFormula formula,
            SurfaceSettings surface,
            IDictionary<string, double> parameters,
            CrossSectionSettings cross,
            Bounds surfaceBounds)
        {
            LastCurve = null;
            if (cross == null || !cross.enabled || surface == null)
            {
                if (root != null) root.gameObject.SetActive(false);
                return;
            }

            CrossSectionCurve curve = CrossSectionSampler.SampleAdaptive(
                formula, surface, parameters, cross.axis, cross.value, cross.samples);
            LastCurve = curve;

            EnsureHierarchy();
            // The plane and its handle stay visible even when nothing is drawable, so the user can
            // always drag back out of an undefined position.
            root.gameObject.SetActive(!curve.OutsideDomain);
            if (curve.OutsideDomain) return;

            float span = Mathf.Max(
                0.1f, Mathf.Max(surfaceBounds.size.x, Mathf.Max(surfaceBounds.size.y, surfaceBounds.size.z)));
            UpdatePlaneAndHandle(surface, formula, cross, surfaceBounds, span);
            Vector3 breakDirection = GraphCoordinates.AxisVector(formula.DependentAxis);
            widths.Clear();

            for (int i = 0; i < curve.Segments.Count; i++)
            {
                LineRenderer line = Take(curvePool, i, "Curve ");
                List<Vector3> points = curve.Segments[i];
                line.positionCount = points.Count;
                for (int p = 0; p < points.Count; p++) line.SetPosition(p, points[p]);
                widths.Add(line, span * 0.0025f);
                line.startColor = CurveColor;
                line.endColor = CurveColor;
                line.numCornerVertices = 2;
            }
            Hide(curvePool, curve.Segments.Count);

            for (int i = 0; i < curve.Breaks.Count; i++)
            {
                LineRenderer line = Take(breakPool, i, "Break ");
                float half = span * 0.035f;
                line.positionCount = 2;
                line.SetPosition(0, curve.Breaks[i] - breakDirection * half);
                line.SetPosition(1, curve.Breaks[i] + breakDirection * half);
                widths.Add(line, span * 0.004f);
                line.startColor = BreakColor;
                line.endColor = BreakColor;
            }
            Hide(breakPool, curve.Breaks.Count);
            widths.Apply(transform.lossyScale.x);
        }

        private void LateUpdate()
        {
            widths.Apply(transform.lossyScale.x);
        }

        public void Clear()
        {
            LastCurve = null;
            if (root != null) root.gameObject.SetActive(false);
        }

        private void EnsureHierarchy()
        {
            if (root != null) return;
            root = new GameObject("Cross section").transform;
            root.SetParent(transform, false);

            planeMesh = NewQuadMesh("Cross section plane", PlaneColor);
            GameObject plane = new GameObject("Plane", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            plane.transform.SetParent(root, false);
            plane.GetComponent<MeshFilter>().sharedMesh = planeMesh;
            plane.GetComponent<MeshRenderer>().sharedMaterial = PlaneMaterial();
            planeMeshCollider = plane.GetComponent<MeshCollider>();
            PlaneCollider = planeMeshCollider;

            handleMesh = NewQuadMesh("Cross section handle", HandleColor);
            GameObject grip = new GameObject("Handle", typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
            grip.transform.SetParent(root, false);
            grip.GetComponent<MeshFilter>().sharedMesh = handleMesh;
            grip.GetComponent<MeshRenderer>().sharedMaterial = HandleMaterial();
            handleBoxCollider = grip.GetComponent<BoxCollider>();
            HandleCollider = handleBoxCollider;
        }

        private static Mesh NewQuadMesh(string name, Color color)
        {
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.vertices = new Vector3[4];
            mesh.colors = new[] { color, color, color, color };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            return mesh;
        }

        private void UpdatePlaneAndHandle(
            SurfaceSettings surface,
            ParsedFormula formula,
            CrossSectionSettings cross,
            Bounds surfaceBounds,
            float span)
        {
            SurfaceAxis fixedAxis = CrossSectionSettings.ToSurfaceAxis(cross.axis);
            SurfaceAxis widthAxis;
            SurfaceAxis heightAxis;
            OtherPlaneAxes(fixedAxis, out widthAxis, out heightAxis);
            float widthMin;
            float widthMax;
            float heightMin;
            float heightMax;
            DisplayRange(surface, formula, surfaceBounds, widthAxis, span, out widthMin, out widthMax);
            DisplayRange(surface, formula, surfaceBounds, heightAxis, span, out heightMin, out heightMax);
            float fixedValue = (float)cross.value;
            float widthMiddle = (widthMin + widthMax) * 0.5f;

            Vector3[] corners = new Vector3[4];
            corners[0] = Point(fixedAxis, fixedValue, widthAxis, widthMin, heightAxis, heightMin);
            corners[1] = Point(fixedAxis, fixedValue, widthAxis, widthMin, heightAxis, heightMax);
            corners[2] = Point(fixedAxis, fixedValue, widthAxis, widthMax, heightAxis, heightMax);
            corners[3] = Point(fixedAxis, fixedValue, widthAxis, widthMax, heightAxis, heightMin);
            planeMesh.vertices = corners;
            planeMesh.RecalculateBounds();
            // A MeshCollider only re-reads its mesh when the reference is reassigned.
            planeMeshCollider.sharedMesh = null;
            planeMeshCollider.sharedMesh = planeMesh;

            float wide = span * 0.07f;
            float tall = span * 0.035f;
            float thick = span * 0.025f;
            Vector3 centre = Point(
                fixedAxis, fixedValue, widthAxis, widthMiddle, heightAxis, heightMax);
            Vector3 width = GraphCoordinates.AxisVector(widthAxis) * wide;
            Vector3 height = GraphCoordinates.AxisVector(heightAxis) * tall;

            Vector3[] tab = new Vector3[4];
            tab[0] = centre - width - height;
            tab[1] = centre - width + height;
            tab[2] = centre + width + height;
            tab[3] = centre + width - height;
            handleMesh.vertices = tab;
            handleMesh.RecalculateBounds();

            HandleCentre = centre;
            handleBoxCollider.center = centre;
            handleBoxCollider.size = Abs(GraphCoordinates.AxisVector(fixedAxis)) * thick
                + Abs(GraphCoordinates.AxisVector(widthAxis)) * (wide * 2)
                + Abs(GraphCoordinates.AxisVector(heightAxis)) * (tall * 2);
        }

        private static void OtherPlaneAxes(
            SurfaceAxis fixedAxis, out SurfaceAxis widthAxis, out SurfaceAxis heightAxis)
        {
            if (fixedAxis == SurfaceAxis.X)
            {
                widthAxis = SurfaceAxis.Y;
                heightAxis = SurfaceAxis.Z;
            }
            else if (fixedAxis == SurfaceAxis.Y)
            {
                widthAxis = SurfaceAxis.X;
                heightAxis = SurfaceAxis.Z;
            }
            else
            {
                widthAxis = SurfaceAxis.X;
                heightAxis = SurfaceAxis.Y;
            }
        }

        private static void DisplayRange(
            SurfaceSettings surface,
            ParsedFormula formula,
            Bounds bounds,
            SurfaceAxis axis,
            float span,
            out float min,
            out float max)
        {
            if (axis != formula.DependentAxis)
            {
                double domainMin;
                double domainMax;
                surface.GetDomain(axis, out domainMin, out domainMax);
                min = (float)domainMin;
                max = (float)domainMax;
                return;
            }

            Vector3 mathMin = GraphCoordinates.ToMath(bounds.min);
            Vector3 mathMax = GraphCoordinates.ToMath(bounds.max);
            min = Mathf.Min(0, (float)GraphCoordinates.Coordinate(mathMin, axis)) - span * 0.04f;
            max = Mathf.Max(0, (float)GraphCoordinates.Coordinate(mathMax, axis)) + span * 0.08f;
        }

        private static Vector3 Point(
            SurfaceAxis fixedAxis,
            double fixedValue,
            SurfaceAxis widthAxis,
            double widthValue,
            SurfaceAxis heightAxis,
            double heightValue)
        {
            double x = 0;
            double y = 0;
            double z = 0;
            GraphCoordinates.SetCoordinate(ref x, ref y, ref z, fixedAxis, fixedValue);
            GraphCoordinates.SetCoordinate(ref x, ref y, ref z, widthAxis, widthValue);
            GraphCoordinates.SetCoordinate(ref x, ref y, ref z, heightAxis, heightValue);
            return GraphCoordinates.ToUnity(x, y, z);
        }

        private static Vector3 Abs(Vector3 value)
        {
            return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
        }

        private LineRenderer Take(List<LineRenderer> pool, int index, string name)
        {
            while (pool.Count <= index)
            {
                GameObject item = new GameObject(name + pool.Count);
                item.transform.SetParent(root, false);
                LineRenderer created = item.AddComponent<LineRenderer>();
                created.sharedMaterial = CurveMaterial();
                created.sortingOrder = 20;
                created.useWorldSpace = false;
                pool.Add(created);
            }
            LineRenderer line = pool[index];
            line.gameObject.SetActive(true);
            return line;
        }

        private static void Hide(List<LineRenderer> pool, int from)
        {
            for (int i = from; i < pool.Count; i++) pool[i].gameObject.SetActive(false);
        }

        /// <summary>
        /// The curve lies exactly on the surface, so sharing the surface's depth test would make it
        /// z-fight. A copy of the line material that ignores depth keeps it readable from any angle,
        /// and keeps the handle grabbable even when the surface is in front of it.
        /// </summary>
        private Material CurveMaterial()
        {
            if (curveMaterial != null) return curveMaterial;
            curveMaterial = new Material(lineMaterial);
            curveMaterial.name = "Cross section curve";
            curveMaterial.hideFlags = HideFlags.HideAndDontSave;
            curveMaterial.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
            // Transparent objects at the same depth can otherwise be drawn in either order on
            // mobile GPUs. Render the curve after the translucent plane so only the line is bold.
            curveMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 20;
            return curveMaterial;
        }

        private Material PlaneMaterial()
        {
            if (planeMaterial != null) return planeMaterial;
            planeMaterial = new Material(lineMaterial);
            planeMaterial.name = "Cross section plane";
            planeMaterial.hideFlags = HideFlags.HideAndDontSave;
            planeMaterial.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.LessEqual);
            planeMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 20;
            return planeMaterial;
        }

        private Material HandleMaterial()
        {
            if (handleMaterial != null) return handleMaterial;
            handleMaterial = new Material(lineMaterial);
            handleMaterial.name = "Cross section handle";
            handleMaterial.hideFlags = HideFlags.HideAndDontSave;
            handleMaterial.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
            handleMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
            return handleMaterial;
        }

        private void OnDestroy()
        {
            if (planeMesh != null) Destroy(planeMesh);
            if (handleMesh != null) Destroy(handleMesh);
            if (planeMaterial != null) Destroy(planeMaterial);
            if (handleMaterial != null) Destroy(handleMaterial);
            if (curveMaterial != null) Destroy(curveMaterial);
        }
    }
}
