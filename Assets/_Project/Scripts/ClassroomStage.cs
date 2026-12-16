using UnityEngine;

namespace ARFunctionLab
{
    internal sealed class ClassroomStage
    {
        public readonly Bounds Interior;
        public readonly Vector3 PlayerStart;
        public readonly Vector3 FormulaPosition;
        public readonly Vector3 SurfacePosition;
        public readonly WhiteboardInk Ink;
        private readonly Renderer[] background;
        private readonly GameObject[] board;

        /// <summary>True while the room is hidden so passthrough shows the real surroundings.</summary>
        public bool ShowsRealBackground { get; private set; }

        /// <summary>False while the whiteboard, tray, pen and ink are hidden in the real room.</summary>
        public bool ShowsBoard { get; private set; } = true;

        /// <summary>Parts kept in both modes: the board you write on, its tray and the pen.</summary>
        private static readonly string[] KeptRoots = { "Whiteboard", "MarkerTray", "WhiteboardMarker", "WritingSurface" };

        private ClassroomStage(Bounds interior, Transform start, Transform formula, Transform surface, WhiteboardInk ink,
            Transform room)
        {
            Interior = interior;
            PlayerStart = start.position;
            FormulaPosition = formula.position;
            SurfacePosition = surface.position;
            Ink = ink;
            var hidden = new System.Collections.Generic.List<Renderer>();
            foreach (Renderer renderer in room.GetComponentsInChildren<Renderer>(true))
                if (!IsKept(renderer.transform, room)) hidden.Add(renderer);
            background = hidden.ToArray();
            var boardRoots = new System.Collections.Generic.List<GameObject>();
            foreach (Transform part in room.GetComponentsInChildren<Transform>(true))
                if (System.Array.IndexOf(KeptRoots, part.name) >= 0
                    && (part.parent == null || !IsKept(part.parent, room)))
                    boardRoots.Add(part.gameObject);
            board = boardRoots.ToArray();
        }

        /// <summary>
        /// Hides or shows the whiteboard with its tray, pen and strokes. A held pen goes back to
        /// the tray when it is hidden, and the strokes stay so they return with the board.
        /// </summary>
        public void SetBoardVisible(bool visible)
        {
            ShowsBoard = visible;
            foreach (GameObject part in board)
                if (part != null) part.SetActive(visible);
        }

        /// <summary>
        /// Hides the classroom architecture and furniture so the camera's passthrough shows the real
        /// room, or shows them again. The whiteboard, tray and pen stay so writing still works.
        /// </summary>
        public void SetRealBackground(bool real)
        {
            ShowsRealBackground = real;
            foreach (Renderer renderer in background)
                if (renderer != null) renderer.enabled = !real;
        }

        private static bool IsKept(Transform part, Transform room)
        {
            for (Transform t = part; t != null && t != room; t = t.parent)
                if (System.Array.IndexOf(KeptRoots, t.name) >= 0) return true;
            return false;
        }

        public static ClassroomStage Load(Material inkMaterial)
        {
            GameObject model = Resources.Load<GameObject>("Classroom");
            if (model == null)
            {
                Debug.LogError("The exported Classroom model is missing.");
                return null;
            }

            GameObject room = Object.Instantiate(model);
            room.name = "Classroom";
            room.SetActive(false);
            Transform[] parts = room.GetComponentsInChildren<Transform>(true);
            Transform center = Find(parts, "RoomCenter");
            Transform up = Find(parts, "RoomUp");
            Transform forward = Find(parts, "RoomForward");
            Transform low = Find(parts, "RoomInteriorMin");
            Transform high = Find(parts, "RoomInteriorMax");
            Transform start = Find(parts, "PlayerStart");
            Transform formula = Find(parts, "FormulaPanelAnchor");
            Transform surface = Find(parts, "SurfaceAnchor");
            Transform pen = Find(parts, "WhiteboardMarker");
            Transform grip = Find(parts, "GripPoint");
            Transform tip = Find(parts, "PenTip");
            Transform board = Find(parts, "WritingSurface");
            if (center == null || up == null || forward == null || low == null || high == null ||
                start == null || formula == null || surface == null || pen == null || grip == null ||
                tip == null || board == null || !grip.IsChildOf(pen) || !tip.IsChildOf(pen) ||
                board.GetComponent<MeshFilter>() == null)
            {
                Debug.LogError("Classroom export is missing a room anchor, WritingSurface, or marker binding.", room);
                Object.Destroy(room);
                return null;
            }

            Vector3 upAxis = (up.position - center.position).normalized;
            Vector3 forwardAxis = Vector3.ProjectOnPlane(forward.position - center.position, upAxis).normalized;
            room.transform.rotation = Quaternion.Inverse(Quaternion.LookRotation(forwardAxis, upAxis)) * room.transform.rotation;
            room.transform.position -= center.position;

            Vector3 min = Vector3.Min(low.position, high.position);
            Vector3 max = Vector3.Max(low.position, high.position);
            Bounds bounds = new Bounds((min + max) * 0.5f, max - min);
            if (bounds.size.x < 2f || bounds.size.y < 2f || bounds.size.z < 2f)
            {
                Debug.LogError("Classroom interior is too small. Check the FBX import scale and anchor positions.", room);
                Object.Destroy(room);
                return null;
            }

            var marker = pen.gameObject.AddComponent<ThreeFingerPenGrab>();
            marker.Bind(grip, tip);
            var ink = board.gameObject.AddComponent<WhiteboardInk>();
            ink.Bind(marker, inkMaterial);
            room.SetActive(true);
            return new ClassroomStage(bounds, start, formula, surface, ink, room.transform);
        }

        private static Transform Find(Transform[] parts, string name)
        {
            foreach (Transform part in parts)
                if (part.name == name) return part;
            return null;
        }
    }
}
