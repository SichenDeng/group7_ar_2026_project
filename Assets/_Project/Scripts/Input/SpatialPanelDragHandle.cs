using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ARFunctionLab
{
    public sealed class SpatialPanelDragHandle : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IDragHandler, IEndDragHandler
    {
        private static SpatialPanelDragHandle activeHandle;
        public static bool IsDragging => activeHandle != null;

        private Transform target;
        private Graphic bar;
        private Bounds? room;
        private TrackedDeviceEventData pointer;
        private Plane dragPlane;
        private Vector3 grabOffset;
        private Vector3 inset;
        private Color idleColor;
        private bool allowDepth;
        private Vector3 initialRayOrigin;

        public void Initialize(Transform target, Graphic indicator, Bounds? interior, bool moveInDepth = false)
        {
            this.target = target;
            bar = indicator;
            room = interior;
            idleColor = bar.color;
            allowDepth = moveInDepth;
        }

        internal static RectTransform Create(RectTransform parent, Transform target, Bounds? interior,
            float x, float y, bool moveInDepth = false)
        {
            RectTransform area = UIFactory.Rect("Grab handle", parent, x, y, 208, 48);
            area.gameObject.AddComponent<Image>().color = Color.clear;
            Image bar = UIFactory.Panel("Grab bar", area, 32, 20, 144, 8, UIFactory.Accent);
            UIFactory.Round(bar);
            bar.raycastTarget = false;
            area.gameObject.AddComponent<SpatialPanelDragHandle>().Initialize(target, bar, interior, moveInDepth);
            return area;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (IsDragging || target == null || eventData.button != PointerEventData.InputButton.Left ||
                !(eventData is TrackedDeviceEventData tracked)) return;

            dragPlane = new Plane(transform.forward, transform.position);
            if (!TryGetPoint(tracked, dragPlane, out Vector3 point)) return;

            grabOffset = target.position - point;
            initialRayOrigin = tracked.rayPoints[0];
            inset = Vector3.one * 0.12f;
            if (target is RectTransform rect)
                inset += Abs(rect.TransformVector(Vector3.right * rect.rect.width * .5f)) +
                    Abs(rect.TransformVector(Vector3.up * rect.rect.height * .5f));
            pointer = tracked;
            activeHandle = this;
            bar.color = Color.white;
        }

        public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData == pointer) FollowPointer();
        }

        private void LateUpdate()
        {
            if (pointer == null) return;
            if (pointer.pointerPress != gameObject)
            {
                EndGrab();
                return;
            }

            // XRI keeps the ray up to date even on frames when it hits no UI and emits no Drag.
            FollowPointer();
        }

        private void FollowPointer()
        {
            if (pointer.rayPoints == null || pointer.rayPoints.Count < 2) return;
            Plane plane = dragPlane;
            if (allowDepth) plane.distance -= Vector3.Dot(pointer.rayPoints[0] - initialRayOrigin, dragPlane.normal);
            if (!TryGetPoint(pointer, plane, out Vector3 point)) return;
            Vector3 position = point + grabOffset;
            if (room.HasValue)
            {
                Bounds bounds = room.Value;
                Vector3 margin = Vector3.Min(inset, bounds.extents);
                position.x = Mathf.Clamp(position.x, bounds.min.x + margin.x, bounds.max.x - margin.x);
                position.y = Mathf.Clamp(position.y, bounds.min.y + margin.y, bounds.max.y - margin.y);
                position.z = Mathf.Clamp(position.z, bounds.min.z + margin.z, bounds.max.z - margin.z);
            }
            target.position = position;
        }

        private static bool TryGetPoint(TrackedDeviceEventData tracked, Plane plane, out Vector3 point)
        {
            point = default;
            var points = tracked.rayPoints;
            if (points == null || points.Count < 2) return false;
            for (int i = 1; i < points.Count; i++)
            {
                Vector3 segment = points[i] - points[i - 1];
                if (segment.sqrMagnitude < 0.000001f) continue;
                var ray = new Ray(points[i - 1], segment.normalized);
                if (plane.Raycast(ray, out float distance) && distance <= segment.magnitude + 0.001f)
                {
                    point = ray.GetPoint(distance);
                    return true;
                }
            }
            return false;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData == pointer) EndGrab();
        }

        public void OnEndDrag(PointerEventData eventData) => OnPointerUp(eventData);

        private void OnDisable()
        {
            if (pointer != null) EndGrab();
        }

        private void EndGrab()
        {
            pointer = null;
            activeHandle = null;
            bar.color = idleColor;
        }

        private static Vector3 Abs(Vector3 value)
        {
            return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
        }
    }
}
