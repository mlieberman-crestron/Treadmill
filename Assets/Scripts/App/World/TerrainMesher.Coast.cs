using Treadmill.Core.Routes;
using UnityEngine;

namespace Treadmill.App.World
{
    /// <summary>
    /// The tropical coast look: red dirt, black lava rock, jungle greens, golden
    /// sand, taro fields, and the plants of a Hawaiian sea-cliff trail (coconut
    /// palms, hala trees on their stilt roots, ti plants, ferns).
    /// </summary>
    public sealed partial class TerrainMesher
    {
        static readonly Color32 RedDirt = new Color32(142, 76, 50, 255);
        static readonly Color32 RedShoulder = new Color32(112, 76, 50, 255);
        static readonly Color32 Jungle = new Color32(40, 100, 46, 255);
        static readonly Color32 JungleLight = new Color32(84, 140, 56, 255);
        static readonly Color32 JungleYellow = new Color32(124, 148, 62, 255);
        static readonly Color32 FernBank = new Color32(30, 82, 40, 255);
        static readonly Color32 Basalt = new Color32(60, 54, 52, 255);
        static readonly Color32 BasaltWarm = new Color32(92, 68, 56, 255);
        static readonly Color32 SandGold = new Color32(172, 154, 112, 255);
        static readonly Color32 SandWet = new Color32(150, 132, 98, 255);
        static readonly Color32 Foam = new Color32(214, 224, 224, 255);
        static readonly Color32 SeaBed = new Color32(64, 120, 122, 255);
        static readonly Color32 TaroGreen = new Color32(58, 126, 58, 255);
        static readonly Color32 Pond = new Color32(72, 104, 98, 255);
        static readonly Color32 PalmTrunk = new Color32(150, 128, 100, 255);
        static readonly Color32 PalmGreen = new Color32(70, 146, 56, 255);
        static readonly Color32 HalaGreen = new Color32(96, 150, 58, 255);
        static readonly Color32 HalaTrunk = new Color32(132, 118, 100, 255);
        static readonly Color32 TiRed = new Color32(172, 44, 84, 255);
        static readonly Color32 Kukui = new Color32(150, 190, 120, 255);
        static readonly Color32 BoardPlank = new Color32(132, 112, 88, 255);
        static readonly Color32 BoardBeam = new Color32(84, 68, 52, 255);
        static readonly Color32[] TropicPetals =
        {
            new Color32(232, 56, 60, 255), new Color32(250, 214, 60, 255), new Color32(252, 250, 240, 255),
            new Color32(250, 140, 50, 255), new Color32(236, 100, 170, 255), new Color32(232, 56, 60, 255),
        };

        /// <summary>Metres above the sea.</summary>
        float AboveSea(float y)
        {
            return y - geo.SeaLevel;
        }

