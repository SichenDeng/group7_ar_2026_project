using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace ARFunctionLab
{
    [DisallowMultipleComponent]
    public sealed class ThreeFingerPenGrab : MonoBehaviour
    {
        [SerializeField] private Transform gripPoint;
        [SerializeField] private Transform penTip;

        [Tooltip("The transform used for the headset's tracking space. Defaults to XR Origin's camera parent.")]
        [SerializeField] private Transform trackingSpace;

        [Header("Grip distances (meters)")]
        [SerializeField, Min(0.001f)] private float grabRadius = 0.075f;
        [SerializeField, Min(0.001f)] private float thumbIndexDistance = 0.040f;
        [SerializeField, Min(0.001f)] private float thumbMiddleDistance = 0.055f;
        [SerializeField, Min(0.001f)] private float indexMiddleDistance = 0.050f;
        [SerializeField, Min(0f)] private float releaseMargin = 0.020f;
        [SerializeField, Min(0f)] private float releaseGrace = 0.12f;

        private readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();
        private XRHandSubsystem hands;
        private Pose parkedPose;
        private float lastValidHold;
        private bool heldByLeftHand;

        public bool IsHeld { get; private set; }
        public bool HasTrackedGrip { get; private set; }
        public Transform PenTip => penTip;

        internal bool TryGetFreeHand(out XRHand hand)
        {
            hand = default;
            if (!IsHeld || hands == null || !hands.running) return false;
            hand = heldByLeftHand ? hands.rightHand : hands.leftHand;
            return hand.isTracked;
        }

        internal void Bind(Transform grip, Transform tip)
        {
            gripPoint = grip;
            penTip = tip;
        }

        private void Reset()
        {
            gripPoint = transform.Find("GripPoint");
            penTip = transform.Find("PenTip");
        }

        private void Awake()
        {
            parkedPose = new Pose(transform.localPosition, transform.localRotation);
            if (gripPoint == null) gripPoint = transform.Find("GripPoint");
            if (penTip == null) penTip = transform.Find("PenTip");
            if (gripPoint == null || penTip == null ||
                gripPoint == transform || penTip == transform || gripPoint == penTip ||
                !gripPoint.IsChildOf(transform) || !penTip.IsChildOf(transform))
            {
                Debug.LogError("Assign the separate GripPoint and PenTip children on the marker.", this);
                enabled = false;
            }
        }

        private void LateUpdate()
        {
            HandTips left = default;
            HandTips right = default;
            bool hasSpace = ResolveTrackingSpace();
            if (hasSpace && ResolveHands())
            {
                if (!IsHeld || heldByLeftHand) ReadHand(hands.leftHand, out left);
                if (!IsHeld || !heldByLeftHand) ReadHand(hands.rightHand, out right);
            }

            if (IsHeld)
            {
                HandTips heldHand = heldByLeftHand ? left : right;
                HasTrackedGrip = TryGetGrip(heldHand, releaseMargin, out Pose heldPose);
                if (HasTrackedGrip)
                {
                    lastValidHold = Time.unscaledTime;
                    AlignMarker(heldPose);
                }
                else if (Time.unscaledTime - lastValidHold >= releaseGrace)
                {
                    ReturnToTray();
                }
                return;
            }

            bool canGrabLeft = TryGetPickup(left, out Pose leftPose);
            bool canGrabRight = TryGetPickup(right, out Pose rightPose);
            if (!canGrabLeft && !canGrabRight) return;

            heldByLeftHand = canGrabLeft && (!canGrabRight ||
                (leftPose.position - gripPoint.position).sqrMagnitude <=
                (rightPose.position - gripPoint.position).sqrMagnitude);
            IsHeld = true;
            HasTrackedGrip = true;
            lastValidHold = Time.unscaledTime;
            AlignMarker(heldByLeftHand ? leftPose : rightPose);
        }

        private bool ResolveTrackingSpace()
        {
            if (trackingSpace != null) return true;
            XROrigin origin = FindFirstObjectByType<XROrigin>();
            if (origin == null || origin.Camera == null) return false;
            trackingSpace = origin.Camera.transform.parent;
            return trackingSpace != null;
        }

        private bool ResolveHands()
        {
            if (hands != null && hands.running) return true;
            SubsystemManager.GetSubsystems(subsystems);
            hands = subsystems.Find(subsystem => subsystem.running);
            return hands != null;
        }

        private struct HandTips
        {
            public bool Tracked;
            public Vector3 Thumb;
            public Vector3 Index;
            public Vector3 Middle;
            public Vector3 IndexProximal;
        }

        private static void ReadHand(XRHand hand, out HandTips tips)
        {
            tips = default;
            if (!hand.isTracked ||
                !hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumb) ||
                !hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose index) ||
                !hand.GetJoint(XRHandJointID.MiddleTip).TryGetPose(out Pose middle) ||
                !hand.GetJoint(XRHandJointID.IndexProximal).TryGetPose(out Pose proximal))
                return;

            tips = new HandTips
            {
                Tracked = true,
                Thumb = thumb.position,
                Index = index.position,
                Middle = middle.position,
                IndexProximal = proximal.position
            };
        }

        private bool TryGetPickup(HandTips tips, out Pose pose)
        {
            if (!TryGetGrip(tips, 0f, out pose)) return false;
            Vector3 target = trackingSpace.InverseTransformPoint(gripPoint.position);
            return Within(tips.Thumb, target, grabRadius) &&
                   Within(tips.Index, target, grabRadius) &&
                   Within(tips.Middle, target, grabRadius);
        }

        private bool TryGetGrip(HandTips tips, float margin, out Pose worldPose)
        {
            worldPose = default;
            if (!tips.Tracked ||
                !Within(tips.Thumb, tips.Index, thumbIndexDistance + margin) ||
                !Within(tips.Thumb, tips.Middle, thumbMiddleDistance + margin) ||
                !Within(tips.Index, tips.Middle, indexMiddleDistance + margin))
                return false;

            Vector3 pinch = (tips.Thumb + tips.Index) * 0.5f;
            Vector3 forward = tips.Index - tips.IndexProximal;
            if (forward.sqrMagnitude < 0.000001f) return false;
            Vector3 up = Vector3.ProjectOnPlane(pinch - tips.Middle, forward);
            if (up.sqrMagnitude < 0.000001f) return false;

            worldPose = new Pose(trackingSpace.TransformPoint(pinch),
                trackingSpace.rotation * Quaternion.LookRotation(forward, up));
            return true;
        }

        private static bool Within(Vector3 first, Vector3 second, float distance)
        {
            return (first - second).sqrMagnitude <= distance * distance;
        }

        private void AlignMarker(Pose handPose)
        {
            // Use the authored points to derive the forward axis after Blender/Unity axis conversion.
            Vector3 forward = penTip.position - gripPoint.position;
            Vector3 up = Vector3.ProjectOnPlane(gripPoint.up, forward);
            if (up.sqrMagnitude < 0.000001f)
                up = Vector3.ProjectOnPlane(gripPoint.right, forward);

            Quaternion gripRotation = Quaternion.LookRotation(forward, up);
            transform.rotation = handPose.rotation * Quaternion.Inverse(gripRotation) * transform.rotation;
            transform.position += handPose.position - gripPoint.position;
        }

        private void OnDisable()
        {
            if (IsHeld) ReturnToTray();
        }

        private void ReturnToTray()
        {
            IsHeld = false;
            HasTrackedGrip = false;
            transform.SetLocalPositionAndRotation(parkedPose.position, parkedPose.rotation);
        }

        private void OnDrawGizmosSelected()
        {
            if (gripPoint == null) return;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(gripPoint.position, grabRadius);
        }
    }
}
