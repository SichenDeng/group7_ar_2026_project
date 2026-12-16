using System;
using System.Globalization;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ARFunctionLab
{
    public class FormulaInputUI : MonoBehaviour
    {
        public SurfacePlotter plotter;
        public CrossSectionDisplay crossSection;
        public Transform graphRoot;
        public FormulaEditor Editor { get; private set; }
        public MathKeyboard Keyboard { get; private set; }
        private TextMeshProUGUI status;
        private TextMeshProUGUI rangeLabel;
        private TextMeshProUGUI resolutionLabel;
        private Button cutToggle;
        private Button cutValueButton;
        private TextMeshProUGUI cutAxisLabel;
        private TextMeshProUGUI cutLabel;
        private TextMeshProUGUI cutEquationLabel;
        private Slider cutSlider;
        private bool cutEditing;
        private string cutDraft = "";
        private GameObject menu;
        private RectTransform parameterRows;
        private Button addParameterButton;
        private bool built;
        private FormulaView formulaView;
        private WhiteboardInk whiteboardInk;
        private TextMeshProUGUI inkModeLabel;
        private Button outputAxisButton;
        private TextMeshProUGUI outputAxisLabel;
        private SurfaceAxis selectedAxis = SurfaceAxis.Z;
        private bool draftChanged;
        private bool parameterReplotPending;
        private float nextParameterReplot;
        private IMathInkRecognizer cloudRecognizer;
        private bool cloudLoaded;
        private int recognitionRequest;

        public void Build()
        {
            if (built) return;
            built = true;
            Editor = new FormulaEditor();
            Image background = UIFactory.Panel("Panel", transform, 0, 0, 704, 844, UIFactory.Paper);
            UIFactory.Round(background);
            UIFactory.SpatialBorder(background, 0.34f);
            if (UIFactory.SpatialMode)
            {
                Image rail = UIFactory.Panel("Spatial accent", transform, 0, 18, 5, 808, UIFactory.Accent);
                UIFactory.Round(rail);
                whiteboardInk = FindFirstObjectByType<WhiteboardInk>();
                if (whiteboardInk != null)
                {
                    inkModeLabel = UIFactory.Label("Pen mode", transform, 354, 26, 112, 22, "", 16, UIFactory.Accent);
                    inkModeLabel.alignment = TextAlignmentOptions.Center;
                }
            }
            UIFactory.Label("App name", transform, 28, 24, 310, 32, "AR Function Lab", 22, UIFactory.Muted);
            UIFactory.Button("More", transform, 624, 18, 52, 44, "···", ToggleMenu);
            outputAxisButton = UIFactory.Button(
                "Output axis", transform, 28, 88, 55, 148, "z =", CycleOutputAxis);
            outputAxisButton.GetComponent<Image>().color = UIFactory.SelectedTab;
            outputAxisLabel = outputAxisButton.GetComponentInChildren<TextMeshProUGUI>();
            outputAxisLabel.fontSize = 30;
            RectTransform formulaRect = UIFactory.Rect("Formula", transform, 87, 86, 523, 150);
            Button clearFormula = UIFactory.Button(
                "Clear formula", transform, 618, 88, 58, 148, "Clear", ClearFormula);
            clearFormula.GetComponent<Image>().color = UIFactory.ActionKey;
            clearFormula.GetComponentInChildren<TextMeshProUGUI>().fontSize = 18;
            formulaView = formulaRect.gameObject.AddComponent<FormulaView>();
            formulaView.Initialize(Editor);
            status = UIFactory.Label("Status", transform, 28, 252, 648, 48, "", 18, UIFactory.Muted);
            status.textWrappingMode = TextWrappingModes.Normal;
            status.alignment = TextAlignmentOptions.TopLeft;
            Image rangePanel = UIFactory.Panel("Range controls", transform, 28, 310, 648, 52, UIFactory.Card);
            UIFactory.Round(rangePanel);
            UIFactory.SpatialBorder(rangePanel);
            rangeLabel = UIFactory.Label("Range value", rangePanel.transform, 12, 0, 376, 52, "", 24, UIFactory.Ink);
            rangeLabel.alignment = TextAlignmentOptions.Center;
            Button expand = UIFactory.Button("Expand range", rangePanel.transform, 400, 0, 116, 52, "× 2", delegate { ChangeRange(true); });
            Button shrink = UIFactory.Button("Shrink range", rangePanel.transform, 528, 0, 120, 52, "÷ 2", delegate { ChangeRange(false); });
            expand.GetComponent<Image>().color = UIFactory.SelectedTab;
            shrink.GetComponent<Image>().color = UIFactory.SelectedTab;
            Image cutPanel = UIFactory.Panel("Cross section controls", transform, 28, 370, 648, 94, UIFactory.Card);
            UIFactory.Round(cutPanel);
            UIFactory.SpatialBorder(cutPanel);
            cutToggle = UIFactory.Button("Toggle cut", cutPanel.transform, 0, 0, 150, 52, "Cut", ToggleCut);
            Button axisButton = UIFactory.Button("Cut axis", cutPanel.transform, 158, 0, 90, 52, "", SwapCutAxis);
            cutAxisLabel = axisButton.GetComponentInChildren<TextMeshProUGUI>();
            Button back = UIFactory.Button("Cut back", cutPanel.transform, 256, 0, 96, 52, "", delegate { StepCut(-1); });
            MathKeyboard.DrawIcon(back, "left");
            cutValueButton = UIFactory.Button("Cut value", cutPanel.transform, 360, 0, 184, 52, "", BeginOrCommitCutEdit);
            cutLabel = cutValueButton.GetComponentInChildren<TextMeshProUGUI>();
            cutLabel.fontSize = 22;
            Button forward = UIFactory.Button("Cut forward", cutPanel.transform, 552, 0, 96, 52, "", delegate { StepCut(1); });
            MathKeyboard.DrawIcon(forward, "right");
            cutSlider = UIFactory.SliderControl("Cut slider", cutPanel.transform, 16, 59, 616, 28, SetCutFromSlider);

            RectTransform keyboardRect = UIFactory.Rect("Keyboard", transform, 28, 472, 648, 318);
            Keyboard = keyboardRect.gameObject.AddComponent<MathKeyboard>();
            Keyboard.Initialize(Editor, Generate);
            Keyboard.Intercept = HandleCutKey;
            RefreshKeyboardVariables();
            cutEquationLabel = UIFactory.Label(
                "Cross section equation", transform, 28, 798, 648, 34, "", 18, UIFactory.Muted);
            cutEquationLabel.alignment = TextAlignmentOptions.Center;
            BuildMenu();
            if (whiteboardInk != null && whiteboardInk.enabled)
            {
                whiteboardInk.CreateFormulaControls(this, GetComponentInParent<Canvas>().worldCamera);
                UIFactory.Button("Recognize from board", transform, 474, 18, 142, 44,
                    "Recognize", whiteboardInk.RecognizeEquation);
            }
            else
            {
                var handwriting = new HandwritingPanel(this);
                UIFactory.Button("Open handwriting", transform, 474, 18, 142, 44, "Handwrite", handwriting.Toggle);
            }
            Editor.ContentChanged += OnDraftChanged;
            // Dragging the plane changes the value without going through this panel.
            plotter.CrossSectionChanged += OnCrossSectionChanged;
            Editor.LoadPreset(0, selectedAxis);
            Generate();
        }

        private void BuildMenu()
        {
            Image panel = UIFactory.Panel("More menu", transform, 22, 72, 660, 382, UIFactory.MenuBackground);
            UIFactory.Round(panel);
            menu = panel.gameObject;
            string[] actions = { "Undo", "Clear", "Select term", "Next slot" };
            UnityEngine.Events.UnityAction[] commands = {
                delegate { Editor.Undo(); }, delegate { Editor.Clear(); },
                delegate { Editor.SelectPrevious(); }, delegate { Editor.ExitSlot(); }
            };
            for (int i = 0; i < actions.Length; i++)
            {
                int index = i;
                UIFactory.Button(actions[i], menu.transform, 12 + i * 162, 12, 150, 46, actions[i], delegate { commands[index](); menu.SetActive(false); });
            }
            string[] presets = { "Waves", "Saddle", "Dome", "1 / x" };
            for (int i = 0; i < presets.Length; i++)
            {
                int preset = i;
                UIFactory.Button("Preset " + presets[i], menu.transform, 12 + i * 162, 72, 150, 46, presets[i], delegate { Editor.LoadPreset(preset, selectedAxis); Generate(); menu.SetActive(false); });
            }
            resolutionLabel = UIFactory.Label("Resolution", menu.transform, 16, 142, 250, 50, "", 20, UIFactory.Muted);
            int[] levels = { 64, 128, 256 };
            for (int i = 0; i < levels.Length; i++)
            {
                int cells = levels[i];
                UIFactory.Button("Resolution " + cells, menu.transform, 294 + i * 118, 142, 108, 46, cells.ToString(), delegate { SetResolution(cells); menu.SetActive(false); });
            }
            UIFactory.Label("Parameter heading", menu.transform, 16, 202, 260, 32, "Formula parameters", 19, UIFactory.Muted);
            addParameterButton = UIFactory.Button(
                "Add parameter", menu.transform, 488, 198, 156, 38, "+ parameter", AddParameter);
            addParameterButton.GetComponentInChildren<TextMeshProUGUI>().fontSize = 18;
            RefreshParameterRows();
            menu.SetActive(false);
        }

        private void RefreshParameterRows()
        {
            if (parameterRows != null)
            {
                parameterRows.gameObject.SetActive(false);
                Destroy(parameterRows.gameObject);
            }
            parameterRows = UIFactory.Rect("Parameter rows", menu.transform, 12, 242, 636, 132);
            if (plotter.settings.parameters.Count == 0)
            {
                TextMeshProUGUI empty = UIFactory.Label(
                    "No parameters", parameterRows, 8, 4, 620, 42,
                    "Add a letter, then use it in a formula such as a*x^2 + y^2.", 17, UIFactory.Muted);
                empty.alignment = TextAlignmentOptions.Center;
            }

            for (int i = 0; i < plotter.settings.parameters.Count; i++)
            {
                int index = i;
                FormulaParameter parameter = plotter.settings.parameters[index];
                if (parameter == null) continue;
                float y = i * 43;
                Button name = UIFactory.Button(
                    "Parameter name " + i, parameterRows, 0, y, 72, 38,
                    parameter.name, delegate { CycleParameter(index); });
                name.GetComponent<Image>().color = UIFactory.SelectedTab;
                name.GetComponentInChildren<TextMeshProUGUI>().fontSize = 22;

                TextMeshProUGUI value = UIFactory.Label(
                    "Parameter value " + i, parameterRows, 490, y, 92, 38,
                    ParameterText(parameter), 18, UIFactory.Ink);
                value.alignment = TextAlignmentOptions.Center;

                Slider slider = UIFactory.SliderControl(
                    "Parameter slider " + i, parameterRows, 84, y, 398, 38,
                    delegate(float changed) { SetParameterValue(index, changed, value); });
                slider.minValue = (float)SurfaceSettings.ParameterSliderMinimum;
                slider.maxValue = (float)SurfaceSettings.ParameterSliderMaximum;
                slider.SetValueWithoutNotify((float)SurfaceSettings.ParameterSliderValue(parameter.value));

                Button remove = UIFactory.Button(
                    "Remove parameter " + i, parameterRows, 590, y, 46, 38,
                    "×", delegate { RemoveParameter(index); });
                remove.GetComponentInChildren<TextMeshProUGUI>().fontSize = 22;
            }
            addParameterButton.interactable = plotter.settings.parameters.Count < SurfaceSettings.MaximumParameters;
        }

        private void AddParameter()
        {
            FormulaParameter parameter;
            if (!plotter.settings.TryAddParameter(out parameter))
            {
                ShowError("Up to three formula parameters are supported.");
                return;
            }
            RefreshParameterRows();
        }

        private void CycleParameter(int index)
        {
            if (index < 0 || index >= plotter.settings.parameters.Count) return;
            FormulaParameter parameter = plotter.settings.parameters[index];
            if (parameter == null) return;
            if (FormulaUses(parameter.name))
            {
                ShowError(parameter.name + " is used by the current graph. Enter a different formula before renaming it.");
                return;
            }
            if (plotter.settings.TryCycleParameterName(index)) RefreshParameterRows();
        }

        private void RemoveParameter(int index)
        {
            if (index < 0 || index >= plotter.settings.parameters.Count) return;
            FormulaParameter parameter = plotter.settings.parameters[index];
            if (parameter != null && FormulaUses(parameter.name))
            {
                ShowError(parameter.name + " is used by the current graph. Enter a different formula before removing it.");
                return;
            }
            plotter.settings.parameters.RemoveAt(index);
            RefreshParameterRows();
        }

        private void SetParameterValue(int index, float rawValue, TextMeshProUGUI valueLabel)
        {
            if (index < 0 || index >= plotter.settings.parameters.Count) return;
            FormulaParameter parameter = plotter.settings.parameters[index];
            if (parameter == null) return;
            double value = SurfaceSettings.ParameterSliderValue(rawValue);
            if (Math.Abs(parameter.value - value) < 1e-9) return;
            parameter.value = value;
            if (valueLabel != null) valueLabel.text = ParameterText(parameter);
            if (!FormulaUses(parameter.name)) return;
            parameterReplotPending = true;
        }

        private void Update()
        {
            if (inkModeLabel != null && whiteboardInk != null && inkModeLabel.text != whiteboardInk.CurrentMode)
                inkModeLabel.text = whiteboardInk.CurrentMode;
            if (!parameterReplotPending || Time.unscaledTime < nextParameterReplot) return;
            parameterReplotPending = false;
            nextParameterReplot = Time.unscaledTime + 0.05f;
            string message;
            if (!plotter.Replot(out message)) ShowError(message);
            else RefreshPlotState();
        }

        private bool FormulaUses(string parameterName)
        {
            return plotter.CurrentFormula != null &&
                   Array.IndexOf(plotter.CurrentFormula.ParameterNames, parameterName) >= 0;
        }

        private static string ParameterText(FormulaParameter parameter)
        {
            return parameter.name + " = " + Number(parameter.value);
        }

        private void ToggleMenu()
        {
            menu.SetActive(!menu.activeSelf);
        }

        public void ChangeRange(bool expand)
        {
            menu.SetActive(false);
            string message;
            bool success = expand ? plotter.TryExpandDomain(out message) : plotter.TryShrinkDomain(out message);
            if (!success) { ShowError(message); return; }
            RefreshPlotState();
        }

        private void ToggleCut()
        {
            menu.SetActive(false);
            cutEditing = false;
            plotter.ToggleCrossSection();
            RefreshCutRow();
            RefreshStatus();
        }

        private void SwapCutAxis()
        {
            menu.SetActive(false);
            cutEditing = false;
            plotter.CycleCrossSectionAxis();
            RefreshCutRow();
            RefreshStatus();
        }

        private void CycleOutputAxis()
        {
            menu.SetActive(false);
            selectedAxis = selectedAxis == SurfaceAxis.Z
                ? SurfaceAxis.Y
                : selectedAxis == SurfaceAxis.Y ? SurfaceAxis.X : SurfaceAxis.Z;
            RefreshOutputAxis();
            Editor.LoadPreset(0, selectedAxis);
            TryGenerate();
        }

        private void RefreshOutputAxis()
        {
            if (outputAxisLabel != null)
                outputAxisLabel.text = GraphCoordinates.Symbol(selectedAxis) + " =";
            RefreshKeyboardVariables();
            OutputAxisChanged?.Invoke();
        }

        private void RefreshKeyboardVariables()
        {
            if (Keyboard == null) return;
            SurfaceAxis first;
            SurfaceAxis second;
            GraphCoordinates.IndependentAxes(selectedAxis, out first, out second);
            Keyboard.SetVariables(
                GraphCoordinates.Symbol(first).ToString(), GraphCoordinates.Symbol(second).ToString());
        }

        /// <summary>Empties the equation field. Undo brings the formula back.</summary>
        private void ClearFormula()
        {
            menu.SetActive(false);
            if (cutEditing)
            {
                cutEditing = false;
                RefreshCutRow();
            }
            Editor.Clear();
        }

        /// <summary>The axis on the left of the equation: z = f(x,y), y = f(x,z) or x = f(y,z).</summary>
        public SurfaceAxis OutputAxis => selectedAxis;

        /// <summary>Raised whenever the output axis changes, so the whiteboard prefix can follow.</summary>
        public event Action OutputAxisChanged;

        /// <summary>
        /// Cycles z → y → x like the panel's prefix button, but keeps the formula being edited,
        /// for the whiteboard where the recognized right side should survive the change.
        /// </summary>
        public void CycleOutputAxisKeepingFormula()
        {
            selectedAxis = selectedAxis == SurfaceAxis.Z
                ? SurfaceAxis.Y
                : selectedAxis == SurfaceAxis.Y ? SurfaceAxis.X : SurfaceAxis.Z;
            RefreshOutputAxis();
            RefreshRangeLabel();
            OnDraftChanged();
        }

        /// <summary>Stepping the plane also switches the cut on, so one press is enough to see it.</summary>
        private void StepCut(int direction)
        {
            menu.SetActive(false);
            cutEditing = false;
            if (!plotter.crossSection.enabled) plotter.ToggleCrossSection();
            plotter.StepCrossSection(direction);
            RefreshCutRow();
            RefreshStatus();
        }

        private void SetCutFromSlider(float value)
        {
            menu.SetActive(false);
            cutEditing = false;
            if (!plotter.crossSection.enabled) plotter.ToggleCrossSection();
            plotter.SetCrossSectionValue(value);
        }

        /// <summary>Tapping the value borrows the number keys so any position can be typed.</summary>
        private void BeginOrCommitCutEdit()
        {
            menu.SetActive(false);
            if (cutEditing) { CommitCutEdit(); return; }
            if (!plotter.crossSection.enabled) plotter.ToggleCrossSection();
            cutEditing = true;
            cutDraft = "";
            Keyboard.ShowTab(0);
            status.color = UIFactory.Muted;
            status.text = "Type a position for the cut, then press the enter key.";
            RefreshCutRow();
        }

        private void CommitCutEdit()
        {
            cutEditing = false;
            double value;
            if (double.TryParse(cutDraft, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && FunctionCatalog.IsFinite(value))
            {
                plotter.SetCrossSectionValue(value);
                double min;
                double max;
                CrossSectionSettings.GetFixedRange(plotter.settings, plotter.crossSection.axis, out min, out max);
                if (value < min || value > max)
                {
                    RefreshCutRow();
                    ShowError("That position is outside the domain, so the cut moved to the edge.");
                    return;
                }
            }
            RefreshCutRow();
            RefreshStatus();
        }

        /// <summary>While a cut position is being typed, the number keys feed it, not the formula.</summary>
        private bool HandleCutKey(string command)
        {
            if (!cutEditing) return false;
            if (command == "plot") { CommitCutEdit(); return true; }
            if (command == "delete")
            {
                if (cutDraft.Length > 0) cutDraft = cutDraft.Substring(0, cutDraft.Length - 1);
                RefreshCutRow();
                return true;
            }
            if (command == "-")
            {
                cutDraft = cutDraft.StartsWith("-") ? cutDraft.Substring(1) : "-" + cutDraft;
                RefreshCutRow();
                return true;
            }
            if (command.Length == 1 && (char.IsDigit(command[0]) || command == "."))
            {
                if (cutDraft.Length < 12) cutDraft += command;
                RefreshCutRow();
                return true;
            }
            // Any other key means the user moved on; let the formula editor have it.
            cutEditing = false;
            RefreshCutRow();
            return false;
        }

        private void RefreshCutRow()
        {
            CrossSectionSettings cut = plotter.crossSection;
            cutToggle.GetComponent<Image>().color = cut.enabled ? UIFactory.SelectedTab : UIFactory.ControlSurface;
            char cutSymbol = GraphCoordinates.Symbol(CrossSectionSettings.ToSurfaceAxis(cut.axis));
            cutAxisLabel.text = "<i>" + cutSymbol + "</i>";
            cutValueButton.GetComponent<Image>().color = cutEditing ? UIFactory.SelectedTab : UIFactory.ControlSurface;
            double sliderMin;
            double sliderMax;
            CrossSectionSettings.GetFixedRange(plotter.settings, cut.axis, out sliderMin, out sliderMax);
            cutSlider.minValue = (float)sliderMin;
            cutSlider.maxValue = (float)sliderMax;
            cutSlider.SetValueWithoutNotify((float)cut.value);
            cutEquationLabel.text = cut.enabled
                ? CrossSectionEquation.Format(plotter.CurrentFormula, cut.axis, cut.value)
                : "Turn on Cut to inspect an intersection";
            cutEquationLabel.color = cut.enabled ? UIFactory.Accent : UIFactory.Muted;
            string prefix = cutSymbol + " = ";
            if (cutEditing)
            {
                cutLabel.text = prefix + cutDraft + "|";
                cutLabel.color = UIFactory.Accent;
                return;
            }
            cutLabel.text = cut.enabled ? prefix + Number(cut.value) : "off";
            cutLabel.color = cut.enabled ? UIFactory.Ink : UIFactory.Muted;
        }

        /// <summary>
        /// Rebuilds the whole status line from the current surface and cut. It always overwrites,
        /// so a problem that has since been resolved cannot linger from an earlier refresh.
        /// </summary>
        private void RefreshStatus()
        {
            if (cutEditing) return;
            status.color = UIFactory.Muted;
            status.text = draftChanged ? "Edited" : "";

            SurfaceResult result = plotter.LastResult;
            if (result != null && result.ExcludedSamples > 0)
                status.text = "Points outside the height limit were omitted.";
            else if (result != null && result.UndefinedSamples > 0)
                status.text = "Undefined points were omitted.";
            else if (result != null && result.DiscontinuityTriangles > 0)
                status.text = "Discontinuities were separated instead of connected.";

            CrossSectionCurve curve = crossSection != null ? crossSection.LastCurve : null;
            string cutMessage = CrossSectionStatus.Describe(curve);
            if (cutMessage != "")
            {
                status.text = cutMessage;
                // An empty result is useful information rather than an error. Partial cuts use
                // the warning color to match their red break markers.
                if (curve != null && !curve.IsEmpty && curve.HasGaps)
                    status.color = CrossSectionDisplay.BreakColor;
            }

            if (draftChanged && status.text != "Edited") status.text = "Edited. " + status.text;
        }

        private void OnDraftChanged()
        {
            draftChanged = true;
            status.text = "Edited";
            status.color = UIFactory.Muted;
        }

        private static string Number(double value) { return value.ToString("G6", CultureInfo.InvariantCulture); }

        private void RefreshRangeLabel()
        {
            SurfaceSettings s = plotter.settings;
            SurfaceAxis first;
            SurfaceAxis second;
            GraphCoordinates.IndependentAxes(selectedAxis, out first, out second);
            double firstMin;
            double firstMax;
            double secondMin;
            double secondMax;
            s.GetDomain(first, out firstMin, out firstMax);
            s.GetDomain(second, out secondMin, out secondMax);
            string names = GraphCoordinates.Symbol(first) + ", " + GraphCoordinates.Symbol(second);
            rangeLabel.text = firstMin == secondMin && firstMax == secondMax
                ? names + ": [" + Number(firstMin) + ", " + Number(firstMax) + "]"
                : GraphCoordinates.Symbol(first) + ": [" + Number(firstMin) + ", " + Number(firstMax)
                    + "]   " + GraphCoordinates.Symbol(second) + ": [" + Number(secondMin)
                    + ", " + Number(secondMax) + "]";
        }

        private void RefreshPlotState()
        {
            RefreshRangeLabel();
            RefreshCutRow();
            resolutionLabel.text = "Mesh: " + plotter.settings.cells + " × " + plotter.settings.cells;
            RefreshStatus();
        }

        public void Generate() => TryGenerate();

        internal string StatusMessage => status.text;

        internal bool TryTouchFormula(Vector3 tip, bool move)
        {
            return formulaView != null && formulaView.TryTouch(tip, move);
        }

        public bool TryPreviewInk(IReadOnlyList<List<Vector2>> strokes, out string message)
        {
            return TryPreviewInk(strokes, new HandwrittenFormula(), out message);
        }

        internal bool TryPreviewInk(IReadOnlyList<List<Vector2>> strokes, HandwrittenFormula recognizer, out string message)
        {
            if (!recognizer.TryRecognize(strokes, out string source, out message)) return false;
            return TryPreviewSource(source, source, out message);
        }

        private bool TryPreviewSource(string source, string shown, out string message)
        {
            if (!plotter.settings.TryGetParameters(out var parameters, out message)) return false;
            // Ink without "z =" belongs to the axis already chosen; only an explicit prefix switches it.
            int equals = source.IndexOf('=');
            string equation = equals >= 0 ? source : GraphCoordinates.Symbol(selectedAxis) + "=" + source;
            if (!new FormulaParser().TryParse(equation, parameters.Keys, out ParsedFormula recognized, out FormulaError error))
            {
                message = "Read " + shown + ". " + error.Message;
                return false;
            }

            if (equals >= 0 && recognized.DependentAxis != selectedAxis)
            {
                selectedAxis = recognized.DependentAxis;
                RefreshOutputAxis();
                RefreshRangeLabel();
            }
            Editor.ReplaceText(source.Substring(equals + 1));
            return true;
        }

        /// <summary>Online math recognition. Null keeps recognition offline; it defaults to MyScript when keys are bundled.</summary>
        public IMathInkRecognizer CloudRecognizer
        {
            get
            {
                if (!cloudLoaded)
                {
                    cloudLoaded = true;
                    cloudRecognizer = MyScriptMathRecognizer.LoadFromResources();
                }
                return cloudRecognizer;
            }
            set
            {
                cloudLoaded = true;
                cloudRecognizer = value;
            }
        }

        /// <summary>
        /// Recognizes ink into the editable preview. Uses the online recognizer when available and the
        /// offline templates when it is unreachable. <paramref name="isCurrent"/> lets the caller reject a
        /// reply that arrives after the ink has changed. The callback receives (previewed, message).
        /// </summary>
        public void RecognizeInk(IReadOnlyList<List<Vector2>> strokes, HandwrittenFormula local,
            Func<bool> isCurrent, Action<bool, string> done)
        {
            var copy = new List<List<Vector2>>(strokes.Count);
            foreach (List<Vector2> stroke in strokes) copy.Add(new List<Vector2>(stroke));
            int request = ++recognitionRequest;
            IMathInkRecognizer cloud = CloudRecognizer;
            if (cloud == null || copy.Count == 0)
            {
                bool previewed = TryPreviewInk(copy, local, out string message);
                done(previewed, previewed ? "" : message);
                return;
            }

            cloud.Recognize(copy, (ok, text) =>
            {
                if (this == null || request != recognitionRequest) return;
                if (isCurrent != null && !isCurrent())
                {
                    done(false, "The ink changed. Select Recognize again.");
                    return;
                }
                string message;
                if (ok)
                {
                    Debug.Log("AR Function Lab MyScript LaTeX: " + text);
                    bool previewed = LatexFormula.TryConvert(text, out string source, out message) &&
                        TryPreviewSource(source, text, out message);
                    done(previewed, previewed ? "" : message);
                    return;
                }
                bool offline = TryPreviewInk(copy, local, out message);
                done(offline, offline ? text + " Used the offline recognizer." : text + " Offline: " + message);
            });
        }

        internal bool TryGenerate()
        {
            string source;
            int empty;
            if (!Editor.Document.TryExport(out source, out empty))
            {
                Editor.SetCursor(empty, 0);
                ShowError("Complete the highlighted slot.");
                return false;
            }
            string message;
            string equation = GraphCoordinates.Symbol(selectedAxis) + " = " + source;
            if (!plotter.TryPlot(equation, out message)) { ShowError(message); return false; }
            parameterReplotPending = false;
            draftChanged = false;
            RefreshPlotState();
            return true;
        }

        internal void ShowError(string message)
        {
            status.text = message;
            status.color = new Color(0.7f, 0.18f, 0.22f);
        }

        public void SetResolution(int cells)
        {
            string message;
            if (!plotter.TrySetResolution(cells, out message)) { ShowError(message); return; }
            RefreshPlotState();
        }

        private void OnCrossSectionChanged()
        {
            RefreshCutRow();
            RefreshStatus();
        }

        private void OnDestroy()
        {
            if (Editor != null) Editor.ContentChanged -= OnDraftChanged;
            if (plotter != null) plotter.CrossSectionChanged -= OnCrossSectionChanged;
        }
    }
}