        Color32 CoastColor(Vector3 a, Vector3 b, Vector3 c, TerrainPoint pa, TerrainPoint pb, TerrainPoint pc)
        {
            Vector3 mid = (a + b + c) / 3f;
            int hx = Mathf.FloorToInt(mid.x * 4f), hz = Mathf.FloorToInt(mid.z * 4f);
            float jitter = 0.92f + (float)TerrainNoise.Hash(hx, hz, 1) * 0.16f;
            float above = AboveSea(mid.y);
            bool sea = terrain.HasSea;

            if (sea && above < -0.5f) return MeshBuilder.Shade(MeshBuilder.Mix(SandWet, SeaBed, Mathf.Clamp01(-above / 3f)), jitter);

            int wet = (pa.Wet ? 1 : 0) + (pb.Wet ? 1 : 0) + (pc.Wet ? 1 : 0);
            double stream = System.Math.Min(pa.StreamDistance, System.Math.Min(pb.StreamDistance, pc.StreamDistance));
            if (wet >= 2 || stream < 2.2) return MeshBuilder.Shade(Basalt, jitter * 1.15f);

            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            float steep = 1f - Mathf.Abs(n.y);
            double path = (pa.PathDistance + pb.PathDistance + pc.PathDistance) / 3.0;
            float patch = (float)TerrainNoise.Unit(mid.x * 0.05 + 20, mid.z * 0.05 + 20);
            float fine = (float)TerrainNoise.Unit(mid.x * 0.23 + 70, mid.z * 0.23 + 70);
            float broad = (float)TerrainNoise.Unit(mid.x * 0.017 + 300, mid.z * 0.017 + 300);

            // The surf line, then wet sand, then dry golden sand up to a few metres above the water.
            if (sea && above < 0.3f) return MeshBuilder.Shade(Foam, 0.96f + (jitter - 0.92f) * 0.4f);
            Color32 ground;
            if (geo.OnBoardwalk((float)pa.NearestRouteM) && path < 80)
            {
                // Taro fields: beds of green with flooded patches between them.
                float bed = (float)TerrainNoise.Unit(mid.x * 0.09 + 5, mid.z * 0.09 + 5);
                ground = MeshBuilder.Mix(TaroGreen, Pond, Ramp(0.56f, 0.64f, bed) * Mathf.Clamp01(1.2f - steep * 8f));
                ground = MeshBuilder.Mix(ground, JungleLight, Ramp(0.5f, 0.9f, fine) * 0.35f);
            }
            else
            {
                ground = MeshBuilder.Mix(Jungle, JungleLight, Ramp(0.25f, 0.75f, patch));
                ground = MeshBuilder.Mix(ground, JungleYellow, Ramp(0.6f, 0.9f, broad) * 0.5f);
                ground = MeshBuilder.Mix(ground, Jungle, Ramp(0.6f, 0.9f, fine) * 0.4f);
            }

            // Trampled red earth beside the path: a narrow, ragged strip.
            if (path < 2.6) ground = MeshBuilder.Mix(RedShoulder, ground, Ramp(1.1f, 2.6f, (float)path + (fine - 0.5f) * 1.2f));

            // Steep ground far off shows red earth, then bare black lava; some of it stays draped in green.
            // Beside the path the banks are overgrown: dark fern green, with only small scraps of earth showing.
            Color32 bare = MeshBuilder.Mix(RedDirt, MeshBuilder.Mix(Basalt, BasaltWarm, fine), Ramp(0.3f, 0.5f, steep + (patch - 0.5f) * 0.2f));
            float draped = Ramp(0.55f, 0.8f, broad) * 0.6f;
            float farBare = Ramp(0.2f, 0.36f, steep) * (1f - draped);
            float scrap = (float)TerrainNoise.Unit(mid.x * 0.31 + 140, mid.z * 0.31 + 140);
            float nearBare = Ramp(0.4f, 0.58f, steep + (fine - 0.5f) * 0.2f) * Ramp(0.62f, 0.78f, scrap) * 0.8f;
            float near = 1f - Ramp(22f, 55f, (float)path);
            Color32 fern = MeshBuilder.Mix(FernBank, Jungle, fine);
            ground = MeshBuilder.Mix(ground, fern, Ramp(0.16f, 0.34f, steep) * near * 0.85f);
            ground = MeshBuilder.Mix(ground, bare, Mathf.Lerp(farBare, nearBare, near));

            if (sea && above < 4.2f)
            {
                Color32 sand = MeshBuilder.Mix(SandWet, SandGold, Ramp(0.3f, 1.3f, above));
                // Low rock at the water's edge stays rock; low flat ground is beach.
                float beach = (1f - Ramp(2.6f, 4.2f, above + (fine - 0.5f) * 0.8f)) * (1f - Ramp(0.3f, 0.5f, steep));
                ground = MeshBuilder.Mix(ground, sand, beach);
            }
            return MeshBuilder.Shade(ground, 0.95f + (jitter - 0.92f) * 0.6f);
        }

        // ---------- boardwalk ----------

