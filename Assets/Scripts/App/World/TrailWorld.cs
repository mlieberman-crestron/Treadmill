using Treadmill.Core.Routes;
using UnityEngine;
using UnityEngine.Rendering;

namespace Treadmill.App.World
{
    /// <summary>
    /// Builds the whole hike from code: terrain strip, path, trees, rocks,
    /// segment markers, summit flag, far mountains, sky and sun. There are no
    /// art assets yet, so the look is deliberately low-poly.
    /// </summary>
    public sealed class TrailWorld
    {
        static readonly float[] Offsets = { -72, -52, -36, -24, -15, -9, -4.5f, -1.3f, 0, 1.3f, 4.5f, 9, 15, 24, 36, 52, 72 };
        const float RowStep = 4f;
        const int RowsPerChunk = 30;

        static readonly Color32 Dirt = new Color32(150, 116, 78, 255);
        static readonly Color32 Grass = new Color32(96, 142, 66, 255);
        static readonly Color32 ForestFloor = new Color32(74, 112, 58, 255);
        static readonly Color32 AlpineGrass = new Color32(150, 152, 96, 255);
        static readonly Color32 RockGrey = new Color32(128, 126, 122, 255);
        static readonly Color32 Snow = new Color32(238, 242, 248, 255);
        static readonly Color32 Trunk = new Color32(92, 66, 44, 255);
        static readonly Color32 Pine = new Color32(38, 92, 58, 255);
        static readonly Color32 PineLight = new Color32(58, 118, 66, 255);

        public static readonly Color HorizonColor = new Color(0.78f, 0.86f, 0.93f);
        static readonly Color ZenithColor = new Color(0.24f, 0.5f, 0.86f);

        readonly RouteGeometry geo;
        readonly Transform root;
        readonly Material lit;
        readonly Material sky;
        readonly Material mountains;
        Transform backdrop;

        public RouteGeometry Geometry { get { return geo; } }

        public TrailWorld(RouteProfile route)
        {
            geo = new RouteGeometry(route);
            root = new GameObject("TrailWorld").transform;

            Shader litShader = Resources.Load<Shader>("Shaders/TrailVertexLit");
            Shader skyShader = Resources.Load<Shader>("Shaders/SkyVertexUnlit");
            lit = new Material(litShader);
            lit.SetColor("_Ambient", new Color(0.42f, 0.47f, 0.56f));
            sky = new Material(skyShader);
            mountains = new Material(skyShader);
            mountains.renderQueue = (int)RenderQueue.Background + 10;

            BuildLighting();
            BuildTerrainAndScenery();
            BuildMarkers();
            BuildBackdrop();
        }

        /// <summary>Keeps the sky and far mountains centred on the camera.</summary>
        public void FollowCamera(Vector3 cameraPosition)
        {
            if (backdrop != null) backdrop.position = new Vector3(cameraPosition.x, cameraPosition.y, cameraPosition.z);
        }

