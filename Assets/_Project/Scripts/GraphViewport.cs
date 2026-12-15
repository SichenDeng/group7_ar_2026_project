using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ARFunctionLab
{
    public class GraphViewport : MonoBehaviour
    {
        public const float MinimumScale = 0.55f;
        public const float MaximumScale = 1.8f;

        private Camera view;
        private SurfacePlotter plotter;
        private GraphDisplay display;
        private CrossSectionDisplay crossSection;
        private Transform content;
        private bool quest;
        private bool fixedRoomView;
        private float questBaseScale = 1f;
        private float scaleMultiplier = 1f;
        private int screenWidth, screenHeight;
        public RectTransform Sidebar;
        public RectTransform Controls;
        private const float GraphControlScale = .0012f;
        private RectTransform graphControls;
        private RectTransform dragBar;
        private GraphRotationGizmo rotationGizmo;
        internal bool IsRotatingWithRing => rotationGizmo != null && rotationGizmo.IsRotating;

        internal void CreateDragBar(Bounds? interior)
        {
            var canvasObject = new GameObject("Graph handles", typeof(RectTransform), typeof(Canvas),
                typeof(TrackedDeviceGraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = view;
            graphControls = (RectTransform)canvasObject.transform;
            graphControls.sizeDelta = new Vector2(2048, 2048);
            graphControls.localScale = Vector3.one * GraphControlScale;
            dragBar = SpatialPanelDragHandle.Create(graphControls, transform, interior, 0, 0);
            CenterAnchors(dragBar);

            rotationGizmo = new GameObject("Graph rotation sphere").AddComponent<GraphRotationGizmo>();
            rotationGizmo.Initialize(transform);
        }

        private static void CenterAnchors(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
        }

        public void Initialize(Camera camera, SurfacePlotter target, GraphDisplay grid, CrossSectionDisplay cut, Transform graphContent, bool isQuest, bool isClassroom = false)
        {
            view = camera;
            plotter = target;
            display = grid;
            crossSection = cut;
            content = graphContent;
            quest = isQuest;
            fixedRoomView = isClassroom;
            plotter.SurfaceChanged += Refresh;
            plotter.CrossSectionChanged += RefreshCrossSection;
        }

        /// <summary>Rebuilds only the cutting plane, leaving the mesh and camera fit untouched.</summary>
        private void RefreshCrossSection()
        {
            if (crossSection == null || plotter.LastResult == null) return;
            Dictionary<string, double> parameters;
            string message;
            if (!plotter.settings.TryGetParameters(out parameters, out message)) return;
            crossSection.Build(
                plotter.CurrentFormula,
                plotter.settings,
                parameters,
                plotter.crossSection,
                plotter.LastResult.Mesh.bounds);
        }

        private void Refresh()
        {
            display.Build(plotter.settings, plotter.CurrentFormula, plotter.LastResult.Mesh.bounds);
            RefreshCrossSection();
            content.localPosition = -display.LocalBounds.center;
            if (quest || fixedRoomView)
            {
                Vector3 size = display.LocalBounds.size;
                questBaseScale = 0.9f / Mathf.Max(size.x, size.y, size.z);
                ApplyQuestScale();
            }
            else Fit();
        }

        private void LateUpdate()
        {
            if (graphControls != null && plotter.LastResult != null) PositionGraphControls();
            if (quest || Sidebar == null || (screenWidth == Screen.width && screenHeight == Screen.height)) return;
            screenWidth = Screen.width;
            screenHeight = Screen.height;
            Canvas.ForceUpdateCanvases();
            Vector3[] corners = new Vector3[4];
            Sidebar.GetWorldCorners(corners);
            float left = Mathf.Clamp((corners[2].x + 16) / Screen.width, 0.3f, 0.7f);
            view.rect = new Rect(left, 0.07f, 1 - left, 0.9f);
            if (Controls != null)
            {
                Controls.anchorMin = Controls.anchorMax = new Vector2((1 + left) / 2, 0);
                Controls.anchoredPosition = new Vector2(0, 18);
            }
            Fit();
        }

        private void PositionGraphControls()
        {
            Vector3 forward = Vector3.ProjectOnPlane(transform.position - view.transform.position, Vector3.up);
            if (forward.sqrMagnitude > .001f)
                graphControls.rotation = Quaternion.LookRotation(forward, Vector3.up);

            Vector3 halfSize = display.LocalBounds.extents;
            Vector3 x = transform.TransformVector(Vector3.right * halfSize.x);
            Vector3 y = transform.TransformVector(Vector3.up * halfSize.y);
            Vector3 z = transform.TransformVector(Vector3.forward * halfSize.z);
            float width = Mathf.Max(.12f, ProjectExtent(graphControls.right, x, y, z));
            float height = Mathf.Max(.12f, ProjectExtent(graphControls.up, x, y, z));
            float depth = ProjectExtent(graphControls.forward, x, y, z);
            graphControls.position = transform.position - graphControls.forward * (depth + .025f);
            dragBar.anchoredPosition = Vector2.down * ((height + .105f) / GraphControlScale);
            rotationGizmo.Position(graphControls.position + graphControls.right * (width + .18f),
                graphControls.rotation);
        }

        private static float ProjectExtent(Vector3 axis, Vector3 x, Vector3 y, Vector3 z)
        {
            return Mathf.Abs(Vector3.Dot(axis, x)) + Mathf.Abs(Vector3.Dot(axis, y)) +
                Mathf.Abs(Vector3.Dot(axis, z));
        }

        public static float FitDistance(Bounds bounds, Matrix4x4 localToWorld, Quaternion cameraRotation, Vector3 center, float verticalFov, float aspect)
        {
            Quaternion inverse = Quaternion.Inverse(cameraRotation);
            float vertical = Mathf.Tan(verticalFov * Mathf.Deg2Rad * 0.5f);
            float horizontal = vertical * Mathf.Max(aspect, 0.01f);
            float distance = 0.01f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 point = inverse * (localToWorld.MultiplyPoint3x4(corner) - center);
                distance = Mathf.Max(distance, Mathf.Abs(point.x) / horizontal - point.z, Mathf.Abs(point.y) / vertical - point.z);
            }
            return distance * 1.06f;
        }

        public void Fit()
        {
            if (quest || fixedRoomView || plotter.LastResult == null) return;
            Vector3 center = content.TransformPoint(display.LocalBounds.center);
            float distance = FitDistance(display.LocalBounds, content.localToWorldMatrix, view.transform.rotation, center, view.fieldOfView, view.aspect);
            view.transform.position = center - view.transform.forward * distance;
            view.nearClipPlane = Mathf.Max(0.0001f, distance * 0.001f);
            view.farClipPlane = Mathf.Max(10, distance * 4);
        }

        public void Rotate(float degrees)
        {
            transform.Rotate(Vector3.up, degrees, Space.World);
            Fit();
        }

        public void ScaleBy(float factor)
        {
            if (!quest || factor <= 0) return;
            scaleMultiplier = ClampScale(scaleMultiplier * factor);
            ApplyQuestScale();
        }

        public void TranslateBy(Vector3 worldDelta)
        {
            if (!quest || !IsFinite(worldDelta)) return;
            transform.position += worldDelta;
        }

        private static bool IsFinite(Vector3 value)
        {
            return !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
                   !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
                   !float.IsNaN(value.z) && !float.IsInfinity(value.z);
        }

        public static float ClampScale(float value)
        {
            return Mathf.Clamp(value, MinimumScale, MaximumScale);
        }

        private void ApplyQuestScale()
        {
            transform.localScale = Vector3.one * questBaseScale * scaleMultiplier;
        }

        public void ResetView()
        {
            transform.rotation = Quaternion.identity;
            scaleMultiplier = 1f;
            if (quest || fixedRoomView) ApplyQuestScale();
            Fit();
        }

        private void OnDestroy()
        {
            if (graphControls != null) Destroy(graphControls.gameObject);
            if (rotationGizmo != null) Destroy(rotationGizmo.gameObject);
            if (plotter == null) return;
            plotter.SurfaceChanged -= Refresh;
            plotter.CrossSectionChanged -= RefreshCrossSection;
        }
    }
}