        void AddBoardwalk(MeshBuilder m, float d, float step)
        {
            const float Half = RouteGeometry.PathHalfWidth;
            const float PlankM = 0.5f;
            for (float at = d; at < d + step - 0.01f; at += PlankM)
            {
                float mid = at + PlankM * 0.5f;
                Vector3 c = geo.PointAt(mid);
                Vector3 fwd = geo.ForwardAt(mid), right = geo.RightAt(mid);
                int key = Mathf.RoundToInt(at * 2f);
                Color32 wood = MeshBuilder.Shade(BoardPlank, 0.86f + (float)TerrainNoise.Hash(key, 3, 11) * 0.22f);
                m.Box(c + Vector3.up * 0.01f, right * Half, Vector3.up * 0.04f, fwd * (PlankM * 0.5f - 0.012f), wood);
            }
            // A kerb rail along each edge.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p0 = geo.PointAt(d) + geo.RightAt(d) * (side * (Half - 0.05f)) + Vector3.up * 0.1f;
                Vector3 p1 = geo.PointAt(d + step) + geo.RightAt(d + step) * (side * (Half - 0.05f)) + Vector3.up * 0.1f;
                WaterBuilder.BoxBetween(m, p0, p1, 0.05f, 0.05f, BoardBeam);
            }
        }

        // ---------- plants ----------

