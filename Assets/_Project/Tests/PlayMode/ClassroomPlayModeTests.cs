using System.Collections;
using System.Collections.Generic;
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
            app.InputUI.CloudRecognizer = null;

            FindButton("Open handwriting").onClick.Invoke();
            var pad = Object.FindFirstObjectByType<HandwritingPad>();
            Assert.That(pad, Is.Not.Null);
            WriteXSquaredMinusYSquared(pad);

            FindButton("Recognize ink").onClick.Invoke();
            Assert.That(app.InputUI.Editor.Document.TryExport(out string source, out _), Is.True);
            Assert.That(source, Is.EqualTo("x^2-y^2"));
            Assert.That(plotter.CurrentFormula, Is.SameAs(original));

            Button plot = FindButton("Plot recognized equation");
            Assert.That(plot.interactable, Is.True);
            plot.onClick.Invoke();
            Assert.That(plotter.CurrentFormula, Is.Not.SameAs(original));
            Assert.That(plotter.CurrentFormula.TryEvaluate(2, 3, null, out double z, out _), Is.True);
            Assert.That(z, Is.EqualTo(-5));
        }

        [UnityTest]
        public IEnumerator HandwritingPadHasRequiredCanvasRenderer()
        {
            FindButton("Open handwriting").onClick.Invoke();
            var pad = Object.FindFirstObjectByType<HandwritingPad>();

            Assert.That(pad, Is.Not.Null);
            Assert.That(pad.GetComponent<CanvasRenderer>(), Is.Not.Null);
            pad.BeginStroke(Vector2.zero);
            pad.AppendPoint(new Vector2(40, 40));
            pad.EndStroke();
            yield return null;
        }

        [Test]
        public void OnlineRecognitionPreviewsConvertedLatex()
        {
            var plotter = Object.FindFirstObjectByType<SurfacePlotter>();
            var app = Object.FindFirstObjectByType<LabBootstrap>();
            ParsedFormula original = plotter.CurrentFormula;
            var cloud = new FakeCloud(true, "z=\\frac{x}{2}+\\sqrt{y}");
            app.InputUI.CloudRecognizer = cloud;

            FindButton("Open handwriting").onClick.Invoke();
            var pad = Object.FindFirstObjectByType<HandwritingPad>();
            WriteStroke(pad, 0, 0, 0, 40, 40);
            FindButton("Recognize ink").onClick.Invoke();

            Assert.That(cloud.Calls, Is.EqualTo(1));
            Assert.That(cloud.StrokeCount, Is.EqualTo(1));
            Assert.That(plotter.CurrentFormula, Is.SameAs(original));
            Button plot = FindButton("Plot recognized equation");
            Assert.That(plot.interactable, Is.True);
            plot.onClick.Invoke();
            Assert.That(plotter.CurrentFormula.TryEvaluate(4, 9, null, out double z, out _), Is.True);
            Assert.That(z, Is.EqualTo(5).Within(1e-12));
        }

        [Test]
        public void OfflineRecognizerTakesOverWhenOnlineFails()
        {
            var app = Object.FindFirstObjectByType<LabBootstrap>();
            app.InputUI.CloudRecognizer = new FakeCloud(false, "No network connection for online recognition.");

            FindButton("Open handwriting").onClick.Invoke();
            var pad = Object.FindFirstObjectByType<HandwritingPad>();
            WriteXSquaredMinusYSquared(pad);
            FindButton("Recognize ink").onClick.Invoke();

            Assert.That(app.InputUI.Editor.Document.TryExport(out string source, out _), Is.True);
            Assert.That(source, Is.EqualTo("x^2-y^2"));
            Assert.That(FindButton("Plot recognized equation").interactable, Is.True);
        }

        [Test]
        public void OnlineReadingThatCannotPlotKeepsPlotDisabled()
        {
            var app = Object.FindFirstObjectByType<LabBootstrap>();
            app.InputUI.CloudRecognizer = new FakeCloud(true, "\\int x");

            FindButton("Open handwriting").onClick.Invoke();
            var pad = Object.FindFirstObjectByType<HandwritingPad>();
            WriteStroke(pad, 0, 0, 0, 40, 40);
            FindButton("Recognize ink").onClick.Invoke();

            Assert.That(FindButton("Plot recognized equation").interactable, Is.False);
        }

        [Test]
        public void RecognizedInkWithoutPrefixKeepsTheChosenOutputAxis()
        {
            var plotter = Object.FindFirstObjectByType<SurfacePlotter>();
            var app = Object.FindFirstObjectByType<LabBootstrap>();
            app.InputUI.CycleOutputAxisKeepingFormula(); // z -> y
            app.InputUI.CycleOutputAxisKeepingFormula(); // y -> x
            Assert.That(app.InputUI.OutputAxis, Is.EqualTo(SurfaceAxis.X));
            // A right side in y and z is only valid for x = f(y,z); it must not be checked as z = ...
            app.InputUI.CloudRecognizer = new FakeCloud(true, "\\sin\\left(z\\right)+y");

            FindButton("Open handwriting").onClick.Invoke();
            var pad = Object.FindFirstObjectByType<HandwritingPad>();
            WriteStroke(pad, 0, 0, 0, 40, 40);
            FindButton("Recognize ink").onClick.Invoke();

            Assert.That(app.InputUI.OutputAxis, Is.EqualTo(SurfaceAxis.X));
            Assert.That(app.InputUI.Editor.Document.TryExport(out string source, out _), Is.True);
            Assert.That(source, Is.EqualTo("sin(z)+y"));
            Button plot = FindButton("Plot recognized equation");
            Assert.That(plot.interactable, Is.True);
            plot.onClick.Invoke();
            Assert.That(plotter.CurrentFormula.DependentAxis, Is.EqualTo(SurfaceAxis.X));
        }

        [Test]
        public void SwitchingTheAxisKeepsTheFormulaBeingEdited()
        {
            var app = Object.FindFirstObjectByType<LabBootstrap>();
            app.InputUI.Editor.ReplaceText("x+z");
            int changes = 0;
            app.InputUI.OutputAxisChanged += () => changes++;
            app.InputUI.CycleOutputAxisKeepingFormula();
            Assert.That(app.InputUI.OutputAxis, Is.EqualTo(SurfaceAxis.Y));
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(app.InputUI.Editor.Document.TryExport(out string source, out _), Is.True);
            Assert.That(source, Is.EqualTo("x+z"));
            app.InputUI.Generate();
            var plotter = Object.FindFirstObjectByType<SurfacePlotter>();
            Assert.That(plotter.CurrentFormula.DependentAxis, Is.EqualTo(SurfaceAxis.Y));
            Assert.That(plotter.CurrentFormula.TryEvaluate(1, 0, 2, null, out double value, out _), Is.True);
            Assert.That(value, Is.EqualTo(3).Within(1e-12));
        }

        [Test]
        public void KeyboardVariablesFollowTheOutputAxisAndClearEmptiesTheFormula()
        {
            var app = Object.FindFirstObjectByType<LabBootstrap>();
            System.Func<string, bool> hasKey = name =>
                System.Array.Exists(
                    app.InputUI.Keyboard.GetComponentsInChildren<UnityEngine.UI.Button>(false),
                    button => button.name == "Key " + name);
            Assert.That(app.InputUI.OutputAxis, Is.EqualTo(SurfaceAxis.Z));
            Assert.That(hasKey("x") && hasKey("y") && !hasKey("z"), Is.True);
            app.InputUI.CycleOutputAxisKeepingFormula();
            app.InputUI.CycleOutputAxisKeepingFormula();
            Assert.That(app.InputUI.OutputAxis, Is.EqualTo(SurfaceAxis.X));
            Assert.That(hasKey("y") && hasKey("z") && !hasKey("x"), Is.True, "x = f(y, z) needs a z key");

            app.InputUI.Editor.ReplaceText("z^2+y");
            var clear = System.Array.Find(
                app.InputUI.GetComponentsInChildren<UnityEngine.UI.Button>(false),
                button => button.name == "Clear formula");
            Assert.That(clear, Is.Not.Null);
            clear.onClick.Invoke();
            bool exported = app.InputUI.Editor.Document.TryExport(out string source, out _);
            Assert.That(!exported || source == "", Is.True, "the field should be empty, not " + source);
            app.InputUI.Editor.Undo();
            Assert.That(app.InputUI.Editor.Document.TryExport(out source, out _), Is.True);
            Assert.That(source, Is.EqualTo("z^2+y"), "Undo brings a cleared formula back");
        }

        private sealed class FakeCloud : IMathInkRecognizer
        {
            private readonly bool ok;
            private readonly string text;
            public int Calls;
            public int StrokeCount;

            public FakeCloud(bool ok, string text)
            {
                this.ok = ok;
                this.text = text;
            }

            public void Recognize(IReadOnlyList<List<Vector2>> strokes, System.Action<bool, string> done)
            {
                Calls++;
                StrokeCount = strokes.Count;
                done(ok, text);
            }
        }

        private static void WriteXSquaredMinusYSquared(HandwritingPad pad)
        {
            WriteStroke(pad, 0, 0, 40, 40, 40, 0, 0, 40, 0); // z
            WriteStroke(pad, 60, 0, 22, 40, 22); // upper equals line
            WriteStroke(pad, 120, 0, 40, 40, 0); // first x stroke
            WriteStroke(pad, 60, 0, 2, 40, 2); // lower equals line, added later
            WriteStroke(pad, 120, 0, 0, 40, 40); // second x stroke
            WriteStroke(pad, 167, 0, 47, 7, 52, 16, 52, 21, 46, 16, 41, 0, 26, 21, 26);
            WriteStroke(pad, 210, 0, 20, 40, 20);
            WriteStroke(pad, 270, 0, 40, 10, 20, 20, 10);
            WriteStroke(pad, 270, 40, 40, 20, 10, 10, -10);
            WriteStroke(pad, 316, 0, 50, 7, 55, 17, 55, 22, 49, 17, 44, 0, 28, 22, 28);
        }

        private static void WriteStroke(HandwritingPad pad, float offset, params float[] points)
        {
            pad.BeginStroke(new Vector2(offset + points[0], points[1] - 110));
            for (int i = 2; i < points.Length; i += 2)
                pad.AppendPoint(new Vector2(offset + points[i], points[i + 1] - 110));
            pad.EndStroke();
        }

        private static Button FindButton(string name)
        {
            return Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(button => button.name == name);
        }
    }
}
