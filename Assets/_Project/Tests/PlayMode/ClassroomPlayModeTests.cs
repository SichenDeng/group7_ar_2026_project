using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ARFunctionLab.Tests
{
    public class ClassroomPlayModeTests
    {
        [UnitySetUp]
        public IEnumerator LoadDesktopScene()
        {
            if (Application.platform == RuntimePlatform.Android)
                Assert.Ignore("These tests exercise the desktop classroom and mock pen input.");

            yield return SceneManager.LoadSceneAsync("SurfaceDemo", LoadSceneMode.Single);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ClassroomBindsMarkerAndKeepsCameraInside()
        {
            var marker = Object.FindFirstObjectByType<ThreeFingerPenGrab>();
            var board = Object.FindFirstObjectByType<WhiteboardInk>();
            Assert.That(marker, Is.Not.Null);
            Assert.That(board, Is.Not.Null);
            Assert.That(board.name, Is.EqualTo("WritingSurface"));
            Assert.That(board.enabled, Is.True);
            Assert.That(marker.enabled, Is.True);
            Assert.That(marker.PenTip.name, Is.EqualTo("PenTip"));
            Assert.That(marker.PenTip.IsChildOf(marker.transform), Is.True);

            var room = GameObject.Find("Classroom");
            Assert.That(room, Is.Not.Null);
            var anchors = room.GetComponentsInChildren<Transform>();
            Vector3 low = anchors.Single(t => t.name == "RoomInteriorMin").position;
            Vector3 high = anchors.Single(t => t.name == "RoomInteriorMax").position;
            var bounds = new Bounds((low + high) * .5f, Vector3.Max(low, high) - Vector3.Min(low, high));
            Vector3 formula = anchors.Single(t => t.name == "FormulaPanelAnchor").position;
            Vector3 surface = anchors.Single(t => t.name == "SurfaceAnchor").position;
            Assert.That(formula.x, Is.LessThan(surface.x));

            Camera camera = Camera.main;
            Assert.That(camera, Is.Not.Null);
            Assert.That(bounds.Contains(camera.transform.position), Is.True);
            camera.transform.position = bounds.max + Vector3.one;
            yield return null;
            yield return null;
            Assert.That(Vector3.Distance(camera.transform.position, bounds.max - Vector3.one * .24f),
                Is.LessThan(.001f));
        }

        [Test]
        public void RecognizePreviewsBeforePlottingNewSurface()
        {
            var plotter = Object.FindFirstObjectByType<SurfacePlotter>();
            var app = Object.FindFirstObjectByType<LabBootstrap>();
            Assert.That(plotter, Is.Not.Null);
            Assert.That(app.InputUI, Is.Not.Null);
            ParsedFormula original = plotter.CurrentFormula;
            Assert.That(original, Is.Not.Null);

            FindButton("Open handwriting").onClick.Invoke();
            var pad = Object.FindFirstObjectByType<HandwritingPad>();
            Assert.That(pad, Is.Not.Null);
            pad.BeginStroke(new Vector2(4, -12));
            pad.AppendPoint(new Vector2(44, -52));
            pad.EndStroke();
            pad.BeginStroke(new Vector2(4, -52));
            pad.AppendPoint(new Vector2(44, -12));
            pad.EndStroke();

            FindButton("Recognize ink").onClick.Invoke();
            Assert.That(app.InputUI.Editor.Document.TryExport(out string source, out _), Is.True);
            Assert.That(source, Is.EqualTo("x"));
            Assert.That(plotter.CurrentFormula, Is.SameAs(original));

            Button plot = FindButton("Plot recognized equation");
            Assert.That(plot.interactable, Is.True);
            plot.onClick.Invoke();
            Assert.That(plotter.CurrentFormula, Is.Not.SameAs(original));
            Assert.That(plotter.CurrentFormula.TryEvaluate(2, 3, null, out double z, out _), Is.True);
            Assert.That(z, Is.EqualTo(2));
        }

        private static Button FindButton(string name)
        {
            return Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(button => button.name == name);
        }
    }
}
