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
            if (geo.Coast)
            {
                // Tropical light: a higher, whiter sun, brighter shade, and clear air a long way down the coast.
                sun.color = new Color(1f, 0.96f, 0.86f);
                sun.intensity = 1.05f;
                sun.transform.rotation = Quaternion.Euler(52f, 150f, 0f);
                RenderSettings.fogStartDistance = 220f;
                RenderSettings.fogEndDistance = 1800f;
                RenderSettings.ambientLight = new Color(0.5f, 0.55f, 0.6f);
            }
        }

        /// <summary>Removes the whole world, ready for another route to be built.</summary>
        public void Dispose()
        {
            Object.Destroy(root.gameObject);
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
            // A summit gets a cairn; a beach just gets the flag in the sand.
            for (int i = 0; i < 9 && !geo.Coast; i++)
            {
                float a = i * 2.4f;
                float ring = i < 5 ? 0.8f : i < 8 ? 0.4f : 0f;
                float y = i < 5 ? 0.3f : i < 8 ? 0.85f : 1.35f;
                m.Rock(top + new Vector3(Mathf.Cos(a) * ring, y, Mathf.Sin(a) * ring), 0.55f, RockGrey, rng);
            }
            AddFlag(m, top + Vector3.up * (geo.Coast ? 0f : 1.2f), geo.RightAt(end), 5.5f, post, new Color32(226, 60, 52, 255));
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
            if (geo.Coast)
            {
                // The pali: green fluted cliffs standing inland, running down into the sea up and down the coast.
                BuildPali("Far pali", 2700f, 560f, 1200f, 5.7f, 420, 0.42f, (int)RenderQueue.Background + 10);
                BuildPali("Near pali", 1500f, 280f, 660f, 31.4f, 480, 0.13f, (int)RenderQueue.Background + 20);
                return;
            }
            BuildRidge("Far range", 2500f, 240f, 620f, 11.3f, new Color(0.62f, 0.72f, 0.84f), 0.5f, (int)RenderQueue.Background + 10);
            BuildRidge("Near range", 1700f, 120f, 380f, 47.9f, new Color(0.45f, 0.56f, 0.66f), 0.72f, (int)RenderQueue.Background + 20);
        }

        /// <summary>
        /// A wall of sea cliffs around the inland side of the sky: tall behind the trail,
        /// dropping to nothing out to sea, so along the coast it reads as headland after headland.
        /// The wall is a real fluted surface (buttress spurs with gullies between them, each spur
        /// rising to its own point on the crest) and, as the sky shader is unlit, its sunlight is
        /// painted in from the true slope of every face.
        /// </summary>
        void BuildPali(string name, float radius, float minHeight, float maxHeight, float seed, int columns, float haze, int queue)
        {
            var m = new MeshBuilder();
            int N = columns;
            const int Rows = 7;
            float bearing = (float)geo.Route.Map.OceanBearingDeg * Mathf.Deg2Rad;
            Vector3 toSea = new Vector3(Mathf.Sin(bearing), 0, Mathf.Cos(bearing));
            Vector3 toSun = -(Quaternion.Euler(52f, 150f, 0f) * Vector3.forward);
            // A second, weak light from the side, so cliffs with the sun behind them still show their flutes.
            Vector3 toFill = (Quaternion.Euler(0, 105f, 0) * new Vector3(toSun.x, 0.35f, toSun.z)).normalized;
            Color deep = new Color(0.035f, 0.13f, 0.07f), green = new Color(0.13f, 0.36f, 0.10f), bright = new Color(0.30f, 0.50f, 0.13f);
            Color rock = new Color(0.30f, 0.17f, 0.11f), lava = new Color(0.12f, 0.10f, 0.10f);
            Color air = Color.Lerp(HorizonColor, new Color(0.5f, 0.66f, 0.8f), 0.5f);

            var crest = new float[N + 1];
            var spur = new float[N + 1];
            var flute = new float[N + 1];
            var inland = new float[N + 1];
            float perTurn = N / 240f;
            for (int i = 0; i <= N; i++)
            {
                int k = i % N;
                float u = k / perTurn;
                float a = Mathf.PI * 2f * k / N;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                inland[i] = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.22f - Vector3.Dot(d, toSea)) / 0.55f));
                // Spurs at uneven spacing: a ridged wave whose phase wanders.
                float phase = u * 0.21f + Mathf.PerlinNoise(u * 0.07f + seed, seed + 4f) * 2.4f;
                spur[i] = Mathf.Pow(1f - Mathf.Abs(2f * Mathf.Repeat(phase, 1f) - 1f), 1.5f);
                float phase2 = u * 0.83f + Mathf.PerlinNoise(u * 0.21f + seed, seed + 8f) * 1.7f;
                flute[i] = 1f - Mathf.Abs(2f * Mathf.Repeat(phase2, 1f) - 1f);
                float n = Mathf.PerlinNoise(u * 0.09f + seed, seed) * 0.6f + Mathf.PerlinNoise(u * 0.37f + seed, seed + 9f) * 0.4f;
                float h = Mathf.Lerp(minHeight, maxHeight, Mathf.Clamp01(n * 1.3f - 0.1f));
                // Every spur climbs to its own point, so the skyline is a row of spires, not a smooth hill.
                crest[i] = h * (0.84f + 0.16f * spur[i] + 0.05f * flute[i]) * inland[i];
            }

            var pts = new Vector3[N + 1, Rows + 1];
            for (int i = 0; i <= N; i++)
            {
                float a = Mathf.PI * 2f * (i % N) / N;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float h = crest[i];
                for (int r = 0; r <= Rows; r++)
                {
                    float t = r / (float)Rows;
                    // Near-vertical under the crest, flaring out into aprons at the foot; the spurs
                    // stand further out the lower they go.
                    float lean = h * 0.55f * Mathf.Pow(t, 1.7f);
                    float outward = h * (0.20f * spur[i] + 0.055f * flute[i]) * (0.25f + 0.75f * t);
                    // The foot goes a little below eye level, so its edge hides behind the land.
                    pts[i, r] = d * (radius - lean - outward) + Vector3.up * (h * (1f - t * 1.12f));
                }
            }

            const float Floor = -400f;
            for (int i = 0; i < N; i++)
            {
                if (inland[i] <= 0 && inland[i + 1] <= 0) continue;
                float u = i / perTurn;
                float patch = Mathf.PerlinNoise(u * 0.13f + seed * 3f, 7f);
                for (int r = 0; r < Rows; r++)
                {
                    float t = (r + 0.5f) / Rows;
                    Vector3 p00 = pts[i, r], p10 = pts[i + 1, r], p01 = pts[i, r + 1], p11 = pts[i + 1, r + 1];
                    float gully = 1f - (spur[i] + spur[i + 1]) * 0.5f;
                    m.TriColors(p00, p10, p11, PaliColor(p00, p10, p11), PaliColor(p00, p10, p11), PaliColor(p00, p10, p11));
                    m.TriColors(p00, p11, p01, PaliColor(p00, p11, p01), PaliColor(p00, p11, p01), PaliColor(p00, p11, p01));

                    Color32 PaliColor(Vector3 a, Vector3 b, Vector3 c)
                    {
                        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                        Vector3 mid = (a + b + c) / 3f;
                        if (Vector3.Dot(normal, new Vector3(-mid.x, 0, -mid.z)) < 0) normal = -normal;
                        float sun = Mathf.Max(0f, Vector3.Dot(normal, toSun));
                        float fill = Mathf.Max(0f, Vector3.Dot(normal, toFill));
                        float light = 0.38f + 0.86f * sun + 0.32f * fill + 0.12f * normal.y;
                        // Gullies sit in shade; the foot of the wall is the darkest, wettest green.
                        light *= 1f - 0.3f * gully * (0.4f + 0.6f * t);
                        float vary = Mathf.PerlinNoise(mid.x * 0.006f + seed, mid.y * 0.012f + mid.z * 0.006f);
                        Color c0 = Color.Lerp(green, bright, Mathf.Clamp01(vary * 1.5f - 0.3f + sun * 0.3f));
                        c0 = Color.Lerp(c0, deep, Mathf.Clamp01(t * 0.5f + gully * 0.25f));
                        // Bare rock shows where the wall is sheerest, high up, in streaks.
                        float sheer = Mathf.Clamp01((0.5f - normal.y) * 2.2f) * Mathf.Clamp01(1.25f - t * 1.6f);
                        float streak = Mathf.Clamp01((patch - 0.45f) * 4f);
                        c0 = Color.Lerp(c0, Color.Lerp(rock, lava, vary), sheer * streak * 0.55f);
                        c0 *= light;
                        // Air between here and there: more of it low down, and more for the far wall.
                        c0 = Color.Lerp(c0, air, Mathf.Clamp01(haze * (0.75f + 0.5f * t)));
                        c0.a = 1f;
                        return c0;
                    }
                }
                // Below eye level: a dark green skirt, so nothing shows under the wall from high on the trail.
                Color skirt = Color.Lerp(Color.Lerp(deep, green, 0.45f) * 0.62f, air, Mathf.Clamp01(haze * 1.25f));
                skirt.a = 1f;
                Color32 sk = skirt;
                Vector3 f0 = pts[i, Rows], f1 = pts[i + 1, Rows];
                Vector3 g0 = new Vector3(f0.x, Floor, f0.z), g1 = new Vector3(f1.x, Floor, f1.z);
                m.TriColors(f0, f1, g1, sk, sk, sk);
                m.TriColors(f0, g1, g0, sk, sk, sk);
            }
            var mat = new Material(mountains) { renderQueue = queue };
            m.ToGameObject(name, backdrop, mat, false);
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
