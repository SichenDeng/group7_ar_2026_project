using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ARFunctionLab
{
    public class LabBootstrap : MonoBehaviour
    {
        public TMP_FontAsset font;
        public Material surfaceMaterial;
        public Material lineMaterial;
        public SurfaceSettings surfaceSettings = new SurfaceSettings();
        public FormulaInputUI InputUI { get; private set; }

        private void Start()
        {
            UIFactory.Font = font;
            bool quest = Application.platform == RuntimePlatform.Android;
            UIFactory.SpatialMode = quest;
            ClassroomStage classroom = ClassroomStage.Load(lineMaterial);
            Camera camera;
            if (quest) camera = gameObject.AddComponent<QuestRig>().Build(lineMaterial, classroom);
            else
            {
                GameObject cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                cameraObject.tag = "MainCamera";
                camera = cameraObject.GetComponent<Camera>();
                camera.transform.position = new Vector3(6, 4.5f, -7);
                camera.transform.LookAt(Vector3.zero);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.075f, 0.1f, 0.15f);
                camera.fieldOfView = 40;
                camera.rect = new Rect(0.47f, 0, 0.53f, 1);
                if (classroom != null)
                {
                    camera.transform.position = new Vector3(classroom.PlayerStart.x, classroom.PlayerStart.y,
                        classroom.Interior.min.z + 0.55f);
                    camera.transform.rotation = Quaternion.Euler(3f, 0f, 0f);
                    camera.fieldOfView = 55f;
                    camera.nearClipPlane = 0.05f;
                    cameraObject.AddComponent<ClassroomCameraBoundary>().Initialize(camera,
                        classroom.Interior, classroom.PlayerStart, null);
                }
            }
            GameObject lightObject = new GameObject("Key Light", typeof(Light));
            lightObject.transform.rotation = Quaternion.Euler(35, -35, 0);
            Light light = lightObject.GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.6f;
            RenderSettings.ambientLight = new Color(0.5f, 0.55f, 0.65f);
            GameObject graph = new GameObject("GraphRoot");
            if (classroom != null) graph.transform.position = classroom.SurfacePosition;
            else if (quest) graph.transform.position = new Vector3(0.55f, 1.25f, 1.8f);
            GameObject content = new GameObject("GraphContent");
            content.transform.SetParent(graph.transform, false);
            GameObject surface = new GameObject("Surface");
            surface.transform.SetParent(content.transform, false);
            SurfacePlotter plotter = surface.AddComponent<SurfacePlotter>();
            plotter.settings = surfaceSettings;
            surface.GetComponent<MeshRenderer>().sharedMaterial = surfaceMaterial;
            GraphDisplay display = content.AddComponent<GraphDisplay>();
            display.lineMaterial = lineMaterial;
            CrossSectionDisplay crossSection = content.AddComponent<CrossSectionDisplay>();
            crossSection.lineMaterial = lineMaterial;
            GraphViewport viewport = graph.AddComponent<GraphViewport>();
            viewport.Initialize(camera, plotter, display, crossSection, content.transform, quest, classroom != null);
            GraphEquationDisplay equationDisplay = content.AddComponent<GraphEquationDisplay>();
            equationDisplay.Initialize(plotter, display, camera);
            CrossSectionInteractor dragger = graph.AddComponent<CrossSectionInteractor>();
            dragger.plotter = plotter;
            dragger.display = crossSection;
            dragger.graphContent = content.transform;
            dragger.viewCamera = camera;
            dragger.quest = quest;
            GameObject events = new GameObject("EventSystem", typeof(EventSystem));
            if (quest) events.AddComponent<XRUIInputModule>();
            else events.AddComponent<InputSystemUIInputModule>();
            GameObject canvasObject = new GameObject("Formula Canvas", typeof(RectTransform), typeof(Canvas));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.worldCamera = camera;
            if (quest)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                RectTransform rect = canvasObject.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(760, 1010);
                rect.position = new Vector3(-0.55f, 1.35f, 1.5f);
                // Keep the ray targets comfortably large without presenting a metre-wide screen.
                rect.localScale = Vector3.one * 0.00088f;
                canvasObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1600, 940);
                scaler.matchWidthOrHeight = 1;
                canvasObject.AddComponent<GraphicRaycaster>();
            }
            RectTransform panel = UIFactory.Rect("Formula Input", canvasObject.transform, 28, 26, 704, 844);
            InputUI = panel.gameObject.AddComponent<FormulaInputUI>();
            InputUI.plotter = plotter;
            InputUI.crossSection = crossSection;
            InputUI.graphRoot = graph.transform;
            viewport.Sidebar = panel;
            InputUI.Build();
            if (quest && classroom != null) BuildRoomControls(canvasObject.transform, classroom);
            if (quest) StartCoroutine(GetComponent<QuestRig>().PlaceContent(camera, canvasObject.transform, graph.transform, classroom));
            RectTransform controls = UIFactory.Rect(
                "View controls", canvasObject.transform, 28, quest ? 872 : 883, quest ? 612 : 380, quest ? 68 : 44);
            viewport.Controls = controls;
            if (!quest) controls.pivot = new Vector2(0.5f, 0);
            Button rotateLeft = UIFactory.Button(
                "Rotate left", controls, 0, 0, 106, 44,
                quest ? "Rotate\nR-stick ◀" : "Rotate −",
                delegate { viewport.Rotate(-15); });
            Button rotateRight = UIFactory.Button(
                "Rotate right", controls, 116, 0, 106, 44,
                quest ? "Rotate\nR-stick ▶" : "Rotate +",
                delegate { viewport.Rotate(15); });
            Button resetButton = UIFactory.Button(
                "Reset view", controls, 232, 0, 148, 44,
                quest ? "Reset\nPress R-stick" : "Reset view",
                delegate { ResetView(); });
            if (quest)
            {
                Button smallerButton = UIFactory.Button(
                    "Smaller graph", controls, 390, 0, 106, 44,
                    "Smaller\nB button", delegate { viewport.ScaleBy(1f / QuestGraphControls.ScaleStep); });
                Button largerButton = UIFactory.Button(
                    "Larger graph", controls, 506, 0, 106, 44,
                    "Larger\nA button", delegate { viewport.ScaleBy(QuestGraphControls.ScaleStep); });
                rotateLeft.GetComponentInChildren<TextMeshProUGUI>().fontSize = 16;
                rotateRight.GetComponentInChildren<TextMeshProUGUI>().fontSize = 16;
                resetButton.GetComponentInChildren<TextMeshProUGUI>().fontSize = 16;
                smallerButton.GetComponentInChildren<TextMeshProUGUI>().fontSize = 16;
                largerButton.GetComponentInChildren<TextMeshProUGUI>().fontSize = 16;
                TextMeshProUGUI handHint = UIFactory.Label(
                    "Hand gesture hint", controls, 0, 48, 612, 18,
                    "Hands: pinch both, then move / spread / turn the graph", 14, UIFactory.Muted);
                handHint.alignment = TextAlignmentOptions.Center;
                SpatialPanelDragHandle.Create((RectTransform)canvasObject.transform, canvasObject.transform,
                    classroom?.Interior, 276, 948, true);
                viewport.CreateDragBar(classroom?.Interior);
                QuestGraphControls shortcuts = graph.AddComponent<QuestGraphControls>();
                shortcuts.Initialize(viewport, ResetView);
            }

            void ResetView()
            {
                viewport.ResetView();
                if (!quest && classroom != null) graph.transform.position = classroom.SurfacePosition;
                if (quest) StartCoroutine(GetComponent<QuestRig>().PlaceContent(camera, canvasObject.transform, graph.transform, classroom));
            }
        }

        /// <summary>
        /// A row under the view controls. "Real room" hides the virtual classroom so passthrough
        /// shows the real surroundings; in that mode "Hide board" also removes the whiteboard,
        /// its tray, pen and ink, leaving only the panel and the graph.
        /// </summary>
        private void BuildRoomControls(Transform canvas, ClassroomStage classroom)
        {
            RectTransform row = UIFactory.Rect("Room controls", canvas, 28, 948, 612, 44);
            Button background = null;
            Button board = null;
            background = UIFactory.Button("Background toggle", row, 0, 0, 160, 44, "Real room", delegate
            {
                bool real = !classroom.ShowsRealBackground;
                classroom.SetRealBackground(real);
                // The virtual walls no longer exist to keep the view inside.
                var boundary = FindFirstObjectByType<ClassroomCameraBoundary>();
                if (boundary != null) boundary.enabled = !real;
                if (!real) classroom.SetBoardVisible(true);
                Label(background).text = real ? "Virtual room" : "Real room";
                Label(board).text = "Hide board";
                board.gameObject.SetActive(real);
            });
            board = UIFactory.Button("Board toggle", row, 170, 0, 160, 44, "Hide board", delegate
            {
                bool visible = !classroom.ShowsBoard;
                classroom.SetBoardVisible(visible);
                Label(board).text = visible ? "Hide board" : "Show board";
            });
            Label(background).fontSize = 18;
            Label(board).fontSize = 18;
            board.gameObject.SetActive(false);
        }

        private static TextMeshProUGUI Label(Button button) => button.GetComponentInChildren<TextMeshProUGUI>(true);
    }
}
