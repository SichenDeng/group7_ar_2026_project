using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace ARFunctionLab
{
    /// <summary>
    /// Shows a pointer only while its pose is actively tracked. A hand device can stay connected
    /// after tracking is lost, so device presence alone is not enough and leaves a frozen ray.
    /// Hand pointers can also be suppressed by the matching controller during seamless switching.
    /// </summary>
    public class PointerPresence : MonoBehaviour
    {
        public static bool HandPointersSuppressed { get; set; }

        public InputAction trackedProbe;
        public InputAction suppressorTrackedProbe;
        public bool isHandPointer;

        private XRRayInteractor interactor;
        private XRInteractorLineVisual visual;
        private LineRenderer line;
        private bool resolved;
        private bool applied;
        private bool present;

        private void Update()
        {
            if (trackedProbe == null) return;
            if (!trackedProbe.enabled) trackedProbe.Enable();
            if (suppressorTrackedProbe != null && !suppressorTrackedProbe.enabled)
                suppressorTrackedProbe.Enable();
            if (!resolved)
            {
                resolved = true;
                interactor = GetComponent<XRRayInteractor>();
                visual = GetComponent<XRInteractorLineVisual>();
                line = GetComponent<LineRenderer>();
            }

            bool sourceTracked = trackedProbe.controls.Count > 0 && trackedProbe.ReadValue<float>() > 0.5f;
            bool suppressorTracked = suppressorTrackedProbe != null &&
                                     suppressorTrackedProbe.controls.Count > 0 &&
                                     suppressorTrackedProbe.ReadValue<float>() > 0.5f;
            bool now = ShouldEnable(
                sourceTracked,
                suppressorTracked,
                isHandPointer && HandPointersSuppressed);
            if (applied && now == present) return;
            applied = true;
            present = now;
            if (interactor != null) interactor.enabled = now;
            if (visual != null) visual.enabled = now;
            if (line != null) line.enabled = now;
        }

        private void OnDestroy()
        {
            Dispose(trackedProbe);
            Dispose(suppressorTrackedProbe);
        }

        public static bool ShouldEnable(
            bool sourceTracked,
            bool suppressorTracked,
            bool handPointersSuppressed = false)
        {
            return sourceTracked && !suppressorTracked && !handPointersSuppressed;
        }

        private static void Dispose(InputAction action)
        {
            if (action == null) return;
            action.Disable();
            action.Dispose();
        }
    }
}
