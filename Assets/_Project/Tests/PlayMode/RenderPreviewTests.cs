using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ARFunctionLab.Tests
{
    /// <summary>Local visual check only: renders sample surfaces to PNG. Not committed.</summary>
    public class RenderPreviewTests
    {
        private static readonly string[] Formulas =
        {
            "z=tan(x)", "z=log10(x)", "z=x^2-y^2", "z=sqrt(16-x^2-y^2)", "z=tan(x*y)", "z=tan(x)+tan(y)",
            "z=3sqrt(1-x^2/64-y^2/16)", "z=sin(x)cos(y)", "z=sqrt(16-x^2-y^2)", "z=1/x", "z=sin(x)+cos(y)"
        };

        [UnityTest]
        public IEnumerator RenderSurfaces()
        {
            yield return SceneManager.LoadSceneAsync("SurfaceDemo", LoadSceneMode.Single);
            yield return null;
            var plotter = Object.FindFirstObjectByType<SurfacePlotter>();
            var app = Object.FindFirstObjectByType<LabBootstrap>();
            string folder = System.Environment.GetEnvironmentVariable("RENDER_OUT") ?? Path.GetTempPath();
            Directory.CreateDirectory(folder);
            var cameraObject = new GameObject("Preview camera", typeof(Camera));
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.white;
            camera.fieldOfView = 50;
            camera.nearClipPlane = .02f;
            var texture = new RenderTexture(1200, 900, 24);
            camera.targetTexture = texture;
            Transform graph = GameObject.Find("GraphRoot").transform;

            for (int i = 0; i < Formulas.Length; i++)
            {
                double d = i == 8 ? 5 : i == 10 ? 40 : 20;
                plotter.TrySetDomain(-d, d, -d, d, -d, d, out _);
                Assert.That(plotter.TryPlot(Formulas[i], out string message), Is.True, message);
                plotter.crossSection.enabled = true;
                plotter.SetCrossSectionAxis(CrossSectionAxis.X);
                plotter.SetCrossSectionValue(1);
                yield return null;
                yield return null;
                Debug.Log("RENDERDBG " + Formulas[i] + " limit=" + plotter.settings.displayHeightLimit + " effective=" + plotter.settings.HeightLimit + " bounds=" + plotter.LastResult.Mesh.bounds + " scale=" + graph.lossyScale.x);
                Vector3 centre = graph.position;
                camera.transform.position = centre + new Vector3(.75f, .55f, -1.05f);
                camera.transform.LookAt(centre);
                camera.Render();
                RenderTexture.active = texture;
                var image = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(folder, i + "_" + Safe(Formulas[i]) + ".png"), image.EncodeToPNG());
                Object.Destroy(image);
            }
        }

        private static string Safe(string text)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) text = text.Replace(c, '_');
            return text.Replace("^", "p").Replace("*", "x").Replace("/", "d").Replace("=", "_");
        }
    }
}