        void ScatterCoast(MeshBuilder m, MeshBuilder small, int i, int j)
        {
            var rng = new System.Random(i * 73856093 ^ j * 19349663);
            TerrainPoint here = corner[i, j];
            float cx = x0 + i * Cell, cz = z0 + j * Cell;
            float above = AboveSea((float)here.Height);
            if (terrain.HasSea && above < 0.8f) return;

            float routeM = (float)here.NearestRouteM;
            bool fields = geo.OnBoardwalk(routeM);
            float pathY = geo.PointAt(routeM).y;
            // Looking out to sea is the point of this trail: keep the seaward slope mostly clear of tall trees.
            bool seaward = terrain.HasSea && (float)here.Height < pathY - 3.5f;
            bool beach = terrain.HasSea && above < 4f;
            float glade = Ramp(0.6f, 0.74f, (float)TerrainNoise.Unit(cx * 0.02 + 900, cz * 0.02 + 900));

            // Thick beside the path where it is seen close up, thinner far off (every tree costs the iPad something).
            bool far = here.PathDistance > 32;
            float treeChance = (far ? 0.035f : 0.15f) * (1f - glade * 0.7f);
            if (seaward) treeChance *= 0.3f;
            if (fields) treeChance = here.PathDistance > 16 ? 0.012f : 0.004f;
            if (beach) treeChance = above > 2.2f ? 0.05f : 0f;
            for (int t = 0; t < 2; t++)
            {
                if (rng.NextDouble() > treeChance) continue;
                TerrainPoint p;
                Vector3 at = Spot(rng, i, j, out p);
                if (p.PathDistance < 4.4 || p.WaterDistance < 2.6 || p.Wet || AboveSea(at.y) < 1.6f) continue;
                if (SlopeAt(at) > 0.75f) continue;
                // A broad crown must not hang over the walker: the higher the tree stands above
                // the path, the further back it has to be.
                float uphill = Mathf.Max(0f, at.y - geo.PointAt((float)p.NearestRouteM).y);
                bool roomForCrown = p.PathDistance > 9.5 + Mathf.Min(8f, uphill * 0.6f);
                bool roomForFronds = p.PathDistance > 6.0 + Mathf.Min(5f, uphill * 0.4f);
                at.y -= 0.3f;
                double kind = rng.NextDouble();
                bool low = AboveSea(at.y) < 45f;
                if (beach || fields) AddPalm(m, at, rng);
                else if (kind < 0.42 && !far) { if (roomForFronds) AddHala(m, at, rng); }
                else if (kind < (low ? 0.56 : 0.46)) AddPalm(m, at, rng);
                else if (roomForCrown) AddTropicalTree(m, at, rng);
                else if (roomForFronds) AddHala(m, at, rng);
            }
            if (beach) return;

            // Ti plants and big ferns crowd the edge of the path.
            double bushChance = fields ? 0.03 : 0.1 + (here.PathDistance < 14 ? 0.12 : 0);
            if (rng.NextDouble() < bushChance)
            {
                TerrainPoint p;
                Vector3 at = Spot(rng, i, j, out p);
                if (p.PathDistance > 2.6 && p.WaterDistance > 1.6 && !p.Wet)
                {
                    double kind = rng.NextDouble();
                    if (kind < 0.4) AddTi(m, at, rng);
                    else if (kind < 0.75) Rosette(m, at + Vector3.up * 0.05f, 0.9f + (float)rng.NextDouble() * 0.6f, 9, 0.5f, MeshBuilder.Shade(JungleLight, 0.85f + (float)rng.NextDouble() * 0.3f), rng);
                    else
                    {
                        float size = 0.5f + (float)rng.NextDouble() * 0.7f;
                        Color32 green = MeshBuilder.Shade(MeshBuilder.Mix(Jungle, JungleLight, (float)rng.NextDouble()), 0.9f + (float)rng.NextDouble() * 0.25f);
                        m.Blob(at + Vector3.up * size * 0.45f, new Vector3(size, size * 0.7f, size), green, rng, 0.22f);
                    }
                }
            }

            // Ferns hang on the cut banks beside the path, so a bank is never a bare slab.
            if (!fields && here.PathDistance < 18)
            {
                for (int t = 0; t < 3; t++)
                {
                    TerrainPoint p;
                    Vector3 at = Spot(rng, i, j, out p);
                    if (p.PathDistance < 2.3 || p.Wet || p.WaterDistance < 1.2) continue;
                    float slope = SlopeAt(at);
                    if (slope < 0.3f || rng.NextDouble() > 0.55) continue;
                    Color32 leaf = MeshBuilder.Shade(MeshBuilder.Mix(FernBank, JungleLight, (float)rng.NextDouble()), 0.9f + (float)rng.NextDouble() * 0.3f);
                    Rosette(small, at + Vector3.up * 0.05f, 0.7f + (float)rng.NextDouble() * 0.7f, 7, 0.4f, leaf, rng);
                }
            }

            // Lava boulders, more of them where the ground is steep or near the water.
            if (!fields && rng.NextDouble() < 0.035)
            {
                TerrainPoint p;
                Vector3 at = Spot(rng, i, j, out p);
                if (p.PathDistance > 2.4)
                {
                    float size = 0.35f + (float)rng.NextDouble() * 1.1f;
                    m.Rock(at + Vector3.up * size * 0.15f, size, MeshBuilder.Mix(Basalt, BasaltWarm, (float)rng.NextDouble()), rng);
                }
            }
            if (here.StreamDistance < 7 && rng.NextDouble() < 0.6)
            {
                TerrainPoint p;
                Vector3 at = Spot(rng, i, j, out p);
                if (p.StreamDistance < 4.5 && p.StreamDistance > 0.7 && p.PathDistance > 2.2)
                {
                    float size = 0.35f + (float)rng.NextDouble() * 0.8f;
                    m.Rock(at + Vector3.up * size * 0.2f, size, MeshBuilder.Shade(new Color32(120, 118, 114, 255), 0.85f + (float)rng.NextDouble() * 0.3f), rng);
                }
            }

            if (here.PathDistance < 20)
            {
                if (fields)
                {
                    // Taro: rows of heart-shaped leaves standing in the wet beds.
                    for (int t = 0; t < (here.PathDistance < 10 ? 4 : 2); t++)
                    {
                        TerrainPoint p;
                        Vector3 at = Spot(rng, i, j, out p);
                        if (p.PathDistance < 1.9) continue;
                        AddTaro(small, at, rng);
                    }
                    return;
                }
                int tufts = here.PathDistance < 9 ? 4 : 1;
                for (int t = 0; t < tufts; t++)
                {
                    TerrainPoint p;
                    Vector3 at = Spot(rng, i, j, out p);
                    if (p.PathDistance < 1.75 || p.Wet || p.StreamDistance < 1.6) continue;
                    Color32 blade = MeshBuilder.Shade(MeshBuilder.Mix(JungleLight, Jungle, (float)rng.NextDouble() * 0.6f), 0.9f + (float)rng.NextDouble() * 0.3f);
                    if (rng.NextDouble() < 0.18) Rosette(small, at, 0.45f + (float)rng.NextDouble() * 0.3f, 5, 0.55f, blade, rng);
                    else AddTuft(small, at, rng, blade, 1.5f);
                }
                float drift = (float)TerrainNoise.Unit(cx * 0.045 + 1200, cz * 0.045 + 1200);
                if (drift > 0.58f)
                {
                    Color32 petal = TropicPetals[(int)(TerrainNoise.Unit(cx * 0.011 + 77, cz * 0.011 + 77) * 5.99)];
                    int flowers = 2 + rng.Next(4);
                    for (int f = 0; f < flowers; f++)
                    {
                        TerrainPoint p;
                        Vector3 at = Spot(rng, i, j, out p);
                        if (p.PathDistance < 1.8 || p.Wet || p.StreamDistance < 1.4) continue;
                        AddFlower(small, at, rng, petal);
                    }
                }
            }
        }

