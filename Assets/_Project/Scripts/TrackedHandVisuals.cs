using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Hands;

namespace ARFunctionLab
{
    public sealed class TrackedHandVisuals : MonoBehaviour
    {
        private static readonly XRHandJointID[][] Fingers =
        {
            new[] { XRHandJointID.ThumbMetacarpal, XRHandJointID.ThumbProximal, XRHandJointID.ThumbDistal, XRHandJointID.ThumbTip },
            new[] { XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip },
            new[] { XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip },
            new[] { XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip },
            new[] { XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip }
        };

        private readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();
        private XRHandSubsystem tracking;
        private Material material;
        private Mesh mesh;
        private Hand left;
        private Hand right;
        private int lastTrackingState = -1;

        private void Awake()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                enabled = false;
                return;
            }

            material = new Material(shader);
            material.SetColor("_BaseColor", new Color(.32f, .66f, .83f));
            material.SetFloat("_Smoothness", .24f);

            var sample = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sample.SetActive(false);
            mesh = sample.GetComponent<MeshFilter>().sharedMesh;
            Destroy(sample);

            left = new Hand("Left tracked hand", transform, mesh, material);
            right = new Hand("Right tracked hand", transform, mesh, material);
        }

        private void LateUpdate()
        {
            if (tracking == null || !tracking.running)
            {
                SubsystemManager.GetSubsystems(subsystems);
                tracking = subsystems.Find(candidate => candidate.running);
            }

            XRHand leftHand = tracking != null ? tracking.leftHand : default;
            XRHand rightHand = tracking != null ? tracking.rightHand : default;
            int state = tracking == null ? 0 : 1 + (leftHand.isTracked ? 1 : 0) + (rightHand.isTracked ? 2 : 0);
            if (lastTrackingState != state)
            {
                lastTrackingState = state;
                Debug.Log($"AR Function Lab hand tracking: subsystem={tracking != null}, left={leftHand.isTracked}, right={rightHand.isTracked}");
            }
            left.Update(leftHand);
            right.Update(rightHand);
        }

        private void OnDisable()
        {
            left?.Hide();
            right?.Hide();
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }

        private sealed class Hand
        {
            private readonly GameObject root;
            private readonly Transform palm;
            private readonly Transform[,] links = new Transform[Fingers.Length, 3];

            public Hand(string name, Transform parent, Mesh mesh, Material material)
            {
                root = new GameObject(name);
                root.transform.SetParent(parent, false);
                palm = MakePart("Palm", mesh, material);
                for (int finger = 0; finger < Fingers.Length; finger++)
                    for (int link = 0; link < links.GetLength(1); link++)
                        links[finger, link] = MakePart(Fingers[finger][link].ToString(), mesh, material);
                Hide();
            }

            private Transform MakePart(string name, Mesh mesh, Material material)
            {
                var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(root.transform, false);
                part.GetComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = part.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                return part.transform;
            }

            public void Hide() => root.SetActive(false);

            public void Update(XRHand hand)
            {
                if (!hand.isTracked)
                {
                    Hide();
                    return;
                }

                root.SetActive(true);
                UpdatePalm(hand);
                for (int finger = 0; finger < Fingers.Length; finger++)
                {
                    XRHandJointID[] chain = Fingers[finger];
                    for (int link = 0; link < links.GetLength(1); link++)
                    {
                        Transform segment = links[finger, link];
                        bool fromValid = hand.GetJoint(chain[link]).TryGetPose(out Pose from);
                        bool toValid = hand.GetJoint(chain[link + 1]).TryGetPose(out Pose to);
                        if (!fromValid || !toValid)
                        {
                            segment.gameObject.SetActive(false);
                            continue;
                        }

                        Vector3 delta = to.position - from.position;
                        float width = (finger == 0 ? .021f : finger == 4 ? .014f : .017f) - .002f * link;
                        if (delta.sqrMagnitude < .000001f)
                        {
                            segment.gameObject.SetActive(false);
                            continue;
                        }
                        segment.SetLocalPositionAndRotation((from.position + to.position) * .5f,
                            Quaternion.FromToRotation(Vector3.up, delta.normalized));
                        segment.localScale = new Vector3(width, delta.magnitude + width * .55f, width);
                        segment.gameObject.SetActive(true);
                    }
                }
            }

            private void UpdatePalm(XRHand hand)
            {
                if (!hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out Pose wrist) ||
                    !hand.GetJoint(XRHandJointID.MiddleProximal).TryGetPose(out Pose middle) ||
                    !hand.GetJoint(XRHandJointID.IndexProximal).TryGetPose(out Pose index) ||
                    !hand.GetJoint(XRHandJointID.LittleProximal).TryGetPose(out Pose little))
                {
                    palm.gameObject.SetActive(false);
                    return;
                }

                Vector3 knuckles = (index.position + middle.position + little.position) / 3f;
                Vector3 forward = knuckles - wrist.position;
                Vector3 normal = Vector3.Cross(forward, index.position - little.position);
                bool valid = forward.sqrMagnitude > .000001f && normal.sqrMagnitude > .00000001f;
                palm.gameObject.SetActive(valid);
                if (!valid) return;
                palm.SetLocalPositionAndRotation((wrist.position + knuckles) * .5f,
                    Quaternion.LookRotation(forward, normal));
                palm.localScale = new Vector3(Vector3.Distance(index.position, little.position) + .025f,
                    .025f, forward.magnitude + .024f);
            }
        }
    }
}
