using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ARFunctionLab
{
    public sealed class GraphRotationGizmo : MonoBehaviour
    {
        private static readonly Vector3[] Axes = { Vector3.right, Vector3.up, Vector3.forward };
        private static readonly Color[] Colors =
        {
            new Color(.94f, .18f, .19f), new Color(.22f, .86f, .31f), new Color(.20f, .52f, 1f)
        };

        private readonly XRSimpleInteractable[] rings = new XRSimpleInteractable[3];
        private readonly Material[] colors = new Material[3];
        private Transform graph;
        private Transform source;
        private Mesh ringMesh;
        private Mesh hitMesh;
        private Material sphereMaterial;
        private int selected = -1;
        private Quaternion initialRotation;
        private Vector3 initialHand;
        private Vector3 dragDirection;
        private Vector3 rotationAxis;
        private Vector3 viewForward;

        public bool IsRotating => selected >= 0;

        internal void Initialize(Transform target)
        {
            graph = target;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
            {
                enabled = false;
                return;
            }

            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Gray rotation sphere";
            sphere.transform.SetParent(transform, false);
            sphere.transform.localScale = Vector3.one * .138f;
            sphere.GetComponent<Collider>().enabled = false;
            Destroy(sphere.GetComponent<Collider>());
            sphereMaterial = new Material(lit);
            sphereMaterial.SetColor("_BaseColor", new Color(.53f, .55f, .58f));
            sphereMaterial.SetFloat("_Smoothness", .25f);
            sphere.GetComponent<MeshRenderer>().sharedMaterial = sphereMaterial;

            ringMesh = MakeRing(.006f);
            hitMesh = MakeRing(.015f);
            for (int i = 0; i < rings.Length; i++)
            {
                var ring = new GameObject("Rotation axis " + "XYZ"[i],
                    typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                ring.transform.SetParent(transform, false);
                ring.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, Axes[i]);
                ring.GetComponent<MeshFilter>().sharedMesh = ringMesh;
                ring.GetComponent<MeshCollider>().sharedMesh = hitMesh;
                colors[i] = new Material(lit);
                colors[i].SetColor("_BaseColor", Colors[i]);
                colors[i].EnableKeyword("_EMISSION");
                colors[i].SetColor("_EmissionColor", Colors[i] * .35f);
                MeshRenderer renderer = ring.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = colors[i];
                renderer.shadowCastingMode = ShadowCastingMode.Off;

                rings[i] = ring.AddComponent<XRSimpleInteractable>();
            }
        }

        internal void Position(Vector3 position, Quaternion facing)
        {
            if (IsRotating) return;
            viewForward = facing * Vector3.forward;
            transform.SetPositionAndRotation(position, facing * Quaternion.Euler(0f, -28f, 0f));
        }

        private void Update()
        {
            if (selected >= 0)
            {
                if (source == null || !rings[selected].isSelected)
                {
                    colors[selected].SetColor("_BaseColor", Colors[selected]);
                    selected = -1;
                    source = null;
                }
                else
                {
                    graph.rotation = RotationFromHand(initialRotation, rotationAxis, dragDirection, source.position - initialHand);
                    return;
                }
            }

            if (SpatialPanelDragHandle.IsDragging) return;
            for (int i = 0; i < rings.Length; i++)
            {
                XRSimpleInteractable ring = rings[i];
                if (ring == null) continue;
                colors[i].SetColor("_BaseColor", ring.isHovered ? Color.Lerp(Colors[i], Color.white, .55f) : Colors[i]);
                if (!ring.isSelected || ring.interactorsSelecting.Count == 0) continue;

                IXRSelectInteractor interactor = ring.interactorsSelecting[0];
                source = interactor is XRRayInteractor ray && ray.rayOriginTransform != null
                    ? ray.rayOriginTransform : interactor.transform;
                if (source == null) continue;

                selected = i;
                colors[i].SetColor("_BaseColor", Color.white);
                initialRotation = graph.rotation;
                initialHand = source.position;
                dragDirection = viewForward;
                rotationAxis = ring.transform.forward;
                break;
            }
        }

        public static Quaternion RotationFromHand(Quaternion start, Vector3 axis, Vector3 forward, Vector3 handDelta)
        {
            const float degreesPerMeter = 360f;
            return Quaternion.AngleAxis(Vector3.Dot(handDelta, forward) * degreesPerMeter, axis) * start;
        }

        private static Mesh MakeRing(float radius)
        {
            const int segments = 64;
            const int sides = 8;
            const float ringRadius = .109f;
            var vertices = new Vector3[segments * sides];
            var triangles = new int[segments * sides * 6];
            int triangle = 0;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * 2f * Mathf.PI / segments;
                Vector3 radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                for (int j = 0; j < sides; j++)
                {
                    float cross = j * 2f * Mathf.PI / sides;
                    int a = i * sides + j;
                    vertices[a] = radial * (ringRadius + radius * Mathf.Cos(cross)) +
                        Vector3.forward * (radius * Mathf.Sin(cross));
                    int b = ((i + 1) % segments) * sides + j;
                    int c = i * sides + (j + 1) % sides;
                    int d = ((i + 1) % segments) * sides + (j + 1) % sides;
                    triangles[triangle++] = a;
                    triangles[triangle++] = b;
                    triangles[triangle++] = c;
                    triangles[triangle++] = b;
                    triangles[triangle++] = d;
                    triangles[triangle++] = c;
                }
            }

            var mesh = new Mesh { name = "Rotation ring", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            return mesh;
        }

        private void OnDestroy()
        {
            if (ringMesh != null) Destroy(ringMesh);
            if (hitMesh != null) Destroy(hitMesh);
            if (sphereMaterial != null) Destroy(sphereMaterial);
            foreach (Material material in colors)
                if (material != null) Destroy(material);
        }
    }
}