        /// <summary>How steep the ground is at a spot: rise over run.</summary>
        float SlopeAt(Vector3 at)
        {
            float hx = geo.HeightAt(at.x + 1.5f, at.z) - geo.HeightAt(at.x - 1.5f, at.z);
            float hz = geo.HeightAt(at.x, at.z + 1.5f) - geo.HeightAt(at.x, at.z - 1.5f);
            return Mathf.Sqrt(hx * hx + hz * hz) / 3f;
        }

        /// <summary>Long leaves springing from one point: stiff and upright at "droop" 0, arching right over at 1.</summary>
        static void Rosette(MeshBuilder m, Vector3 centre, float length, int leaves, float droop, Color32 color, System.Random rng)
        {
            float turn = (float)rng.NextDouble() * 6.28f;
            for (int k = 0; k < leaves; k++)
            {
                float a = turn + Mathf.PI * 2f * k / leaves + ((float)rng.NextDouble() - 0.5f) * 0.5f;
                Vector3 out2 = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 across = new Vector3(-out2.z, 0, out2.x) * (length * 0.09f);
                float lift = 0.75f - droop * 0.35f + ((float)rng.NextDouble() - 0.5f) * 0.3f;
                float len = length * (0.75f + (float)rng.NextDouble() * 0.4f);
                Vector3 mid = centre + (out2 * (1f - lift * 0.5f) + Vector3.up * lift).normalized * (len * 0.55f);
                Vector3 tip = mid + (out2 + Vector3.up * (0.25f - droop * 1.1f)).normalized * (len * 0.5f);
                Color32 c = MeshBuilder.Shade(color, 0.86f + (k % 3) * 0.08f);
                m.Tri(centre, mid - across, mid + across, c, Vector3.up);
                m.Tri(mid - across, tip, mid + across, MeshBuilder.Shade(c, 1.1f), Vector3.up);
            }
        }

