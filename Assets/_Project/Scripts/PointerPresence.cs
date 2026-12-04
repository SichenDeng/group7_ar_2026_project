using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace ARFunctionLab
{
    /// <summary>
    /// Hides a pointer whose device is not present. The rig carries both controller rays and hand
    /// rays, and the tracking drivers ignore tracking state, so an absent device would otherwise
    /// leave its ray sitting at the rig origin pointing across the room.
    /// Presence is read from whether the binding resolved to any control, which covers a device
    /// that was never connected and one that has gone away.
    /// </summary>
    public class PointerPresence : MonoBehaviour
    {
        public InputAction probe;

        private XRRayInteractor interactor;
        private XRInteractorLineVisual visual;
        private LineRenderer line;
        private bool resolved;
        private bool present = true;

        private void Update()
        {
            if (probe == null) return;
            if (!probe.enabled) probe.Enable();
            if (!resolved)
            {
                resolved = true;
                interactor = GetComponent<XRRayInteractor>();
                visual = GetComponent<XRInteractorLineVisual>();
                line = GetComponent<LineRenderer>();
            }

            bool now = probe.controls.Count > 0;
            if (now == present) return;
            present = now;
            if (interactor != null) interactor.enabled = now;
            if (visual != null) visual.enabled = now;
            if (line != null) line.enabled = now;
        }

        private void OnDestroy()
        {
            if (probe == null) return;
            probe.Disable();
            probe.Dispose();
        }
    }
}
