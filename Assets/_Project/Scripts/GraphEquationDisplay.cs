using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ARFunctionLab
{
    /// <summary>Keeps the surface and active cut equations readable beside the spatial graph.</summary>
    public class GraphEquationDisplay : MonoBehaviour
    {
        private SurfacePlotter plotter;
        private GraphDisplay graphDisplay;
        private Camera viewCamera;
        private RectTransform card;
        private TextMeshProUGUI label;

        public void Initialize(SurfacePlotter target, GraphDisplay display, Camera camera)
        {
            plotter = target;
            graphDisplay = display;
            viewCamera = camera;
            plotter.SurfaceChanged += Refresh;
            plotter.CrossSectionChanged += Refresh;
        }

        private void Refresh()
        {
            if (plotter == null || plotter.CurrentFormula == null || graphDisplay == null) return;
            EnsureCard();

            Bounds bounds = graphDisplay.LocalBounds;
            float span = Mathf.Max(bounds.size.x, bounds.size.z);
            card.localPosition = new Vector3(
                bounds.center.x,
                bounds.max.y + span * 0.10f,
                bounds.center.z);
            card.localScale = Vector3.one * (span / 900f);

            string text = CrossSectionEquation.FormatSurface(plotter.CurrentFormula);
            if (plotter.crossSection.enabled)
                text += "\n" + CrossSectionEquation.Format(
                    plotter.CurrentFormula, plotter.crossSection.axis, plotter.crossSection.value);
            label.text = text;
        }

        private void EnsureCard()
        {
            if (card != null) return;
            GameObject item = new GameObject(
                "Graph equation",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(Image),
                typeof(FaceCamera));
            card = item.GetComponent<RectTransform>();
            card.SetParent(transform, false);
            card.sizeDelta = new Vector2(640, 118);

            Canvas canvas = item.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = viewCamera;
            canvas.sortingOrder = 20;

            Image background = item.GetComponent<Image>();
            background.color = new Color(0.035f, 0.07f, 0.12f, 0.86f);
            background.raycastTarget = false;
            UIFactory.Round(background);

            label = UIFactory.Label(
                "Equation", card, 20, 10, 600, 98, "", 24, Color.white);
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }

        private void OnDestroy()
        {
            if (plotter == null) return;
            plotter.SurfaceChanged -= Refresh;
            plotter.CrossSectionChanged -= Refresh;
        }
    }
}