        /// <summary>A coconut palm: a slim leaning trunk and a crown of long drooping fronds.</summary>
        static void AddPalm(MeshBuilder m, Vector3 p, System.Random rng)
        {
            float h = 6.5f + (float)rng.NextDouble() * 5.5f;
            float a = (float)rng.NextDouble() * 6.28f;
            Vector3 lean = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (h * (0.08f + (float)rng.NextDouble() * 0.16f));
            const int Parts = 5;
            Vector3 prev = p;
            for (int k = 1; k <= Parts; k++)
            {
                float t = k / (float)Parts;
                // The trunk leans out and then straightens toward the light.
                Vector3 next = p + Vector3.up * (h * t) + lean * (t * (2f - t));
                float r = Mathf.Lerp(0.2f, 0.11f, t);
                WaterBuilder.BoxBetween(m, prev, next + (next - prev).normalized * 0.05f, r, r, MeshBuilder.Shade(PalmTrunk, 0.9f + (k % 2) * 0.12f));
                prev = next;
            }
            Color32 green = MeshBuilder.Shade(PalmGreen, 0.88f + (float)rng.NextDouble() * 0.26f);
            int fronds = 8 + rng.Next(3);
            float turn = (float)rng.NextDouble() * 6.28f;
            for (int k = 0; k < fronds; k++)
            {
                float fa = turn + Mathf.PI * 2f * k / fronds;
                Vector3 out2 = new Vector3(Mathf.Cos(fa), 0, Mathf.Sin(fa));
                Vector3 across = new Vector3(-out2.z, 0, out2.x);
                float len = 2.6f + (float)rng.NextDouble() * 1.1f;
                float rise = 0.15f + (float)rng.NextDouble() * 0.75f;
                Vector3 mid = prev + out2 * (len * 0.5f) + Vector3.up * (len * 0.3f * rise);
                Vector3 tip = prev + out2 * len + Vector3.down * (len * (0.45f - rise * 0.3f));
                Color32 c = MeshBuilder.Shade(green, 0.9f + (k % 3) * 0.07f);
                m.Tri(prev, mid - across * 0.42f, mid + across * 0.42f, c, Vector3.up);
                m.Tri(mid - across * 0.42f, tip, mid + across * 0.42f, MeshBuilder.Shade(c, 0.86f), Vector3.up);
            }
            // A cluster of coconuts under the crown.
            m.Blob(prev + Vector3.down * 0.25f, new Vector3(0.28f, 0.22f, 0.28f), new Color32(120, 96, 58, 255), rng, 0.2f);
        }

        /// <summary>A hala (screwpine): stilt roots, a few crooked branches, each ending in a burst of sword leaves.</summary>
        static void AddHala(MeshBuilder m, Vector3 p, System.Random rng)
        {
            float h = 2.6f + (float)rng.NextDouble() * 2.4f;
            Color32 bark = MeshBuilder.Shade(HalaTrunk, 0.88f + (float)rng.NextDouble() * 0.2f);
            Vector3 fork = p + Vector3.up * (h * 0.55f);
            Vector3 foot = p + Vector3.up * (h * 0.22f);
            int roots = 4 + rng.Next(3);
            float turn = (float)rng.NextDouble() * 6.28f;
            for (int k = 0; k < roots; k++)
            {
                float a = turn + Mathf.PI * 2f * k / roots;
                Vector3 ground = p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (0.5f + (float)rng.NextDouble() * 0.3f) + Vector3.down * 0.2f;
                WaterBuilder.BoxBetween(m, ground, foot, 0.045f, 0.045f, bark);
            }
            WaterBuilder.BoxBetween(m, foot + Vector3.down * 0.1f, fork, 0.11f, 0.11f, bark);
            Color32 green = MeshBuilder.Shade(HalaGreen, 0.86f + (float)rng.NextDouble() * 0.28f);
            int heads = 3 + rng.Next(3);
            for (int k = 0; k < heads; k++)
            {
                float a = turn + 1f + Mathf.PI * 2f * k / heads;
                float reach = h * (0.22f + (float)rng.NextDouble() * 0.2f);
                Vector3 end = fork + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * reach + Vector3.up * (h * (0.25f + (float)rng.NextDouble() * 0.2f));
                WaterBuilder.BoxBetween(m, fork, end, 0.07f, 0.07f, bark);
                Rosette(m, end, 1.05f + (float)rng.NextDouble() * 0.35f, 10, 0.75f, green, rng);
            }
        }

