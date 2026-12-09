using UnityEngine;
using UnityEngine.XR;

namespace ARFunctionLab
{
    [DefaultExecutionOrder(-100)]
    public sealed class ClassroomCameraBoundary : MonoBehaviour
    {
        private const float WallClearance = 0.24f;
        private Camera view;
        private Transform trackingRoot;
        private Bounds interior;
        private Vector3 startPosition;
        private bool placed;
        private bool trackedView;

        internal void Initialize(Camera camera, Bounds bounds, Vector3 start, Transform xrOrigin)
        {
            view = camera;
            trackingRoot = xrOrigin == null ? camera.transform : xrOrigin;
            trackedView = xrOrigin != null;
            interior = bounds;
            startPosition = start;
            placed = xrOrigin == null;
        }

        private void OnEnable() => Application.onBeforeRender += BeforeRender;
        private void OnDisable() => Application.onBeforeRender -= BeforeRender;

        private void LateUpdate() => ConstrainView();

        [BeforeRenderOrder(10000)]
        private void BeforeRender() => ConstrainView();

        private void ConstrainView()
        {
            if (view == null || trackingRoot == null) return;
            if (!placed)
            {
                InputDevice head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                if (head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && tracked)
                    PlaceTrackedView();
            }

            // Moving the whole origin retains the tracked relationship between the head and hands.
            Vector3 current = view.transform.position;
            trackingRoot.position += KeepInside(interior, current, WallClearance) - current;
        }

        private void PlaceTrackedView()
        {
            Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
            if (forward.sqrMagnitude > 0.001f)
                trackingRoot.RotateAround(view.transform.position, Vector3.up, Vector3.SignedAngle(forward, Vector3.forward, Vector3.up));

            Vector3 offset = startPosition - view.transform.position;
            offset.y = 0f;
            trackingRoot.position += offset;
            placed = true;
        }

        public static Vector3 KeepInside(Bounds room, Vector3 eye, float clearance)
        {
            Vector3 margin = Vector3.Min(Vector3.one * Mathf.Max(0f, clearance), room.extents);
            Vector3 min = room.min + margin;
            Vector3 max = room.max - margin;
            return new Vector3(Mathf.Clamp(eye.x, min.x, max.x),
                Mathf.Clamp(eye.y, min.y, max.y), Mathf.Clamp(eye.z, min.z, max.z));
        }
    }
}
