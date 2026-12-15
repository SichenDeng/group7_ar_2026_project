using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ARFunctionLab
{
    internal sealed class HandwritingPanel
    {
        private readonly FormulaInputUI input;
        private readonly GameObject panel;
        private readonly HandwritingPad pad;
        private readonly TextMeshProUGUI feedback;
        private readonly Button plot;
        private readonly HandwrittenFormula recognizer = new HandwrittenFormula();
        private int inkRevision;

        public HandwritingPanel(FormulaInputUI input)
        {
            this.input = input;
            panel = UIFactory.Panel("Handwriting panel", input.transform, 22, 246, 660, 586,
                UIFactory.MenuBackground).gameObject;
            Transform root = panel.transform;
            feedback = UIFactory.Label("Handwriting feedback", root, 16, 14, 626, 48,
                "Write a single line, e.g. z = x² − y².", 20, UIFactory.Ink);
            feedback.textWrappingMode = TextWrappingModes.Normal;

            UIFactory.Panel("Ink background", root, 16, 70, 628, 428, UIFactory.Card);
            RectTransform ink = UIFactory.Rect("Ink", root, 16, 70, 628, 428);
            ink.gameObject.AddComponent<CanvasRenderer>();
            pad = ink.gameObject.AddComponent<HandwritingPad>();
            pad.color = UIFactory.Ink;

            UIFactory.Button("Undo stroke", root, 16, 520, 80, 48, "Undo", pad.UndoStroke);
            UIFactory.Button("Clear ink", root, 104, 520, 80, 48, "Clear", pad.ClearInk);
            UIFactory.Button("Recognize ink", root, 192, 520, 142, 48, "Recognize", Recognize);
            plot = UIFactory.Button("Plot recognized equation", root, 342, 520, 138, 48, "Plot",
                Plot, true);
            UIFactory.Button("Close handwriting", root, 488, 520, 156, 48, "Edit / Close", () => panel.SetActive(false));
            plot.interactable = false;
            pad.InkChanged += OnInkChanged;
            panel.SetActive(false);
        }

        public void Toggle()
        {
            panel.SetActive(!panel.activeSelf);
            if (panel.activeSelf) panel.transform.SetAsLastSibling();
        }

        private void OnInkChanged()
        {
            inkRevision++;
            plot.interactable = false;
            feedback.text = "Select Recognize to preview the equation.";
        }

        private void Recognize()
        {
            pad.EndStroke();
            plot.interactable = false;
            int revision = inkRevision;
            feedback.text = "Recognizing...";
            input.RecognizeInk(pad.Strokes, recognizer, () => revision == inkRevision, (previewed, message) =>
            {
                if (plot == null) return;
                plot.interactable = previewed;
                feedback.text = previewed
                    ? "Review the equation above. Select Plot, or Edit to use the keyboard." + (message == "" ? "" : " " + message)
                    : message;
            });
        }

        private void Plot()
        {
            if (input.TryGenerate()) panel.SetActive(false);
            else feedback.text = input.StatusMessage;
        }

    }
}
