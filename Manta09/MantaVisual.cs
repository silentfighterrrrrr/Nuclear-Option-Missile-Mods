using System;
using System.Collections.Generic;
using UnityEngine;

namespace Manta09.Runtime
{
    internal static class MantaVisual
    {
        private static Mesh bodyMesh;
        private static Material graphite;
        private static Material panel;
        private static Material exhaust;

        internal static void BreakApart(Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            for (var i = 0; i < 6; i++)
            {
                var angle = i * Mathf.PI / 3f;
                var outward = rotation * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.name = "Manta-09 breakup fragment";
                shard.GetComponent<Collider>().enabled = false;
                shard.GetComponent<MeshRenderer>().sharedMaterial = i % 2 == 0 ? graphite : panel;
                shard.transform.SetPositionAndRotation(position + outward * 0.2f, rotation);
                shard.transform.localScale = new Vector3(0.075f, 0.035f, 0.44f);
                shard.AddComponent<MantaBreakupFragment>().Initialize(velocity * 0.47f + outward * 22f, outward);
                UnityEngine.Object.Destroy(shard, 0.65f);
            }
        }

        internal static void Attach(GameObject parent, bool flying)
        {
            if (bodyMesh == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader == null)
                    throw new InvalidOperationException("No compatible Manta-09 shader was found.");
                graphite = Material(shader, new Color(0.16f, 0.18f, 0.19f), 0.55f);
                panel = Material(shader, new Color(0.28f, 0.29f, 0.29f), 0.32f);
                exhaust = Material(shader, new Color(1f, 0.24f, 0.045f), 0f);
                exhaust.EnableKeyword("_EMISSION");
                exhaust.SetColor("_EmissionColor", new Color(2.8f, 0.48f, 0.03f));
                bodyMesh = Body();
            }

            var model = new GameObject("Manta-09 visual");
            model.transform.SetParent(parent.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
            model.AddComponent<MeshRenderer>().sharedMaterials = new[] { graphite, panel };

            foreach (var side in new[] { -1f, 1f })
            {
                Plate(model.transform, "Mid-wing", new Vector3(side * 0.29f, -0.04f, 0f),
                    new Vector3(0.52f, 0.031f, 0.34f), Quaternion.Euler(0f, side * 28f, 0f), panel);
            }
            for (var i = 0; i < 4; i++)
            {
                var angle = 45f + 90f * i;
                var rotation = Quaternion.Euler(0f, 0f, angle);
                Plate(model.transform, "Tail fin", rotation * new Vector3(0.21f, 0f, -0.92f),
                    new Vector3(0.24f, 0.024f, 0.29f), rotation * Quaternion.Euler(0f, 25f, 0f), graphite);
            }

            if (flying)
                Plate(model.transform, "Exhaust glow", new Vector3(0f, 0f, -1.15f),
                    new Vector3(0.17f, 0.17f, 0.15f), Quaternion.identity, exhaust, PrimitiveType.Sphere);
        }

        private static void Plate(Transform root, string name, Vector3 position, Vector3 scale,
            Quaternion rotation, Material material, PrimitiveType shape = PrimitiveType.Cube)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = name;
            part.transform.SetParent(root, false);
            part.transform.localPosition = position;
            part.transform.localRotation = rotation;
            part.transform.localScale = scale;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            UnityEngine.Object.Destroy(collider);
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static Material Material(Shader shader, Color color, float metal)
        {
            var material = new Material(shader) { color = color };
            material.SetFloat("_Metallic", metal);
            material.SetFloat("_Smoothness", 0.28f);
            return material;
        }

        private static Mesh Body()
        {
            var z = new[] { -1.12f, -1.05f, -0.76f, -0.70f, -0.36f, -0.33f, 0.45f, 0.49f, 0.65f, 0.85f, 1.03f, 1.22f };
            var radius = new[] { 0.10f, 0.15f, 0.16f, 0.16f, 0.16f, 0.16f, 0.16f, 0.16f, 0.143f, 0.113f, 0.065f, 0.005f };
            const int sides = 32;
            var vertices = new Vector3[z.Length * sides + 2];
            var body = new List<int>();
            var bands = new List<int>();
            for (var ring = 0; ring < z.Length; ring++)
            {
                for (var side = 0; side < sides; side++)
                {
                    var angle = side * Mathf.PI * 2f / sides;
                    var a = ring * sides + side;
                    vertices[a] = new Vector3(radius[ring] * Mathf.Cos(angle), radius[ring] * Mathf.Sin(angle), z[ring]);
                    if (ring == z.Length - 1)
                        continue;
                    var b = ring * sides + (side + 1) % sides;
                    var triangles = ring == 2 || ring == 4 || ring == 6 ? bands : body;
                    triangles.AddRange(new[] { a, b, b + sides, a, b + sides, a + sides });
                }
            }

            var tail = vertices.Length - 2;
            var nose = vertices.Length - 1;
            vertices[tail] = new Vector3(0f, 0f, z[0]);
            vertices[nose] = new Vector3(0f, 0f, z[z.Length - 1]);
            var lastRing = (z.Length - 1) * sides;
            for (var side = 0; side < sides; side++)
            {
                var next = (side + 1) % sides;
                body.AddRange(new[] { tail, next, side, nose, lastRing + side, lastRing + next });
            }

            var mesh = new Mesh { name = "Manta-09 body", vertices = vertices, subMeshCount = 2 };
            mesh.SetTriangles(body, 0);
            mesh.SetTriangles(bands, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    public sealed class MantaBreakupFragment : MonoBehaviour
    {
        private Vector3 velocity;
        private Vector3 tumbleAxis;

        internal void Initialize(Vector3 startingVelocity, Vector3 axis)
        {
            velocity = startingVelocity;
            tumbleAxis = axis;
        }

        private void Update()
        {
            velocity += Vector3.down * (9f * Time.deltaTime);
            transform.position += velocity * Time.deltaTime;
            transform.Rotate(tumbleAxis, 480f * Time.deltaTime, Space.World);
        }
    }
}