        void BuildLighting()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.84f);
            sun.intensity = 0.85f;
            sun.shadows = LightShadows.None;
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HorizonColor;
            RenderSettings.fogStartDistance = 120f;
            RenderSettings.fogEndDistance = 950f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.47f, 0.56f);
        }

        // 0 at the trailhead, 1 at the summit: drives treeline and snow.
        float Altitude(float d)
        {
            return Mathf.Clamp01(d / (float)geo.Route.LengthM);
        }

        void BuildTerrainAndScenery()
        {
            int rows = Mathf.CeilToInt((geo.MaxDistance - geo.MinDistance) / RowStep);
            var rng = new System.Random(385);
            int chunk = 0;
            for (int r0 = 0; r0 < rows; r0 += RowsPerChunk, chunk++)
            {
                var ground = new MeshBuilder();
                var scenery = new MeshBuilder();
                int r1 = Mathf.Min(rows, r0 + RowsPerChunk);
                for (int r = r0; r < r1; r++)
                {
                    float d0 = geo.MinDistance + r * RowStep;
                    float d1 = d0 + RowStep;
                    for (int c = 0; c < Offsets.Length - 1; c++)
                    {
                        Vector3 a = geo.GroundAt(d0, Offsets[c]);
                        Vector3 b = geo.GroundAt(d1, Offsets[c]);
                        Vector3 e = geo.GroundAt(d1, Offsets[c + 1]);
                        Vector3 f = geo.GroundAt(d0, Offsets[c + 1]);
                        bool onPath = Mathf.Abs(Offsets[c]) <= RouteGeometry.PathHalfWidth
                            && Mathf.Abs(Offsets[c + 1]) <= RouteGeometry.PathHalfWidth
                            && d0 <= (float)geo.Route.LengthM + 6f;
                        ground.Tri(a, b, e, GroundColor(a, b, e, d0, onPath, rng), Vector3.up);
                        ground.Tri(a, e, f, GroundColor(a, e, f, d0, onPath, rng), Vector3.up);
                    }
                    Scatter(scenery, d0, rng);
                }
                ground.ToGameObject("Ground " + chunk, root, lit);
                if (scenery.VertexCount > 0) scenery.ToGameObject("Scenery " + chunk, root, lit);
            }
        }

        Color32 GroundColor(Vector3 a, Vector3 b, Vector3 c, float d, bool onPath, System.Random rng)
        {
            float jitter = 0.92f + (float)rng.NextDouble() * 0.16f;
            if (onPath) return MeshBuilder.Shade(Dirt, jitter);

            float alt = Altitude(d);
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            float steep = 1f - Mathf.Abs(n.y);
            if (steep > 0.2f) return MeshBuilder.Shade(RockGrey, jitter);

            float patch = Mathf.PerlinNoise(a.x * 0.05f + 20f, a.z * 0.05f + 20f);
            if (alt > 0.82f && patch > 0.42f) return MeshBuilder.Shade(Snow, 0.96f + (float)rng.NextDouble() * 0.04f);
            if (alt > 0.68f) return MeshBuilder.Shade(patch > 0.55f ? RockGrey : AlpineGrass, jitter);
            return MeshBuilder.Shade(patch > 0.5f ? Grass : ForestFloor, jitter);
        }

        void Scatter(MeshBuilder m, float d, System.Random rng)
        {
            float alt = Altitude(d);
            // Forest thins out toward the treeline at about 70 % of the climb.
            float treeChance = Mathf.Clamp01(1.05f - alt * 1.5f);
            int tries = 5;
            for (int i = 0; i < tries; i++)
            {
                if (rng.NextDouble() > treeChance) continue;
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                float off = side * (4.5f + Mathf.Pow((float)rng.NextDouble(), 1.6f) * 62f);
                Vector3 p = geo.GroundAt(d + (float)rng.NextDouble() * RowStep, off);
                AddTree(m, p + Vector3.down * 0.3f, rng, 1f - alt * 0.45f);
            }

            float rockChance = 0.12f + alt * 0.55f;
            if (rng.NextDouble() < rockChance)
            {
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                float off = side * (2.6f + (float)rng.NextDouble() * 40f);
                Vector3 p = geo.GroundAt(d + (float)rng.NextDouble() * RowStep, off);
                float size = 0.35f + (float)rng.NextDouble() * (0.8f + alt * 1.6f);
                m.Rock(p + Vector3.up * size * 0.15f, size, RockGrey, rng);
            }
        }

        static void AddTree(MeshBuilder m, Vector3 p, System.Random rng, float scale)
        {
            float h = (5.5f + (float)rng.NextDouble() * 6f) * scale;
            float w = h * (0.2f + (float)rng.NextDouble() * 0.07f);
            float twist = (float)rng.NextDouble() * 6f;
            Color32 green = MeshBuilder.Shade(rng.NextDouble() < 0.5 ? Pine : PineLight, 0.85f + (float)rng.NextDouble() * 0.3f);
            m.Cone(p, w * 0.16f, w * 0.1f, h * 0.3f, 5, Trunk, twist);
            m.Cone(p + Vector3.up * h * 0.22f, w, 0, h * 0.45f, 6, green, twist);
            m.Cone(p + Vector3.up * h * 0.45f, w * 0.75f, 0, h * 0.38f, 6, MeshBuilder.Shade(green, 1.08f), twist + 0.5f);
            m.Cone(p + Vector3.up * h * 0.66f, w * 0.5f, 0, h * 0.34f, 6, MeshBuilder.Shade(green, 1.16f), twist + 1f);
        }

        void BuildMarkers()
        {
            var m = new MeshBuilder();
            var rng = new System.Random(7);
            Color32 post = new Color32(120, 88, 56, 255);
            Color32[] flags =
            {
                new Color32(232, 176, 48, 255), new Color32(70, 150, 220, 255), new Color32(226, 92, 70, 255),
            };
            var segments = geo.Route.Segments;
            for (int i = 1; i < segments.Count; i++)
            {
                float d = (float)segments[i].StartM;
                Vector3 p = geo.GroundAt(d, 2.2f);
                AddFlag(m, p, geo.RightAt(d), 2.6f, post, flags[i % flags.Length]);
            }

            // Summit: a cairn and a tall red flag at the end of the route.
            float end = (float)geo.Route.LengthM;
            Vector3 top = geo.GroundAt(end + 5f, 0f);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f;
                float ring = i < 5 ? 0.8f : i < 8 ? 0.4f : 0f;
                float y = i < 5 ? 0.3f : i < 8 ? 0.85f : 1.35f;
                m.Rock(top + new Vector3(Mathf.Cos(a) * ring, y, Mathf.Sin(a) * ring), 0.55f, RockGrey, rng);
            }
            AddFlag(m, top + Vector3.up * 1.2f, geo.RightAt(end), 5.5f, post, new Color32(226, 60, 52, 255));
            m.ToGameObject("Markers", root, lit);
        }

        static void AddFlag(MeshBuilder m, Vector3 p, Vector3 right, float height, Color32 post, Color32 flag)
        {
            m.Cone(p + Vector3.down * 0.3f, 0.07f, 0.05f, height + 0.3f, 5, post, 0);
            Vector3 top = p + Vector3.up * height;
            float w = height * 0.42f, h = height * 0.26f;
            Vector3 fwd = Vector3.Cross(right, Vector3.up);
            m.Tri(top, top + Vector3.down * h, top + right * w + Vector3.down * h * 0.5f, flag, fwd);
        }

        void BuildBackdrop()
        {
            backdrop = new GameObject("Backdrop").transform;
            backdrop.SetParent(root, false);

            // Sky dome: horizon haze blending up to blue.
            var dome = new MeshBuilder();
            const float R = 3000f;
            const int Seg = 24, Rings = 8;
            for (int ring = -2; ring < Rings; ring++)
            {
                float e0 = Mathf.PI * 0.5f * ring / Rings, e1 = Mathf.PI * 0.5f * (ring + 1) / Rings;
                Color32 c0 = SkyColor(e0), c1 = SkyColor(e1);
                for (int s = 0; s < Seg; s++)
                {
                    float a0 = Mathf.PI * 2f * s / Seg, a1 = Mathf.PI * 2f * (s + 1) / Seg;
                    Vector3 p00 = Dir(a0, e0) * R, p01 = Dir(a1, e0) * R, p10 = Dir(a0, e1) * R, p11 = Dir(a1, e1) * R;
                    dome.TriColors(p00, p10, p11, c0, c1, c1);
                    dome.TriColors(p00, p11, p01, c0, c1, c0);
                }
            }
            dome.ToGameObject("Sky", backdrop, sky);

            BuildRidge("Far range", 2500f, 240f, 620f, 11.3f, new Color(0.62f, 0.72f, 0.84f), 0.5f, (int)RenderQueue.Background + 10);
            BuildRidge("Near range", 1700f, 120f, 380f, 47.9f, new Color(0.45f, 0.56f, 0.66f), 0.72f, (int)RenderQueue.Background + 20);
        }

        void BuildRidge(string name, float radius, float minHeight, float maxHeight, float seed, Color rock, float snowLine, int queue)
        {
            var m = new MeshBuilder();
            const int N = 96;
            Color32 baseColor = Color.Lerp(rock, HorizonColor, 0.55f);
            Color32 rockColor = rock;
            Color32 snow = Color.Lerp(Color.white, HorizonColor, 0.15f);
            var peaks = new float[N + 1];
            for (int i = 0; i < N; i++)
            {
                float n = Mathf.PerlinNoise(i * 0.23f + seed, seed) * 0.65f + Mathf.PerlinNoise(i * 0.71f + seed, seed + 9f) * 0.35f;
                peaks[i] = Mathf.Lerp(minHeight, maxHeight, Mathf.Clamp01(n * 1.25f - 0.1f));
            }
            peaks[N] = peaks[0];
            const float Floor = -500f;
            for (int i = 0; i < N; i++)
            {
                float a0 = Mathf.PI * 2f * i / N, a1 = Mathf.PI * 2f * (i + 1) / N;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius;
                Vector3 d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
                float h0 = peaks[i], h1 = peaks[i + 1];
                Color32 t0 = h0 > maxHeight * snowLine ? snow : rockColor;
                Color32 t1 = h1 > maxHeight * snowLine ? snow : rockColor;
                float mid0 = h0 * 0.55f, mid1 = h1 * 0.55f;
                // base band, then the upper band up to the ridge line
                m.TriColors(d0 + Vector3.up * Floor, d1 + Vector3.up * Floor, d1 + Vector3.up * mid1, baseColor, baseColor, rockColor);
                m.TriColors(d0 + Vector3.up * Floor, d1 + Vector3.up * mid1, d0 + Vector3.up * mid0, baseColor, rockColor, rockColor);
                m.TriColors(d0 + Vector3.up * mid0, d1 + Vector3.up * mid1, d1 + Vector3.up * h1, rockColor, rockColor, t1);
                m.TriColors(d0 + Vector3.up * mid0, d1 + Vector3.up * h1, d0 + Vector3.up * h0, rockColor, t1, t0);
            }
            var mat = new Material(mountains) { renderQueue = queue };
            m.ToGameObject(name, backdrop, mat);
        }

        static Vector3 Dir(float azimuth, float elevation)
        {
            float c = Mathf.Cos(elevation);
            return new Vector3(Mathf.Cos(azimuth) * c, Mathf.Sin(elevation), Mathf.Sin(azimuth) * c);
        }

        static Color32 SkyColor(float elevation)
        {
            float t = Mathf.Clamp01(elevation / (Mathf.PI * 0.5f));
            return Color.Lerp(HorizonColor, ZenithColor, Mathf.Pow(t, 0.6f));
        }
    }
}
