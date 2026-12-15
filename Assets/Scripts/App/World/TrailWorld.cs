using Treadmill.Core.Routes;
using UnityEngine;
using UnityEngine.Rendering;

namespace Treadmill.App.World
{
    /// <summary>
    /// Builds the whole hike from code: the land with its switchbacks, the path,
    /// trees, rocks, streams, footbridges, the lake, trail posts, the pace glow,
    /// segment markers, summit flag, far mountains, sky and sun. There are no
    /// art assets yet, so the look is deliberately low-poly.
    /// </summary>
    public sealed class TrailWorld
    {
        static readonly Color32 RockGrey = TerrainMesher.RockGrey;

        public static readonly Color HorizonColor = new Color(0.78f, 0.86f, 0.93f);
        static readonly Color ZenithColor = new Color(0.24f, 0.5f, 0.86f);

        readonly RouteGeometry geo;
        readonly Transform root;
        readonly Material lit;
        readonly Material sky;
        readonly Material mountains;
        Transform backdrop;
        Transform clouds;
        readonly TrailSigns signs;
        readonly PaceGlow glow;

        public RouteGeometry Geometry { get { return geo; } }
        public Transform Root { get { return root; } }

        /// <summary>The lit, vertex-coloured material everything solid on the trail uses.</summary>
        public Material Lit { get { return lit; } }

        public TrailWorld(RouteProfile route)
        {
            geo = new RouteGeometry(route);
            root = new GameObject("TrailWorld").transform;

            Shader litShader = Resources.Load<Shader>("Shaders/TrailVertexLit");
            Shader skyShader = Resources.Load<Shader>("Shaders/SkyVertexUnlit");
            lit = new Material(litShader);
            sky = new Material(skyShader);
            mountains = new Material(skyShader);
            mountains.renderQueue = (int)RenderQueue.Background + 10;

            BuildLighting();
            new TerrainMesher(geo, root, lit).Build();
            new WaterBuilder(geo, root, lit, new Material(Resources.Load<Shader>("Shaders/TrailWater"))).Build();
            BuildMarkers();
            BuildBackdrop();
            signs = new TrailSigns(geo, root, lit);
            glow = new PaceGlow(geo, root, Resources.Load<Shader>("Shaders/TrailGlow"));
        }

        /// <summary>Per-frame upkeep: posts follow the units setting, and the pace glow follows the walker.</summary>
        public void Tick(float distanceM, bool hiking, bool imperial)
        {
            signs.Show(imperial);
            // One turn of the sky every hour and a half: enough to see the clouds are moving.
            if (clouds != null) clouds.localRotation = Quaternion.Euler(0, Time.time * 0.066f, 0);
            glow.Update(distanceM, hiking);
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
            // A warm mid-morning sun from behind the walker's right shoulder, so trees
            // throw their shadows forward and across the path.
            sun.color = new Color(1f, 0.93f, 0.78f);
            sun.intensity = 0.95f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.62f;
            sun.shadowBias = 0.08f;
            sun.shadowNormalBias = 0.5f;
            sun.transform.rotation = Quaternion.Euler(40f, -28f, 0f);

            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowDistance = 70f;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowCascades = 2;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HorizonColor;
            RenderSettings.fogStartDistance = 120f;
            RenderSettings.fogEndDistance = 950f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.47f, 0.56f);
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
                for (int tries = 0; tries < 8 && geo.DistanceToFeature(d) < 6f; tries++) d += 4f;
                Vector3 p = geo.GroundAt(d, -2.2f);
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
            dome.ToGameObject("Sky", backdrop, sky, false);

            BuildClouds();
            BuildRidge("Far range", 2500f, 240f, 620f, 11.3f, new Color(0.62f, 0.72f, 0.84f), 0.5f, (int)RenderQueue.Background + 10);
            BuildRidge("Near range", 1700f, 120f, 380f, 47.9f, new Color(0.45f, 0.56f, 0.66f), 0.72f, (int)RenderQueue.Background + 20);
        }

        /// <summary>Fair-weather clouds: clusters of flat-bottomed puffs far off, turning slowly around the sky.</summary>
        void BuildClouds()
        {
            var m = new MeshBuilder();
            var rng = new System.Random(52);
            Color32 white = new Color32(255, 255, 255, 255);
            for (int i = 0; i < 26; i++)
            {
                float around = (float)rng.NextDouble() * Mathf.PI * 2f;
                float far = 1300f + (float)rng.NextDouble() * 1100f;
                float high = 330f + (float)rng.NextDouble() * 520f;
                Vector3 at = new Vector3(Mathf.Cos(around) * far, high, Mathf.Sin(around) * far);
                Vector3 along = new Vector3(-Mathf.Sin(around), 0, Mathf.Cos(around));
                float size = 70f + (float)rng.NextDouble() * 90f;
                int puffs = 3 + rng.Next(4);
                for (int k = 0; k < puffs; k++)
                {
                    float t = k - (puffs - 1) * 0.5f;
                    float r = size * (1f - Mathf.Abs(t) / puffs) * (0.75f + (float)rng.NextDouble() * 0.4f);
                    Vector3 c = at + along * (t * size * 0.75f) + Vector3.up * (r * 0.28f);
                    CloudPuff(m, c, new Vector3(r, r * 0.5f, r * 0.8f), white, rng);
                }
            }
            var mat = new Material(mountains) { renderQueue = (int)RenderQueue.Background + 5 };
            clouds = m.ToGameObject("Clouds", backdrop, mat, false).transform;
        }

        // The sky shader is unlit, so the shading is painted in: bright tops, blue-grey flat bases.
        static void CloudPuff(MeshBuilder m, Vector3 center, Vector3 radii, Color32 white, System.Random rng)
        {
            Color top = Color.white, bottom = Color.Lerp(new Color(0.72f, 0.79f, 0.88f), HorizonColor, 0.35f);
            const int Seg = 8, Rings = 3;
            for (int ring = 0; ring < Rings; ring++)
            {
                float e0 = Mathf.PI * 0.5f * ring / Rings, e1 = Mathf.PI * 0.5f * (ring + 1) / Rings;
                Color32 c0 = Color.Lerp(bottom, top, Mathf.Sin(e0) * 0.8f + 0.2f), c1 = Color.Lerp(bottom, top, Mathf.Sin(e1) * 0.8f + 0.2f);
                for (int s = 0; s < Seg; s++)
                {
                    float a0 = Mathf.PI * 2f * s / Seg, a1 = Mathf.PI * 2f * (s + 1) / Seg;
                    Vector3 p00 = center + Vector3.Scale(Dir(a0, e0), radii), p01 = center + Vector3.Scale(Dir(a1, e0), radii);
                    Vector3 p10 = center + Vector3.Scale(Dir(a0, e1), radii), p11 = center + Vector3.Scale(Dir(a1, e1), radii);
                    m.TriColors(p00, p10, p11, c0, c1, c1);
                    m.TriColors(p00, p11, p01, c0, c1, c0);
                }
            }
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
            m.ToGameObject(name, backdrop, mat, false);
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
