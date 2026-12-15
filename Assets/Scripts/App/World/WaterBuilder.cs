using Treadmill.Core.Routes;
using UnityEngine;

namespace Treadmill.App.World
{
    /// <summary>Builds the water you can see (streams with their cascades, the lake) and the footbridges over the streams.</summary>
    public sealed class WaterBuilder
    {
        static readonly Color32 StreamBlue = new Color32(70, 128, 176, 0);
        static readonly Color32 LakeBlue = new Color32(52, 110, 160, 0);
        static readonly Color32 LakeShallow = new Color32(96, 158, 176, 0);
        static readonly Color32 Plank = new Color32(142, 108, 70, 255);
        static readonly Color32 Beam = new Color32(96, 72, 48, 255);

        readonly RouteGeometry geo;
        readonly Transform root;
        readonly Material lit;
        readonly Material water;

        public WaterBuilder(RouteGeometry geo, Transform root, Material lit, Material water)
        {
            this.geo = geo;
            this.root = root;
            this.lit = lit;
            this.water = water;
        }

        public void Build()
        {
            TrailTerrain terrain = geo.Terrain;
            for (int i = 0; i < terrain.Streams.Count; i++)
            {
                BuildStream(terrain.Streams[i], i);
                foreach (StreamCrossing crossing in terrain.Streams[i].Crossings) BuildBridge(crossing);
            }
            if (terrain.Lake != null) BuildLake(terrain.Lake);
        }

        void BuildStream(TrailStream stream, int index)
        {
            const float Step = 1f;
            var m = new MeshBuilder();
            float reach = (float)TrailStream.ReachM - 1f;
            // Flowing water material: ripples run downstream.
            var material = new Material(water);
            material.SetFloat("_Flow", 1.6f);

            Vector3 prevL = Vector3.zero, prevC = Vector3.zero, prevR = Vector3.zero;
            Color32 prevColor = StreamBlue;
            bool have = false;
            for (float t = -reach; t <= reach; t += Step)
            {
                double x, z, xa, za;
                stream.PointAt(t, out x, out z);
                stream.PointAt(t + 0.5, out xa, out za);
                Vector3 along = new Vector3((float)(xa - x), 0, (float)(za - z)).normalized;
                Vector3 side = new Vector3(along.z, 0, -along.x);
                float fade = (float)TrailStream.EndFade(t);
                float half = ((float)TrailStream.BedHalfWidthM + 0.55f) * Mathf.Lerp(0.15f, 1f, fade);
                float y = (float)stream.SurfaceAt(t) - (1f - fade) * 0.25f;
                Vector3 c = new Vector3((float)x, y, (float)z);
                // White water where the stream drops fast.
                float drop = (float)(stream.SurfaceAt(t + 1) - stream.SurfaceAt(t - 1)) * 0.5f;
                byte foam = (byte)(Mathf.Clamp01((drop - 0.12f) / 0.35f) * 255f);
                Color32 color = new Color32(StreamBlue.r, StreamBlue.g, StreamBlue.b, foam);
                Vector3 l = c - side * half, r = c + side * half;
                if (have)
                {
                    m.QuadUv(prevL, l, c, prevC, new Vector2(-1, t - Step), new Vector2(-1, t), new Vector2(0, t), new Vector2(0, t - Step), prevColor, color, color, prevColor);
                    m.QuadUv(prevC, c, r, prevR, new Vector2(0, t - Step), new Vector2(0, t), new Vector2(1, t), new Vector2(1, t - Step), prevColor, color, color, prevColor);
                }
                prevL = l;
                prevC = c;
                prevR = r;
                prevColor = color;
                have = true;
            }
            m.ToGameObject("Stream " + index, root, material, false);
        }

        void BuildLake(TrailLake lake)
        {
            var m = new MeshBuilder();
            const int N = 40;
            Vector3 centre = new Vector3((float)lake.X, (float)lake.Level, (float)lake.Z);
            for (int i = 0; i < N; i++)
            {
                float a0 = Mathf.PI * 2f * i / N, a1 = Mathf.PI * 2f * (i + 1) / N;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                // A little wider than the hollow, so the water's edge is where it meets the shore.
                Vector3 p0 = centre + d0 * ((float)lake.RadiusToward(d0.x, d0.z) + 1.5f);
                Vector3 p1 = centre + d1 * ((float)lake.RadiusToward(d1.x, d1.z) + 1.5f);
                m.TriUv(centre, p0, p1, Uv(centre), Uv(p0), Uv(p1), LakeBlue, LakeShallow, LakeShallow);
            }
            var material = new Material(water);
            material.SetFloat("_Flow", 0.35f);
            m.ToGameObject("Lake", root, material, false);
        }