        /// <summary>A ti plant: a bare cane topped with a tuft of broad leaves, green or deep red.</summary>
        static void AddTi(MeshBuilder m, Vector3 p, System.Random rng)
        {
            int canes = 1 + rng.Next(3);
            Color32 leaf = rng.NextDouble() < 0.22 ? TiRed : MeshBuilder.Mix(JungleLight, Jungle, (float)rng.NextDouble() * 0.5f);
            for (int k = 0; k < canes; k++)
            {
                Vector3 foot = p + new Vector3((float)rng.NextDouble() - 0.5f, 0, (float)rng.NextDouble() - 0.5f) * 0.5f;
                float h = 0.8f + (float)rng.NextDouble() * 1.3f;
                m.Cone(foot + Vector3.down * 0.1f, 0.035f, 0.025f, h + 0.1f, 4, new Color32(124, 112, 90, 255), 0);
                Rosette(m, foot + Vector3.up * h, 0.6f + (float)rng.NextDouble() * 0.25f, 8, 0.45f, MeshBuilder.Shade(leaf, 0.9f + (float)rng.NextDouble() * 0.2f), rng);
            }
        }

        /// <summary>A spreading jungle tree with a wide, layered crown. Some are kukui, with their pale silvery leaves.</summary>
        static void AddTropicalTree(MeshBuilder m, Vector3 p, System.Random rng)
        {
            float h = 5f + (float)rng.NextDouble() * 4.5f;
            float r = h * (0.36f + (float)rng.NextDouble() * 0.12f);
            Color32 leaf = rng.NextDouble() < 0.25 ? Kukui : MeshBuilder.Mix(Jungle, JungleLight, (float)rng.NextDouble());
            leaf = MeshBuilder.Shade(leaf, 0.9f + (float)rng.NextDouble() * 0.2f);
            m.Cone(p, h * 0.05f, h * 0.035f, h * 0.6f, 5, MeshBuilder.Shade(Trunk, 0.95f), (float)rng.NextDouble());
            Vector3 crown = p + Vector3.up * (h * 0.68f);
            m.Blob(crown, new Vector3(r, r * 0.55f, r), leaf, rng, 0.2f);
            int extra = 2 + rng.Next(2);
            for (int k = 0; k < extra; k++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                Vector3 off = new Vector3(Mathf.Cos(a) * r * 0.75f, r * (0.05f + (float)rng.NextDouble() * 0.3f), Mathf.Sin(a) * r * 0.75f);
                m.Blob(crown + off, new Vector3(r, r * 0.5f, r) * 0.66f, MeshBuilder.Shade(leaf, 1.08f), rng, 0.2f);
            }
        }

        /// <summary>A taro plant: a few big heart-shaped leaves, each tipped over on its own stalk.</summary>
        static void AddTaro(MeshBuilder m, Vector3 p, System.Random rng)
        {
            int leaves = 3 + rng.Next(3);
            Color32 green = MeshBuilder.Shade(TaroGreen, 0.9f + (float)rng.NextDouble() * 0.35f);
            for (int k = 0; k < leaves; k++)
            {
                float a = (float)rng.NextDouble() * 6.28f;
                Vector3 out2 = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 across = new Vector3(-out2.z, 0, out2.x);
                float h = 0.45f + (float)rng.NextDouble() * 0.4f, s = 0.2f + (float)rng.NextDouble() * 0.12f;
                Vector3 top = p + Vector3.up * h + out2 * (h * 0.3f);
                m.Tri(p - across * 0.012f, p + across * 0.012f, top, new Color32(96, 150, 80, 255), Vector3.up);
                // The leaf hangs from the top of its stalk, point down and outward.
                Vector3 tip = top + out2 * (s * 1.5f) + Vector3.down * (s * 0.9f);
                Color32 c = MeshBuilder.Shade(green, 0.9f + k * 0.05f);
                m.Tri(top - out2 * (s * 0.4f) - across * s, top - out2 * (s * 0.4f) + across * s, tip, c, Vector3.up);
            }
        }
    }
}
