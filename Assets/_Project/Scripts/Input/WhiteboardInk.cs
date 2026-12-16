using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ARFunctionLab
{
    /// <summary>Records metric ink from a tracked marker against the imported board's UV quad.</summary>
    [RequireComponent(typeof(MeshFilter))]
    [DefaultExecutionOrder(50)]
    public sealed class WhiteboardInk : MonoBehaviour
    {
        [SerializeField] private ThreeFingerPenGrab marker;
        [SerializeField] private Material inkMaterial;
        [SerializeField, Min(0.001f)] private float contactDepth = 0.012f;
        [SerializeField, Range(0.05f, 1f)] private float writableWidth = 0.5f;
        [Tooltip("A bare-hand pinch writes from this far in front of the board (metres).")]
        [SerializeField, Min(0.001f)] private float fingerFrontDepth = 0.02f;
        [Tooltip("Fingers may pass this far through the virtual board and keep writing (metres).")]
        [SerializeField, Min(0f)] private float fingerBackDepth = 0.06f;
        private bool fingerWriting;

        private readonly List<List<Vector2>> strokes = new List<List<Vector2>>();
        private readonly HandwrittenFormula recognizer = new HandwrittenFormula();
        private readonly List<LineRenderer> lines = new List<LineRenderer>();
        private List<Vector2> active;
        private Vector3 bottomLeft;
        private Vector3 bottomRight;
        private Vector3 topLeft;
        private Vector3 outward;
        private enum Mode { Write, Cursor, Erase }
        private Mode mode;
        private Mode? pendingMode;
        private float pendingSince;
        private bool cursorTouching;
        private FormulaInputUI formulaInput;
        private FormulaView boardFormula;
        private Button boardPlot;
        private TextMeshProUGUI boardStatus;
        private TextMeshProUGUI boardPrefix;
        private int previewRevision = -1;
        private XRRayInteractor leftController;
        private XRRayInteractor rightController;
        private XRRayInteractor writingController;
        public string CurrentMode => mode.ToString();

        public IReadOnlyList<List<Vector2>> Strokes => strokes;
        public int Revision { get; private set; }

        internal void Bind(ThreeFingerPenGrab pen, Material material)
        {
            marker = pen;
            inkMaterial = material;
        }

        internal void BindControllers(XRRayInteractor left, XRRayInteractor right)
        {
            leftController = left;
            rightController = right;
        }

        private void Awake()
        {
            Mesh mesh = GetComponent<MeshFilter>().sharedMesh;
            if (marker == null) marker = FindFirstObjectByType<ThreeFingerPenGrab>();
            if (mesh == null || !mesh.isReadable || !TryReadCorners(mesh))
            {
                Debug.LogError("Whiteboard Ink needs the readable WritingSurface mesh with its original corner UVs.", this);
                enabled = false;
            }
        }

        public void SetEraseMode(bool value)
        {
            mode = value ? Mode.Erase : Mode.Write;
            active = null;
        }

        public void UndoStroke()
        {
            if (strokes.Count > 0) RemoveStroke(strokes.Count - 1);
        }

        public void ClearInk()
        {
            active = null;
            foreach (LineRenderer line in lines)
            {
                if (line != null) Destroy(line.gameObject);
            }
            lines.Clear();
            strokes.Clear();
            Revision++;
        }

        private void LateUpdate()
        {
            UpdateMode();
            if (boardPlot != null && previewRevision != Revision) boardPlot.interactable = false;
            if (marker == null || !marker.IsHeld)
            {
                cursorTouching = false;
                if (UpdateFingerInk()) return;
                UpdateControllerInk();
                return;
            }
            fingerWriting = false;
            if (writingController != null)
            {
                writingController = null;
                active = null;
            }
            if (mode == Mode.Cursor)
            {
                active = null;
                cursorTouching = marker != null && marker.HasTrackedGrip && marker.PenTip != null &&
                    ((boardFormula != null && boardFormula.TryTouch(marker.PenTip.position, !cursorTouching)) ||
                     (formulaInput != null && formulaInput.TryTouchFormula(marker.PenTip.position, !cursorTouching)));
                return;
            }
            cursorTouching = false;
            if (!marker.HasTrackedGrip || marker.PenTip == null ||
                !TryContact(marker.PenTip.position, out Vector2 point, out Vector3 position))
            {
                active = null;
                return;
            }

            if (mode == Mode.Erase)
            {
                EraseAt(point);
                return;
            }

            RecordPoint(point, position);
        }

        /// <summary>Writes with a bare-hand three-finger pinch touching the board, without the pen.</summary>
        private bool UpdateFingerInk()
        {
            if (marker != null && marker.TryGetFingerPinch(out Vector3 tip) &&
                TryContact(tip, fingerFrontDepth, fingerBackDepth, out Vector2 point, out Vector3 position))
            {
                if (!fingerWriting) active = null;
                fingerWriting = true;
                writingController = null;
                RecordPoint(point, position);
                return true;
            }
            if (fingerWriting)
            {
                fingerWriting = false;
                active = null;
            }
            return false;
        }

        private void UpdateControllerInk()
        {
            if (writingController != null)
            {
                if (TryControllerPoint(writingController, out Vector2 point, out Vector3 position))
                {
                    RecordPoint(point, position);
                    return;
                }
                writingController = null;
            }

            active = null;
            if (!StartControllerStroke(leftController)) StartControllerStroke(rightController);
        }

        private bool StartControllerStroke(XRRayInteractor controller)
        {
            if (!TryControllerPoint(controller, out Vector2 point, out Vector3 position)) return false;
            writingController = controller;
            RecordPoint(point, position);
            return true;
        }

        private bool TryControllerPoint(XRRayInteractor controller, out Vector2 point, out Vector3 position)
        {
            point = default;
            position = default;
            if (controller == null || !controller.isActiveAndEnabled || !controller.uiPressInput.ReadIsPerformed() ||
                controller.hasSelection) return false;

            Transform aim = controller.rayOriginTransform != null ? controller.rayOriginTransform : controller.transform;
            GetBoardFrame(out Vector3 origin, out Vector3 x, out Vector3 y, out Vector3 normal);
            if (!TryProjectRay(new Ray(aim.position, aim.forward), controller.maxRaycastDistance, origin,
                x, y, normal, writableWidth, out point, out float distance)) return false;
            if (controller.TryGetCurrentUIRaycastResult(out var ui) && ui.distance < distance) return false;
            if (controller.TryGetCurrent3DRaycastHit(out var hit) && hit.distance < distance) return false;
            position = aim.position + aim.forward * distance + normal * .002f;
            return true;
        }

        private void RecordPoint(Vector2 point, Vector3 position)
        {
            if (active == null)
            {
                if (strokes.Count == HandwrittenFormula.MaxStrokes) return;
                active = new List<Vector2>();
                strokes.Add(active);
                lines.Add(CreateLine());
            }

            if (active.Count == 512 ||
                (active.Count > 0 && (point - active[active.Count - 1]).sqrMagnitude < 0.000004f))
                return;
            active.Add(point);
            Revision++;
            LineRenderer current = lines[lines.Count - 1];
            if (current == null) return;
            current.positionCount = Mathf.Max(2, active.Count);
            current.SetPosition(active.Count - 1, transform.InverseTransformPoint(position));
            if (active.Count == 1)
                current.SetPosition(1, transform.InverseTransformPoint(position + transform.right * 0.0003f));
        }

        internal void CreateFormulaControls(FormulaInputUI input, Camera camera)
        {
            if (!enabled || boardFormula != null) return;
            formulaInput = input;
            var overlay = new GameObject("Whiteboard equation controls", typeof(RectTransform), typeof(Canvas),
                typeof(TrackedDeviceGraphicRaycaster));
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            var panel = (RectTransform)overlay.transform;
            panel.SetParent(transform, false);
            Vector3 top = transform.TransformPoint(topLeft);
            Vector3 x = transform.TransformPoint(bottomRight) - transform.TransformPoint(bottomLeft);
            Vector3 up = (top - transform.TransformPoint(bottomLeft)).normalized;
            Vector3 normal = Vector3.Cross(x, up).normalized;
            if (Vector3.Dot(normal, transform.TransformVector(outward)) < 0f) normal = -normal;
            panel.SetPositionAndRotation(top + x * (writableWidth * .5f) + up * .175f + normal * .08f,
                Quaternion.LookRotation(-normal, up));
            Vector3 scale = transform.lossyScale;
            panel.localScale = new Vector3(.0024f / Mathf.Abs(scale.x), .0024f / Mathf.Abs(scale.y),
                .0024f / Mathf.Abs(scale.z));
            panel.sizeDelta = new Vector2(760, 126);

            UIFactory.Panel("Whiteboard equation background", panel, 0, 0, 760, 126, UIFactory.Paper);
            Button prefix = UIFactory.Button("Whiteboard output axis", panel, 8, 6, 52, 58,
                GraphCoordinates.Symbol(input.OutputAxis) + " =", input.CycleOutputAxisKeepingFormula);
            prefix.GetComponent<Image>().color = UIFactory.SelectedTab;
            boardPrefix = prefix.GetComponentInChildren<TextMeshProUGUI>();
            boardPrefix.fontSize = 22;
            input.OutputAxisChanged += RefreshBoardPrefix;
            RectTransform formula = UIFactory.Rect("Whiteboard formula preview", panel, 60, 6, 690, 58);
            boardFormula = formula.gameObject.AddComponent<FormulaView>();
            boardFormula.Initialize(input.Editor);
            boardStatus = UIFactory.Label("Whiteboard recognition status", panel, 12, 78, 264, 40, "Write on the board.", 18, UIFactory.Ink);
            UIFactory.Button("Recognize whiteboard ink", panel, 282, 78, 156, 40, "Recognize", RecognizeEquation);
            boardPlot = UIFactory.Button("Plot whiteboard equation", panel, 446, 78, 95, 40, "Plot", PlotEquation, true);
            boardPlot.interactable = false;
            UIFactory.Button("Undo whiteboard stroke", panel, 549, 78, 92, 40, "Undo", UndoStroke);
            UIFactory.Button("Clear whiteboard ink", panel, 649, 78, 92, 40, "Clear", ClearInk);
        }

        private void RefreshBoardPrefix()
        {
            if (boardPrefix != null && formulaInput != null)
                boardPrefix.text = GraphCoordinates.Symbol(formulaInput.OutputAxis) + " =";
        }

        private void OnDestroy()
        {
            if (formulaInput != null) formulaInput.OutputAxisChanged -= RefreshBoardPrefix;
        }

        internal void RecognizeEquation()
        {
            if (boardPlot == null) return;
            active = null;
            boardPlot.interactable = false;
            previewRevision = -1;
            int revision = Revision;
            boardStatus.text = "Recognizing...";
            formulaInput.RecognizeInk(strokes, recognizer, () => this != null && revision == Revision, (previewed, message) =>
            {
                if (this == null) return;
                previewRevision = previewed ? revision : -1;
                boardPlot.interactable = previewed;
                boardStatus.text = previewed ? (message == "" ? "Review the full equation." : message) : message;
                if (!previewed) formulaInput.ShowError(message);
            });
        }

        private void PlotEquation()
        {
            if (previewRevision != Revision) return;
            boardStatus.text = formulaInput.TryGenerate() ? "Surface updated." : formulaInput.StatusMessage;
        }

        private void UpdateMode()
        {
            Mode? observed = marker != null && marker.TryGetFreeHand(out XRHand hand) ? ReadMode(hand) : null;
            if (pendingMode != observed)
            {
                pendingMode = observed;
                pendingSince = Time.unscaledTime;
            }
            if (observed.HasValue && mode != observed.Value && Time.unscaledTime - pendingSince >= 0.20f)
            {
                mode = observed.Value;
                active = null;
                cursorTouching = false;
            }
        }

        private static Mode? ReadMode(XRHand hand)
        {
            if (!TryExtension(hand, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexTip, out float index) ||
                !TryExtension(hand, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleTip, out float middle) ||
                !TryExtension(hand, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingTip, out float ring) ||
                !TryExtension(hand, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleTip, out float little))
                return null;

            if (middle > .82f && ring > .82f && little > .82f &&
                hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumb) &&
                hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose fingertip) &&
                Vector3.Distance(thumb.position, fingertip.position) <= .024f)
                return Mode.Write;

            if (index <= .82f || ring >= .68f || little >= .68f) return null;
            if (middle > .82f) return Mode.Erase;
            return middle < .68f ? Mode.Cursor : (Mode?)null;
        }

        private static bool TryExtension(XRHand hand, XRHandJointID baseJoint, XRHandJointID middleJoint,
            XRHandJointID tipJoint, out float extension)
        {
            extension = 0f;
            if (!hand.GetJoint(baseJoint).TryGetPose(out Pose start) ||
                !hand.GetJoint(middleJoint).TryGetPose(out Pose middle) ||
                !hand.GetJoint(tipJoint).TryGetPose(out Pose tip)) return false;
            extension = Vector3.Dot((middle.position - start.position).normalized,
                (tip.position - middle.position).normalized);
            return true;
        }

        private bool TryReadCorners(Mesh mesh)
        {
            Vector2[] uv = mesh.uv;
            Vector3[] verts = mesh.vertices;
            Vector3[] normals = mesh.normals;
            int bl = FindCorner(uv, Vector2.zero);
            int br = FindCorner(uv, Vector2.right);
            int tl = FindCorner(uv, Vector2.up);
            if (bl < 0 || br < 0 || tl < 0 || uv.Length != verts.Length) return false;
            bottomLeft = verts[bl];
            bottomRight = verts[br];
            topLeft = verts[tl];
            outward = normals.Length == verts.Length ? normals[bl] :
                Vector3.Cross(bottomRight - bottomLeft, topLeft - bottomLeft).normalized;
            return Vector3.Cross(bottomRight - bottomLeft, topLeft - bottomLeft).sqrMagnitude > 1e-8f;
        }

        private static int FindCorner(Vector2[] uv, Vector2 corner)
        {
            for (int i = 0; i < uv.Length; i++)
                if ((uv[i] - corner).sqrMagnitude < 0.0001f) return i;
            return -1;
        }

        private void GetBoardFrame(out Vector3 origin, out Vector3 x, out Vector3 y, out Vector3 normal)
        {
            origin = transform.TransformPoint(bottomLeft);
            x = transform.TransformPoint(bottomRight) - origin;
            y = transform.TransformPoint(topLeft) - origin;
            normal = Vector3.Cross(x, y).normalized;
            if (Vector3.Dot(normal, transform.TransformVector(outward)) < 0f) normal = -normal;
        }

        private bool TryContact(Vector3 tip, out Vector2 point, out Vector3 position)
        {
            return TryContact(tip, contactDepth, contactDepth, out point, out position);
        }

        /// <summary>
        /// Contact within <paramref name="front"/> metres in front of the board or
        /// <paramref name="back"/> behind it; both grow by 35% while a stroke continues.
        /// </summary>
        private bool TryContact(Vector3 tip, float front, float back, out Vector2 point, out Vector3 position)
        {
            GetBoardFrame(out Vector3 origin, out Vector3 x, out Vector3 y, out Vector3 normal);
            point = BoardPoint(tip - origin, x, y);
            position = origin + x.normalized * point.x + y.normalized * point.y + normal * .002f;
            float scale = active == null ? 1f : 1.35f;
            float depth = Vector3.Dot(tip - origin, normal);
            return depth <= front * scale && depth >= -back * scale &&
                IsWritable(point, x, y, writableWidth);
        }

        public static bool TryProjectRay(Ray ray, float maxDistance, Vector3 origin, Vector3 x,
            Vector3 y, Vector3 normal, float writableWidth, out Vector2 point, out float distance)
        {
            point = default;
            distance = 0f;
            if (Vector3.Dot(ray.direction, normal) >= -.001f ||
                !new Plane(normal, origin).Raycast(ray, out distance) || distance > maxDistance)
                return false;
            point = BoardPoint(ray.GetPoint(distance) - origin, x, y);
            return IsWritable(point, x, y, writableWidth);
        }

        private static Vector2 BoardPoint(Vector3 offset, Vector3 x, Vector3 y) =>
            new Vector2(Vector3.Dot(offset, x.normalized), Vector3.Dot(offset, y.normalized));

        private static bool IsWritable(Vector2 point, Vector3 x, Vector3 y, float width) =>
            point.x >= 0f && point.y >= 0f && point.x <= x.magnitude * width && point.y <= y.magnitude;

        private LineRenderer CreateLine()
        {
            if (inkMaterial == null) return null;
            var obj = new GameObject("Whiteboard stroke");
            obj.transform.SetParent(transform, false);
            var line = obj.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = inkMaterial;
            line.widthMultiplier = 0.007f;
            line.numCapVertices = 3;
            line.startColor = line.endColor = new Color(0.02f, 0.04f, 0.09f);
            return line;
        }

        private void EraseAt(Vector2 point)
        {
            const float radius = 0.025f;
            for (int i = strokes.Count - 1; i >= 0; i--)
            {
                List<Vector2> stroke = strokes[i];
                for (int j = 0; j < stroke.Count; j++)
                {
                    Vector2 start = stroke[j];
                    Vector2 segment = j + 1 < stroke.Count ? stroke[j + 1] - start : Vector2.zero;
                    float length = segment.sqrMagnitude;
                    float t = length > 0 ? Mathf.Clamp01(Vector2.Dot(point - start, segment) / length) : 0f;
                    if ((point - start - t * segment).sqrMagnitude > radius * radius) continue;
                    RemoveStroke(i);
                    return;
                }
            }
        }

        private void RemoveStroke(int index)
        {
            active = null;
            if (lines[index] != null) Destroy(lines[index].gameObject);
            lines.RemoveAt(index);
            strokes.RemoveAt(index);
            Revision++;
        }

        private void OnDisable() => active = null;
    }
}
