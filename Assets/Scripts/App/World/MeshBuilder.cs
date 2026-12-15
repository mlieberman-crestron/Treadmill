using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Treadmill.App.World
{
    /// <summary>
    /// Collects flat-shaded, vertex-coloured triangles. Normals are set
    /// explicitly and oriented toward a hint, so the result does not depend on
    /// triangle winding (the trail shaders draw both faces).
    /// </summary>
    public sealed class MeshBuilder
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> triangles = new List<int>();
        readonly List<Vector2> uvs = new List<Vector2>();

        public int VertexCount { get { return vertices.Count; } }

        /// <param name="outward">Rough direction the face should look toward.</param>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Color32 color, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            n.Normalize();
            if (Vector3.Dot(n, outward) < 0)
            {
                n = -n;
                Vector3 t = b;
                b = c;
                c = t;
            }
            int i = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            normals.Add(n);
            normals.Add(n);
            normals.Add(n);
            colors.Add(color);
            colors.Add(color);
            colors.Add(color);
            triangles.Add(i);
            triangles.Add(i + 1);
            triangles.Add(i + 2);
        }

        /// <summary>Triangle whose three corners have their own colours (smooth gradients, e.g. the sky).</summary>
        public void TriColors(Vector3 a, Vector3 b, Vector3 c, Color32 ca, Color32 cb, Color32 cc)
        {
            int i = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            normals.Add(Vector3.up);
            normals.Add(Vector3.up);
            normals.Add(Vector3.up);
            colors.Add(ca);
            colors.Add(cb);
            colors.Add(cc);
            triangles.Add(i);
            triangles.Add(i + 1);
            triangles.Add(i + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color, Vector3 outward)
        {
            Tri(a, b, c, color, outward);
            Tri(a, c, d, color, outward);
        }

        /// <summary>A box given its centre and three half-extent vectors (which need not be axis-aligned).</summary>
        public void Box(Vector3 c, Vector3 hx, Vector3 hy, Vector3 hz, Color32 color)
        {
            Quad(c + hx - hy - hz, c + hx + hy - hz, c + hx + hy + hz, c + hx - hy + hz, color, hx);
            Quad(c - hx - hy - hz, c - hx + hy - hz, c - hx + hy + hz, c - hx - hy + hz, color, -hx);
            Quad(c - hx + hy - hz, c + hx + hy - hz, c + hx + hy + hz, c - hx + hy + hz, MeshBuilder.Shade(color, 1.08f), hy);
            Quad(c - hx - hy - hz, c + hx - hy - hz, c + hx - hy + hz, c - hx - hy + hz, MeshBuilder.Shade(color, 0.8f), -hy);
            Quad(c - hx - hy + hz, c + hx - hy + hz, c + hx + hy + hz, c - hx + hy + hz, MeshBuilder.Shade(color, 0.94f), hz);
            Quad(c - hx - hy - hz, c + hx - hy - hz, c + hx + hy - hz, c - hx + hy - hz, MeshBuilder.Shade(color, 0.9f), -hz);
        }

        /// <summary>An axis-aligned box from its centre and full size.</summary>
        public void Box(Vector3 center, Vector3 size, Color32 color)
        {
            Box(center, Vector3.right * size.x * 0.5f, Vector3.up * size.y * 0.5f, Vector3.forward * size.z * 0.5f, color);
        }

        /// <summary>Triangle with texture coordinates, for the water and glow shaders. Normal is up.</summary>
        public void TriUv(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Color32 ca, Color32 cb, Color32 cc)
        {
            while (uvs.Count < vertices.Count) uvs.Add(Vector2.zero);
            TriColors(a, b, c, ca, cb, cc);
            uvs.Add(ua);
            uvs.Add(ub);
            uvs.Add(uc);
        }

        public void QuadUv(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color32 ca, Color32 cb, Color32 cc, Color32 cd)
        {
            TriUv(a, b, c, ua, ub, uc, ca, cb, cc);
            TriUv(a, c, d, ua, uc, ud, ca, cc, cd);
        }

        /// <summary>Upright cone or tapered trunk: a ring at the base and a ring (or point) at the top.</summary>
        public void Cone(Vector3 baseCenter, float baseRadius, float topRadius, float height, int sides, Color32 color, float twist)
        {
            Vector3 top = baseCenter + Vector3.up * height;
            for (int s = 0; s < sides; s++)
            {
                float a0 = twist + Mathf.PI * 2f * s / sides;
                float a1 = twist + Mathf.PI * 2f * (s + 1) / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                Vector3 d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 outward = (d0 + d1) * 0.5f + Vector3.up * 0.3f;
                Vector3 b0 = baseCenter + d0 * baseRadius;
                Vector3 b1 = baseCenter + d1 * baseRadius;
                if (topRadius <= 0.001f)
                {
                    Tri(b0, b1, top, color, outward);
                }
                else
                {
                    Quad(b0, b1, top + d1 * topRadius, top + d0 * topRadius, color, outward);
                }
            }
        }

        /// <summary>A lumpy rock: a squashed, jittered octahedron.</summary>
        public void Rock(Vector3 center, float size, Color32 color, System.Random rng)
        {
            var p = new Vector3[6];
            Vector3[] dirs = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            for (int i = 0; i < 6; i++)
            {
                float r = size * (0.6f + (float)rng.NextDouble() * 0.7f);
                Vector3 d = dirs[i];
                if (i < 2) r *= 0.6f;
                p[i] = center + d * r;
            }
            int[,] faces =
            {
                { 0, 2, 4 }, { 0, 4, 3 }, { 0, 3, 5 }, { 0, 5, 2 },
                { 1, 4, 2 }, { 1, 3, 4 }, { 1, 5, 3 }, { 1, 2, 5 },
            };
            for (int f = 0; f < 8; f++)
            {
                Vector3 a = p[faces[f, 0]], b = p[faces[f, 1]], c = p[faces[f, 2]];
                Color32 shade = Shade(color, 0.85f + (float)rng.NextDouble() * 0.3f);
                Tri(a, b, c, shade, (a + b + c) / 3f - center);
            }
        }

        static readonly Vector3[] BlobCorners = BuildBlobCorners();
        static readonly int[] BlobFaces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };

        static Vector3[] BuildBlobCorners()
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < v.Length; i++) v[i].Normalize();
            return v;
        }

        /// <summary>A rounded lump with 20 flat faces: tree crowns, bushes, clouds. Faces are lighter on top.</summary>
        public void Blob(Vector3 center, Vector3 radii, Color32 color, System.Random rng, float lumpiness)
        {
            var p = new Vector3[12];
            for (int i = 0; i < 12; i++)
            {
                float k = 1f + ((float)rng.NextDouble() - 0.5f) * 2f * lumpiness;
                p[i] = center + Vector3.Scale(BlobCorners[i], radii) * k;
            }
            for (int f = 0; f < BlobFaces.Length; f += 3)
            {
                Vector3 a = p[BlobFaces[f]], b = p[BlobFaces[f + 1]], c = p[BlobFaces[f + 2]];
                Vector3 outward = (a + b + c) / 3f - center;
                float top = Mathf.Clamp01(outward.normalized.y * 0.5f + 0.5f);
                Tri(a, b, c, Shade(color, 0.82f + top * 0.3f + (float)rng.NextDouble() * 0.08f), outward);
            }
        }

        public static Color32 Mix(Color32 a, Color32 b, float t)
        {
            return Color32.Lerp(a, b, Mathf.Clamp01(t));
        }

        public static Color32 Shade(Color32 c, float k)
        {
            return new Color32(
                (byte)Mathf.Clamp(c.r * k, 0, 255),
                (byte)Mathf.Clamp(c.g * k, 0, 255),
                (byte)Mathf.Clamp(c.b * k, 0, 255),
                255);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            if (uvs.Count > 0)
            {
                while (uvs.Count < vertices.Count) uvs.Add(Vector2.zero);
                mesh.SetUVs(0, uvs);
            }
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public GameObject ToGameObject(string name, Transform parent, Material material)
        {
            return ToGameObject(name, parent, material, true);
        }

        /// <param name="castsShadow">False for the land itself and for small or see-through things, which only receive shadows.</param>
        public GameObject ToGameObject(string name, Transform parent, Material material, bool castsShadow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = ToMesh(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = castsShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }
    }
}
