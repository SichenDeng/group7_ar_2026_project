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

        private GraphViewport viewport;
        private Action resetView;
        private InputAction rotateAction;
        private InputAction resetAction;
        private InputAction enlargeAction;
        private InputAction reduceAction;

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
            resetAction.performed += OnReset;
            enlargeAction.performed += OnEnlarge;
            reduceAction.performed += OnReduce;
            rotateAction.Enable();
            resetAction.Enable();
            enlargeAction.Enable();
            reduceAction.Enable();
        }

        private void Update()
        {
            if (viewport == null || rotateAction == null) return;
            float delta = RotationDelta(rotateAction.ReadValue<Vector2>().x, Time.deltaTime);
            if (delta != 0) viewport.Rotate(delta);
        }

        public static float RotationDelta(float horizontal, float seconds)
        {
            return Mathf.Abs(horizontal) <= DeadZone ? 0 : horizontal * RotationSpeed * seconds;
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
        }
    }
}
