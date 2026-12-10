using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ARFunctionLab.Tests
{
    public class SpatialPanelDragHandleTests
    {
        [Test]
        public void GrabFollowsOwningRayOnPanelPlaneAndStopsOnRelease()
        {
            var root = new GameObject("Panel", typeof(RectTransform));
            var grip = new GameObject("Grip", typeof(RectTransform), typeof(Image));
            try
            {
                grip.transform.SetParent(root.transform, false);
                root.transform.position = new Vector3(-1, 1.4f, 2);
                var handle = grip.AddComponent<SpatialPanelDragHandle>();
                handle.Initialize((RectTransform)root.transform, grip.GetComponent<Image>(), null);

                var pointer = MakePointer(-1, 1);
                handle.OnPointerDown(pointer);
                SetRay(pointer, -.4f, 1.3f);
                handle.OnDrag(pointer);
                Assert.That(Vector3.Distance(root.transform.position, new Vector3(-.4f, 1.7f, 2)),
                    Is.LessThan(.0001f));

                handle.OnDrag(MakePointer(.8f, 2));
                Assert.That(root.transform.position.x, Is.EqualTo(-.4f).Within(.0001f));

                handle.OnPointerUp(pointer);
                SetRay(pointer, .5f, 1);
                handle.OnDrag(pointer);
                Assert.That(root.transform.position.x, Is.EqualTo(-.4f).Within(.0001f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SeparateHandleMovesGraphWithoutRotatingOrResizingIt()
        {
            var graph = new GameObject("Graph");
            var grip = new GameObject("Grip", typeof(RectTransform), typeof(Image));
            try
            {
                graph.transform.position = new Vector3(.7f, 1.5f, 2);
                graph.transform.rotation = Quaternion.Euler(0, 50, 0);
                graph.transform.localScale = Vector3.one * .75f;
                grip.transform.position = new Vector3(.7f, 1f, 1.9f);
                var handle = grip.AddComponent<SpatialPanelDragHandle>();
                handle.Initialize(graph.transform, grip.GetComponent<Image>(), null);

                var pointer = MakePointer(.7f, 1f);
                handle.OnPointerDown(pointer);
                SetRay(pointer, 1f, 1.2f);
                handle.OnDrag(pointer);

                Assert.That(Vector3.Distance(graph.transform.position, new Vector3(1f, 1.7f, 2)),
                    Is.LessThan(.0001f));
                Assert.That(Quaternion.Angle(graph.transform.rotation, Quaternion.Euler(0, 50, 0)),
                    Is.LessThan(.001f));
                Assert.That(graph.transform.localScale, Is.EqualTo(Vector3.one * .75f));
            }
            finally
            {
                Object.DestroyImmediate(grip);
                Object.DestroyImmediate(graph);
            }
        }

        private static TrackedDeviceEventData MakePointer(float x, float y)
        {
            var pointer = new TrackedDeviceEventData(null)
            {
                button = PointerEventData.InputButton.Left
            };
            SetRay(pointer, x, y);
            return pointer;
        }

        private static void SetRay(TrackedDeviceEventData pointer, float x, float y)
        {
            pointer.rayPoints = new List<Vector3> { new Vector3(x, y, 0), new Vector3(x, y, 4) };
        }
    }
}