        static Vector2 Uv(Vector3 p)
        {
            return new Vector2(p.x * 0.6f, p.z * 0.6f);
        }

        void BuildBridge(StreamCrossing crossing)
        {
            var m = new MeshBuilder();
            float from = (float)(crossing.RouteM - crossing.LengthM * 0.5), to = (float)(crossing.RouteM + crossing.LengthM * 0.5);
            const float PlankM = 0.4f;
            const float HalfWidth = RouteGeometry.PathHalfWidth;
            const float Deck = 0.05f;
            var rng = new System.Random((int)crossing.RouteM);

            for (float d = from; d < to - 0.01f; d += PlankM)
            {
                float mid = d + PlankM * 0.5f;
                Vector3 c = geo.PointAt(mid);
                Vector3 fwd = (geo.PointAt(mid + 0.5f) - geo.PointAt(mid - 0.5f)).normalized;
                Vector3 right = geo.RightAt(mid);
                Vector3 up = Vector3.Cross(fwd, right).normalized;
                Color32 wood = MeshBuilder.Shade(Plank, 0.88f + (float)rng.NextDouble() * 0.2f);
                // Top of the planks sits at the height the walker is carried at.
                m.Box(c + up * (Deck - 0.04f), right * HalfWidth, up * 0.04f, fwd * (PlankM * 0.5f - 0.015f), wood);
            }

            // Two long beams under the planks, a rail on each side.
            for (int side = -1; side <= 1; side += 2)
            {
                const float Seg = 1.2f;
                for (float d = from; d < to - 0.01f; d += Seg)
                {
                    float d1 = Mathf.Min(to, d + Seg);
                    Vector3 a = geo.PointAt(d) + geo.RightAt(d) * (side * (HalfWidth - 0.25f));
                    Vector3 b = geo.PointAt(d1) + geo.RightAt(d1) * (side * (HalfWidth - 0.25f));
                    BoxBetween(m, a + Vector3.down * 0.17f, b + Vector3.down * 0.17f, 0.09f, 0.13f, Beam);
                    Vector3 ra = geo.PointAt(d) + geo.RightAt(d) * (side * (HalfWidth - 0.06f));
                    Vector3 rb = geo.PointAt(d1) + geo.RightAt(d1) * (side * (HalfWidth - 0.06f));
                    BoxBetween(m, ra + Vector3.up * 1.0f, rb + Vector3.up * 1.0f, 0.045f, 0.045f, Beam);
                    BoxBetween(m, ra + Vector3.up * 0.55f, rb + Vector3.up * 0.55f, 0.03f, 0.03f, Beam);
                }
                int posts = Mathf.Max(2, Mathf.RoundToInt((to - from) / 1.8f) + 1);
                for (int k = 0; k < posts; k++)
                {
                    float d = Mathf.Lerp(from, to, k / (float)(posts - 1));
                    Vector3 p = geo.PointAt(d) + geo.RightAt(d) * (side * (HalfWidth - 0.06f));
                    m.Box(p + Vector3.up * 0.45f, new Vector3(0.1f, 1.2f, 0.1f), Beam);
                }
            }
            m.ToGameObject("Footbridge " + Mathf.RoundToInt((float)crossing.RouteM), root, lit);
        }

        /// <summary>A beam from a to b with the given half thickness sideways and vertically.</summary>
        public static void BoxBetween(MeshBuilder m, Vector3 a, Vector3 b, float halfWide, float halfTall, Color32 color)
        {
            Vector3 along = b - a;
            if (along.sqrMagnitude < 1e-8f) return;
            Vector3 dir = along.normalized;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            side = side.sqrMagnitude < 1e-6f ? Vector3.right : side.normalized;
            Vector3 up = Vector3.Cross(dir, side).normalized;
            m.Box((a + b) * 0.5f, side * halfWide, up * halfTall, along * 0.5f, color);
        }
    }
}
