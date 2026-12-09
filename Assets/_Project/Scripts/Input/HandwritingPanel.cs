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

        private WhiteboardInk board;
        private int boardRevision;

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
            pad = ink.gameObject.AddComponent<HandwritingPad>();
            pad.color = UIFactory.Ink;

            UIFactory.Button("Undo stroke", root, 16, 520, 80, 48, "Undo", Undo);
            UIFactory.Button("Clear ink", root, 104, 520, 80, 48, "Clear", Clear);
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
            plot.interactable = false;
            feedback.text = "Select Recognize to preview the equation.";
        }

        private void Recognize()
        {
            pad.EndStroke();
            board = pad.Strokes.Count == 0 ? Object.FindFirstObjectByType<WhiteboardInk>() : null;
            if (board != null) boardRevision = board.Revision;
            var strokes = board != null ? board.Strokes : pad.Strokes;
            plot.interactable = input.TryPreviewInk(strokes, recognizer, out string message);
            feedback.text = plot.interactable ? "Review the equation above. Select Plot, or Edit to use the keyboard." : message;
        }

        private void Plot()
        {
            if (board != null && board.Revision != boardRevision)
            {
                OnInkChanged();
                return;
            }
            if (input.TryGenerate()) panel.SetActive(false);
            else feedback.text = input.StatusMessage;
        }

        private void Undo()
        {
            if (pad.Strokes.Count > 0) pad.UndoStroke();
            else
            {
                Object.FindFirstObjectByType<WhiteboardInk>()?.UndoStroke();
                OnInkChanged();
            }
        }

        private void Clear()
        {
            if (pad.Strokes.Count == 0) Object.FindFirstObjectByType<WhiteboardInk>()?.ClearInk();
            pad.ClearInk();
        }
    }
}
