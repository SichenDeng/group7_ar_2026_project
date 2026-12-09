using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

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

        private readonly List<List<Vector2>> strokes = new List<List<Vector2>>();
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
        public string CurrentMode => mode.ToString();

        public IReadOnlyList<List<Vector2>> Strokes => strokes;
        public int Revision { get; private set; }

        internal void Bind(ThreeFingerPenGrab pen, Material material)
        {
            marker = pen;
            inkMaterial = material;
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
            if (marker == null || !marker.IsHeld || !marker.HasTrackedGrip || marker.PenTip == null ||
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

        private bool TryContact(Vector3 tip, out Vector2 point, out Vector3 position)
        {
            Vector3 origin = transform.TransformPoint(bottomLeft);
            Vector3 x = transform.TransformPoint(bottomRight) - origin;
            Vector3 y = transform.TransformPoint(topLeft) - origin;
            Vector3 normal = Vector3.Cross(x, y).normalized;
            if (Vector3.Dot(normal, transform.TransformVector(outward)) < 0f) normal = -normal;
            Vector3 offset = tip - origin;
            float u = Vector3.Dot(offset, x.normalized);
            float v = Vector3.Dot(offset, y.normalized);
            point = new Vector2(u, v);
            position = origin + x.normalized * u + y.normalized * v + normal * 0.002f;
            float depth = active == null ? contactDepth : contactDepth * 1.35f;
            return Mathf.Abs(Vector3.Dot(offset, normal)) <= depth &&
                u >= 0f && v >= 0f && u <= x.magnitude * writableWidth && v <= y.magnitude;
        }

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
