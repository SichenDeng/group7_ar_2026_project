using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ARFunctionLab
{
    public sealed class HandwritingPad : MaskableGraphic, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IDragHandler
    {
        private const int MaxPointsPerStroke = 160;
        private readonly List<List<Vector2>> strokes = new List<List<Vector2>>();
        private List<Vector2> activeStroke;
        private int? pointerId;

        public IReadOnlyList<List<Vector2>> Strokes => strokes;
        public event Action InkChanged;

        public void ClearInk()
        {
            strokes.Clear();
            EndStroke();
            SetVerticesDirty();
            InkChanged?.Invoke();
        }

        public void UndoStroke()
        {
            EndStroke();
            if (strokes.Count == 0) return;
            strokes.RemoveAt(strokes.Count - 1);
            SetVerticesDirty();
            InkChanged?.Invoke();
        }

        public void BeginStroke(Vector2 point)
        {
            if (strokes.Count >= HandwrittenFormula.MaxStrokes) return;
            activeStroke = new List<Vector2> { point };
            strokes.Add(activeStroke);
            SetVerticesDirty();
            InkChanged?.Invoke();
        }

        public void AppendPoint(Vector2 point)
        {
            if (activeStroke == null || activeStroke.Count == MaxPointsPerStroke ||
                (point - activeStroke[activeStroke.Count - 1]).sqrMagnitude < 1f) return;
            activeStroke.Add(point);
            SetVerticesDirty();
            InkChanged?.Invoke();
        }

        public void EndStroke()
        {
            activeStroke = null;
            pointerId = null;
        }

        public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (pointerId.HasValue || eventData.button != PointerEventData.InputButton.Left ||
                !TryGetLocalPoint(eventData, out Vector2 point)) return;
            BeginStroke(point);
            pointerId = eventData.pointerId;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (pointerId != eventData.pointerId) return;
            if (TryGetLocalPoint(eventData, out Vector2 point)) AppendPoint(point);
            else EndStroke();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (pointerId == eventData.pointerId) EndStroke();
        }

        protected override void OnDisable()
        {
            EndStroke();
            base.OnDisable();
        }

        private bool TryGetLocalPoint(PointerEventData eventData, out Vector2 point)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,
                eventData.position, eventData.pressEventCamera, out point) && rectTransform.rect.Contains(point);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            const float radius = 2f;
            foreach (List<Vector2> stroke in strokes)
            {
                Vector2 start = stroke[0];
                Quad(mesh, start + new Vector2(-radius, -radius), start + new Vector2(-radius, radius),
                    start + new Vector2(radius, radius), start + new Vector2(radius, -radius));
                for (int i = 1; i < stroke.Count; i++)
                {
                    Vector2 end = stroke[i];
                    Vector2 delta = end - start;
                    Vector2 side = new Vector2(-delta.y, delta.x).normalized * radius;
                    Quad(mesh, start - side, start + side, end + side, end - side);
                    start = end;
                }
            }
        }

        private void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            int index = mesh.currentVertCount;
            if (index + 4 >= 65000) return;
            mesh.AddVert(a, color, Vector2.zero);
            mesh.AddVert(b, color, Vector2.zero);
            mesh.AddVert(c, color, Vector2.zero);
            mesh.AddVert(d, color, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
