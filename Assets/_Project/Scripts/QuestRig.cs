using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace ARFunctionLab
{
    public class QuestRig : MonoBehaviour
    {
        internal IEnumerator PlaceContent(Camera camera, Transform panel, Transform graph, ClassroomStage classroom)
        {
            if (classroom != null)
            {
                panel.SetPositionAndRotation(classroom.FormulaPosition, Quaternion.identity);
                graph.SetPositionAndRotation(classroom.SurfacePosition, Quaternion.identity);
                yield break;
            }

            panel.gameObject.SetActive(false);
            graph.gameObject.SetActive(false);
            bool tracked = false;
            while (!tracked)
            {
                UnityEngine.XR.InputDevice head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out tracked);
                yield return null;
            }
            Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.1f) forward = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            panel.position = camera.transform.position + forward * 1.5f - right * 0.55f - Vector3.up * 0.18f;
            panel.rotation = Quaternion.LookRotation(forward, Vector3.up);
            graph.position = camera.transform.position + forward * 1.8f + right * 0.55f - Vector3.up * 0.3f;
            graph.rotation = Quaternion.LookRotation(forward, Vector3.up);
            panel.gameObject.SetActive(true);
            graph.gameObject.SetActive(true);
        }

        internal Camera Build(Material rayMaterial, ClassroomStage classroom)
        {
            GameObject rig = new GameObject("XR Origin");
            rig.SetActive(false);
            rig.transform.SetParent(transform, false);
            XROrigin origin = rig.AddComponent<XROrigin>();
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            GameObject offset = new GameObject("Camera Offset");
            offset.transform.SetParent(rig.transform, false);
            origin.CameraFloorOffsetObject = offset;
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(offset.transform, false);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 30;
            camera.allowHDR = false;
            cameraObject.AddComponent<AudioListener>();
            AddTracking(cameraObject, "<XRHMD>/centerEyePosition", "<XRHMD>/centerEyeRotation");
            cameraObject.AddComponent<ARCameraManager>();
            origin.Camera = camera;
            XRInteractionManager manager = rig.AddComponent<XRInteractionManager>();
            XRRayInteractor leftController = Controller(offset.transform, "LeftHand", manager, rayMaterial);
            XRRayInteractor rightController = Controller(offset.transform, "RightHand", manager, rayMaterial);
            HandPointer(offset.transform, "LeftHand", manager, rayMaterial);
            HandPointer(offset.transform, "RightHand", manager, rayMaterial);
            offset.AddComponent<TrackedHandVisuals>();
            if (classroom != null)
            {
                classroom.Ink.BindControllers(leftController, rightController);
                Vector3 start = classroom.PlayerStart;
                rig.transform.position = new Vector3(start.x, classroom.Interior.min.y, start.z);
                cameraObject.transform.localPosition = Vector3.up * (start.y - classroom.Interior.min.y);
                rig.AddComponent<ClassroomCameraBoundary>().Initialize(camera,
                    classroom.Interior, start, rig.transform);
            }
            new GameObject("AR Session", typeof(ARSession));
            rig.SetActive(true);
            return camera;
        }

        private void AddTracking(GameObject target, string position, string rotation)
        {
            TrackedPoseDriver driver = target.AddComponent<TrackedPoseDriver>();
            driver.ignoreTrackingState = true;
            driver.positionInput = new InputActionProperty(new InputAction("Position", InputActionType.Value, position));
            driver.rotationInput = new InputActionProperty(new InputAction("Rotation", InputActionType.Value, rotation));
        }

        private XRRayInteractor Controller(Transform parent, string hand, XRInteractionManager manager, Material material)
        {
            return Pointer(parent, hand + " Ray", "<XRController>{" + hand + "}",
                "pointerPosition", "pointerRotation", "triggerPressed", "trigger", false, null, manager, material);
        }

        /// <summary>
        /// A pinch-aim pointer for tracked hands. MetaAimHand is the aim pose the Meta hand
        /// tracking aim feature publishes, so the hand drives the same interactors as a controller
        /// and every interaction built on XRI works unchanged.
        /// </summary>
        private void HandPointer(Transform parent, string hand, XRInteractionManager manager, Material material)
        {
            Pointer(parent, hand + " Hand Ray", "<MetaAimHand>{" + hand + "}",
                "devicePosition", "deviceRotation", "indexPressed", "pinchStrengthIndex",
                true, "<XRController>{" + hand + "}", manager, material);
        }

        private XRRayInteractor Pointer(
            Transform parent,
            string label,
            string device,
            string position,
            string rotation,
            string press,
            string strength,
            bool isHandPointer,
            string suppressorDevice,
            XRInteractionManager manager,
            Material material)
        {
            GameObject controller = new GameObject(label);
            controller.transform.SetParent(parent, false);
            AddTracking(controller, device + "/" + position, device + "/" + rotation);
            XRRayInteractor ray = controller.AddComponent<XRRayInteractor>();
            ray.interactionManager = manager;
            ray.enableUIInteraction = true;
            ray.maxRaycastDistance = 6;

            // UI presses and 3D selections are separate inputs in XRI. The trigger was already
            // wired to UI, but the cutting-plane interactable also needs the select input.
            string performedControl = isHandPointer ? strength : press;
            string pressInteraction = isHandPointer ? "press(pressPoint=0.65)" : null;
            ray.selectInput = new XRInputButtonReader();
            ray.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputAction;
            ray.selectInput.inputActionPerformed = new InputAction(
                label + " Select", InputActionType.Button, device + "/" + performedControl, pressInteraction);
            ray.selectInput.inputActionValue = new InputAction(label + " Select Value", InputActionType.Value, device + "/" + strength);

            ray.uiPressInput = new XRInputButtonReader();
            ray.uiPressInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputAction;
            ray.uiPressInput.inputActionPerformed = new InputAction(
                label + " UI Press", InputActionType.Button, device + "/" + performedControl, pressInteraction);
            ray.uiPressInput.inputActionValue = new InputAction(label + " UI Value", InputActionType.Value, device + "/" + strength);
            LineRenderer line = controller.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.startWidth = 0.003f;
            line.endWidth = 0.001f;
            controller.AddComponent<XRInteractorLineVisual>();
            // A connected MetaAimHand can remain present after its tracking is lost, so use the
            // actual tracking flag. Give the matching controller priority during mode hand-off.
            PointerPresence presence = controller.AddComponent<PointerPresence>();
            presence.isHandPointer = isHandPointer;
            presence.trackedProbe = new InputAction(label + " Tracked", InputActionType.Button, device + "/isTracked");
            if (!string.IsNullOrEmpty(suppressorDevice))
            {
                presence.suppressorTrackedProbe = new InputAction(
                    label + " Suppressor Tracked", InputActionType.Button, suppressorDevice + "/isTracked");
            }
            return ray;
        }
    }
}
