using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ARFunctionLab
{
    /// <summary>Optional Quest shortcuts that supplement, rather than replace, the visible UI.</summary>
    public class QuestGraphControls : MonoBehaviour
    {
        public const float DeadZone = 0.25f;
        public const float RotationSpeed = 55f;
        public const float ScaleStep = 1.15f;
        public const float HandGestureStart = 0.72f;
        public const float HandGestureRelease = 0.48f;

        private GraphViewport viewport;
        private Action resetView;
        private InputAction rotateAction;
        private InputAction resetAction;
        private InputAction enlargeAction;
        private InputAction reduceAction;
        private InputAction leftHandTracked;
        private InputAction rightHandTracked;
        private InputAction leftHandPosition;
        private InputAction rightHandPosition;
        private InputAction leftHandPinch;
        private InputAction rightHandPinch;
        private bool handGestureActive;
        private Vector3 previousHandSeparation;
        private Vector3 previousHandMidpoint;

        public void Initialize(GraphViewport target, Action reset)
        {
            viewport = target;
            resetView = reset;
            rotateAction = new InputAction(
                "Rotate graph",
                InputActionType.Value,
                "<XRController>{RightHand}/thumbstick");
            resetAction = new InputAction(
                "Reset graph view",
                InputActionType.Button,
                "<XRController>{RightHand}/thumbstickClicked");
            enlargeAction = new InputAction(
                "Enlarge graph",
                InputActionType.Button,
                "<XRController>{RightHand}/primaryButton");
            reduceAction = new InputAction(
                "Reduce graph",
                InputActionType.Button,
                "<XRController>{RightHand}/secondaryButton");
            leftHandTracked = HandAction("Left hand tracked", "LeftHand", "isTracked", InputActionType.Button);
            rightHandTracked = HandAction("Right hand tracked", "RightHand", "isTracked", InputActionType.Button);
            leftHandPosition = HandAction("Left hand position", "LeftHand", "devicePosition", InputActionType.Value);
            rightHandPosition = HandAction("Right hand position", "RightHand", "devicePosition", InputActionType.Value);
            leftHandPinch = HandAction("Left hand pinch", "LeftHand", "pinchStrengthIndex", InputActionType.Value);
            rightHandPinch = HandAction("Right hand pinch", "RightHand", "pinchStrengthIndex", InputActionType.Value);
            resetAction.performed += OnReset;
            enlargeAction.performed += OnEnlarge;
            reduceAction.performed += OnReduce;
            rotateAction.Enable();
            resetAction.Enable();
            enlargeAction.Enable();
            reduceAction.Enable();
            leftHandTracked.Enable();
            rightHandTracked.Enable();
            leftHandPosition.Enable();
            rightHandPosition.Enable();
            leftHandPinch.Enable();
            rightHandPinch.Enable();
        }

        private void Update()
        {
            if (viewport == null || rotateAction == null) return;
            float delta = RotationDelta(rotateAction.ReadValue<Vector2>().x, Time.deltaTime);
            if (delta != 0) viewport.Rotate(delta);
            UpdateHandGesture();
        }

        public static float RotationDelta(float horizontal, float seconds)
        {
            return Mathf.Abs(horizontal) <= DeadZone ? 0 : horizontal * RotationSpeed * seconds;
        }

        /// <summary>
        /// Both index pinches form an invisible two-hand grab around the graph. The lower release
        /// threshold prevents tracking noise from ending the gesture immediately after it starts.
        /// </summary>
        public static bool ShouldUseHandGesture(
            bool alreadyActive,
            bool leftTracked,
            bool rightTracked,
            float leftPinch,
            float rightPinch)
        {
            float threshold = alreadyActive ? HandGestureRelease : HandGestureStart;
            return leftTracked && rightTracked && leftPinch >= threshold && rightPinch >= threshold;
        }

        public static float HandRotationDelta(Vector3 previousSeparation, Vector3 currentSeparation)
        {
            Vector2 previous = new Vector2(previousSeparation.x, previousSeparation.z);
            Vector2 current = new Vector2(currentSeparation.x, currentSeparation.z);
            if (previous.sqrMagnitude < 0.0025f || current.sqrMagnitude < 0.0025f) return 0;
            float before = Mathf.Atan2(previous.y, previous.x) * Mathf.Rad2Deg;
            float now = Mathf.Atan2(current.y, current.x) * Mathf.Rad2Deg;
            float delta = Mathf.DeltaAngle(before, now);
            return Mathf.Abs(delta) < 0.15f ? 0 : delta;
        }

        public static float HandScaleFactor(Vector3 previousSeparation, Vector3 currentSeparation)
        {
            float before = previousSeparation.magnitude;
            float now = currentSeparation.magnitude;
            if (before < 0.05f || now < 0.05f) return 1;
            float factor = now / before;
            if (Mathf.Abs(factor - 1) < 0.004f) return 1;
            return Mathf.Clamp(factor, 0.94f, 1.06f);
        }

        public static Vector3 HandTranslationDelta(Vector3 previousMidpoint, Vector3 currentMidpoint)
        {
            Vector3 delta = currentMidpoint - previousMidpoint;
            if (delta.sqrMagnitude < 0.000001f) return Vector3.zero;
            // Reject a single-frame tracking jump without making ordinary hand movement lag.
            return Vector3.ClampMagnitude(delta, 0.08f);
        }

        private void UpdateHandGesture()
        {
            if (SpatialPanelDragHandle.IsDragging || viewport.IsRotatingWithRing)
            {
                StopHandGesture();
                return;
            }
            bool useGesture = ShouldUseHandGesture(
                handGestureActive,
                leftHandTracked.ReadValue<float>() > 0.5f,
                rightHandTracked.ReadValue<float>() > 0.5f,
                leftHandPinch.ReadValue<float>(),
                rightHandPinch.ReadValue<float>());
            if (!useGesture)
            {
                StopHandGesture();
                return;
            }

            Vector3 left = leftHandPosition.ReadValue<Vector3>();
            Vector3 right = rightHandPosition.ReadValue<Vector3>();
            Vector3 separation = right - left;
            Vector3 midpoint = (left + right) * 0.5f;
            if (!handGestureActive)
            {
                handGestureActive = true;
                PointerPresence.HandPointersSuppressed = true;
                previousHandSeparation = separation;
                previousHandMidpoint = midpoint;
                return;
            }

            float rotation = HandRotationDelta(previousHandSeparation, separation);
            float scale = HandScaleFactor(previousHandSeparation, separation);
            Vector3 translation = HandTranslationDelta(previousHandMidpoint, midpoint);
            if (translation != Vector3.zero) viewport.TranslateBy(translation);
            if (rotation != 0) viewport.Rotate(rotation);
            if (scale != 1) viewport.ScaleBy(scale);
            previousHandSeparation = separation;
            previousHandMidpoint = midpoint;
        }

        private void StopHandGesture()
        {
            if (!handGestureActive) return;
            handGestureActive = false;
            PointerPresence.HandPointersSuppressed = false;
        }

        private static InputAction HandAction(string name, string hand, string control, InputActionType type)
        {
            return new InputAction(name, type, "<MetaAimHand>{" + hand + "}/" + control);
        }

        private void OnReset(InputAction.CallbackContext context)
        {
            if (resetView != null) resetView();
        }

        private void OnEnlarge(InputAction.CallbackContext context)
        {
            if (viewport != null) viewport.ScaleBy(ScaleStep);
        }

        private void OnReduce(InputAction.CallbackContext context)
        {
            if (viewport != null) viewport.ScaleBy(1f / ScaleStep);
        }

        private void OnDestroy()
        {
            StopHandGesture();
            if (resetAction != null)
            {
                resetAction.performed -= OnReset;
                resetAction.Disable();
                resetAction.Dispose();
            }
            if (rotateAction != null)
            {
                rotateAction.Disable();
                rotateAction.Dispose();
            }
            if (enlargeAction != null)
            {
                enlargeAction.performed -= OnEnlarge;
                enlargeAction.Disable();
                enlargeAction.Dispose();
            }
            if (reduceAction != null)
            {
                reduceAction.performed -= OnReduce;
                reduceAction.Disable();
                reduceAction.Dispose();
            }
            Dispose(leftHandTracked);
            Dispose(rightHandTracked);
            Dispose(leftHandPosition);
            Dispose(rightHandPosition);
            Dispose(leftHandPinch);
            Dispose(rightHandPinch);
        }

        private static void Dispose(InputAction action)
        {
            if (action == null) return;
            action.Disable();
            action.Dispose();
        }
    }
}
