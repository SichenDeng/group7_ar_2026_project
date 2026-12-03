using UnityEngine;

namespace ARFunctionLab
{
    public class FaceCamera : MonoBehaviour
    {
        private void LateUpdate()
        {
            if (Camera.main != null)
                transform.rotation = UprightRotation(Camera.main.transform.forward, transform.rotation);
        }

        /// <summary>
        /// Faces graph text toward the viewer horizontally without copying headset pitch or roll.
        /// This keeps spatial labels anchored and level when the user tilts their head.
        /// </summary>
        public static Quaternion UprightRotation(Vector3 cameraForward, Quaternion fallback)
        {
            Vector3 levelForward = Vector3.ProjectOnPlane(cameraForward, Vector3.up);
            if (levelForward.sqrMagnitude < 0.0001f) return fallback;
            return Quaternion.LookRotation(levelForward.normalized, Vector3.up);
        }
    }
}
