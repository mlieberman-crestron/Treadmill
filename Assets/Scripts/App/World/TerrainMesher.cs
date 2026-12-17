using Treadmill.Core.Routes;
using UnityEngine;

namespace Treadmill.App.World
{
    /// <summary>
    /// Turns the height map into meshes: the land as a grid (fine near the path
    /// and the streams, coarse farther out), the dirt path laid on top of it, and
    /// the trees and rocks.
    /// </summary>
    public sealed partial class TerrainMesher
    {
        /// <summary>How far from the path the land is built.</summary>
        const float Extent = 90f;
        const float Cell = 4f;
        const int Sub = 4;
        const int ChunkCells = 8;
        const float FineWithin = 9.5f;
        const float FineNearStream = 7f;

        static readonly Color32 Dirt = new Color32(150, 116, 78, 255);
        static readonly Color32 Shoulder = new Color32(122, 112, 70, 255);
        static readonly Color32 Grass = new Color32(96, 142, 66, 255);
        static readonly Color32 ForestFloor = new Color32(74, 112, 58, 255);
        static readonly Color32 AlpineGrass = new Color32(150, 152, 96, 255);
        public static readonly Color32 RockGrey = new Color32(128, 126, 122, 255);
        static readonly Color32 Snow = new Color32(238, 242, 248, 255);
        static readonly Color32 StreamBed = new Color32(104, 98, 88, 255);
        static readonly Color32 LakeBed = new Color32(98, 112, 104, 255);
        static readonly Color32 Sand = new Color32(176, 164, 128, 255);
        static readonly Color32 Meadow = new Color32(150, 160, 78, 255);
        static readonly Color32 Moss = new Color32(70, 124, 74, 255);
        static readonly Color32 RockWarm = new Color32(146, 134, 118, 255);
        static readonly Color32 Birch = new Color32(226, 222, 208, 255);
        static readonly Color32 Leaf = new Color32(84, 150, 62, 255);
        static readonly Color32 LeafDark = new Color32(52, 112, 56, 255);
        static readonly Color32 LeafGold = new Color32(222, 172, 56, 255);
        static readonly Color32 LeafRust = new Color32(204, 104, 48, 255);
        static readonly Color32 Bush = new Color32(58, 110, 52, 255);
        static readonly Color32 Blade = new Color32(118, 168, 70, 255);
        static readonly Color32 BladeDry = new Color32(176, 170, 96, 255);
        static readonly Color32[] Petals =
        {
            new Color32(250, 246, 236, 255), new Color32(246, 208, 64, 255), new Color32(170, 120, 220, 255),
            new Color32(232, 96, 110, 255), new Color32(110, 150, 236, 255), new Color32(248, 150, 60, 255),
        };
        static readonly Color32 Trunk = new Color32(92, 66, 44, 255);
        static readonly Color32 Pine = new Color32(38, 92, 58, 255);
        static readonly Color32 PineLight = new Color32(58, 118, 66, 255);

        readonly RouteGeometry geo;
        readonly TrailTerrain terrain;
        readonly Transform root;
        readonly Material lit;

        int nx, nz;
        float x0, z0;
        TerrainPoint[,] corner;
        bool[,] known;
        bool[,] active;
        bool[,] fine;

        public TerrainMesher(RouteGeometry geo, Transform root, Material lit)
        {
            this.geo = geo;
            terrain = geo.Terrain;
            this.root = root;
            this.lit = lit;
        }

        public void Build()
        {
            SampleGrid();
            BuildLand();
            BuildPath();
        }

        void SampleGrid()
        {
            x0 = Mathf.Floor(((float)terrain.MinX - Extent) / Cell) * Cell;
            z0 = Mathf.Floor(((float)terrain.MinZ - Extent) / Cell) * Cell;
            nx = Mathf.CeilToInt(((float)terrain.MaxX + Extent - x0) / Cell);
            nz = Mathf.CeilToInt(((float)terrain.MaxZ + Extent - z0) / Cell);
            corner = new TerrainPoint[nx + 1, nz + 1];
            known = new bool[nx + 1, nz + 1];
            active = new bool[nx, nz];
            fine = new bool[nx, nz];

            for (int i = 0; i <= nx; i++)
            {
                for (int j = 0; j <= nz; j++)
                {
                    float x = x0 + i * Cell, z = z0 + j * Cell;
                    if (!terrain.PathWithin(x, z, Extent + Cell)) continue;
                    corner[i, j] = terrain.Sample(x, z);
                    known[i, j] = true;
                }
            }
            for (int i = 0; i < nx; i++)
            {
                for (int j = 0; j < nz; j++)
                {
                    if (!known[i, j] || !known[i + 1, j] || !known[i, j + 1] || !known[i + 1, j + 1]) continue;
                    double near = Min4(corner[i, j].PathDistance, corner[i + 1, j].PathDistance, corner[i, j + 1].PathDistance, corner[i + 1, j + 1].PathDistance);
                    if (near > Extent) continue;
                    active[i, j] = true;
                    double stream = Min4(corner[i, j].StreamDistance, corner[i + 1, j].StreamDistance, corner[i, j + 1].StreamDistance, corner[i + 1, j + 1].StreamDistance);
                    fine[i, j] = near <= FineWithin || stream <= FineNearStream;
                }
            }
        }

        /// <summary>0 below "from", 1 above "to", easing smoothly in between.</summary>
        static float Ramp(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        static double Min4(double a, double b, double c, double d)
        {
            return System.Math.Min(System.Math.Min(a, b), System.Math.Min(c, d));
        }

        bool IsFine(int i, int j)
        {
            return i >= 0 && j >= 0 && i < nx && j < nz && active[i, j] && fine[i, j];
        }

        void BuildLand()
        {
            var grid = new TerrainPoint[Sub + 1, Sub + 1];
            for (int ci = 0; ci < nx; ci += ChunkCells)
            {
                for (int cj = 0; cj < nz; cj += ChunkCells)
                {
                    MeshBuilder ground = null;
                    MeshBuilder scenery = null;
                    MeshBuilder detail = null;
                    for (int i = ci; i < Mathf.Min(nx, ci + ChunkCells); i++)
                    {
                        for (int j = cj; j < Mathf.Min(nz, cj + ChunkCells); j++)
                        {
                            if (!active[i, j]) continue;
                            if (ground == null)
                            {
                                ground = new MeshBuilder();
                                scenery = new MeshBuilder();
                                detail = new MeshBuilder();
                            }
                            if (fine[i, j]) AddFineCell(ground, i, j, grid);
                            else AddQuad(ground, x0 + i * Cell, z0 + j * Cell, Cell, corner[i, j], corner[i + 1, j], corner[i + 1, j + 1], corner[i, j + 1]);
                            Scatter(scenery, detail, i, j);
                        }
                    }
                    if (ground == null) continue;
                    string id = (ci / ChunkCells) + "," + (cj / ChunkCells);
                    ground.ToGameObject("Ground " + id, root, lit, false);
                    if (scenery.VertexCount > 0) scenery.ToGameObject("Scenery " + id, root, lit);
                    // Grass, flowers and reeds are too small to be worth a shadow.
                    if (detail.VertexCount > 0) detail.ToGameObject("Plants " + id, root, lit, false);
                }
            }
        }

        void AddFineCell(MeshBuilder m, int i, int j, TerrainPoint[,] grid)
        {
            float cx = x0 + i * Cell, cz = z0 + j * Cell;
            float step = Cell / Sub;
            // Where a fine cell meets a coarse one, its edge follows the coarse cell's
            // straight edge exactly, so there is no crack between them.
            bool west = !IsFine(i - 1, j), east = !IsFine(i + 1, j), south = !IsFine(i, j - 1), north = !IsFine(i, j + 1);
            TerrainPoint c00 = corner[i, j], c10 = corner[i + 1, j], c01 = corner[i, j + 1], c11 = corner[i + 1, j + 1];
            for (int a = 0; a <= Sub; a++)
            {
                for (int b = 0; b <= Sub; b++)
                {
                    TerrainPoint p;
                    if (a == 0 && b == 0) p = c00;
                    else if (a == Sub && b == 0) p = c10;
                    else if (a == 0 && b == Sub) p = c01;
                    else if (a == Sub && b == Sub) p = c11;
                    else
                    {
                        p = terrain.Sample(cx + a * step, cz + b * step);
                        float ta = a / (float)Sub, tb = b / (float)Sub;
                        if (a == 0 && west) p.Height = Lerp(c00.Height, c01.Height, tb);
                        else if (a == Sub && east) p.Height = Lerp(c10.Height, c11.Height, tb);
                        else if (b == 0 && south) p.Height = Lerp(c00.Height, c10.Height, ta);
                        else if (b == Sub && north) p.Height = Lerp(c01.Height, c11.Height, ta);
                    }
                    grid[a, b] = p;
                }
            }
            for (int a = 0; a < Sub; a++)
            {
                for (int b = 0; b < Sub; b++)
                {
                    AddQuad(m, cx + a * step, cz + b * step, step, grid[a, b], grid[a + 1, b], grid[a + 1, b + 1], grid[a, b + 1]);
                }
            }
        }

        static double Lerp(double a, double b, float t)
        {
            return a + (b - a) * t;
        }

        void AddQuad(MeshBuilder m, float x, float z, float size, TerrainPoint p00, TerrainPoint p10, TerrainPoint p11, TerrainPoint p01)
        {
            Vector3 a = new Vector3(x, (float)p00.Height, z);
            Vector3 b = new Vector3(x + size, (float)p10.Height, z);
            Vector3 c = new Vector3(x + size, (float)p11.Height, z + size);
            Vector3 d = new Vector3(x, (float)p01.Height, z + size);
            // Split along the flatter diagonal: on steep ground the other way gives a row of saw teeth.
            if (geo.Coast && System.Math.Abs(p00.Height - p11.Height) > System.Math.Abs(p10.Height - p01.Height))
            {
                m.Tri(a, b, d, LandColor(a, b, d, p00, p10, p01), Vector3.up);
                m.Tri(b, c, d, LandColor(b, c, d, p10, p11, p01), Vector3.up);
                return;
            }
            m.Tri(a, b, c, LandColor(a, b, c, p00, p10, p11), Vector3.up);
            m.Tri(a, c, d, LandColor(a, c, d, p00, p11, p01), Vector3.up);
        }

        Color32 LandColor(Vector3 a, Vector3 b, Vector3 c, TerrainPoint pa, TerrainPoint pb, TerrainPoint pc)
        {
            if (geo.Coast) return CoastColor(a, b, c, pa, pb, pc);
            Vector3 mid = (a + b + c) / 3f;
            int hx = Mathf.FloorToInt(mid.x * 4f), hz = Mathf.FloorToInt(mid.z * 4f);
            float jitter = 0.92f + (float)TerrainNoise.Hash(hx, hz, 1) * 0.16f;

            int wet = (pa.Wet ? 1 : 0) + (pb.Wet ? 1 : 0) + (pc.Wet ? 1 : 0);
            double water = System.Math.Min(pa.WaterDistance, System.Math.Min(pb.WaterDistance, pc.WaterDistance));
            double stream = System.Math.Min(pa.StreamDistance, System.Math.Min(pb.StreamDistance, pc.StreamDistance));
            if (wet >= 2) return MeshBuilder.Shade(stream < 3 ? StreamBed : LakeBed, jitter);
            if (stream < 2.2) return MeshBuilder.Shade(StreamBed, jitter * 1.08f);

            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            float steep = 1f - Mathf.Abs(n.y);
            float alt = geo.Altitude((float)pa.NearestRouteM);
            double path = (pa.PathDistance + pb.PathDistance + pc.PathDistance) / 3.0;

            if (water < 2.5 && stream > 3) return MeshBuilder.Shade(Sand, jitter);

            // Everything below blends instead of switching: meadow into forest floor,
            // green into the dry grass of the high country, grass into rock and snow.
            float patch = (float)TerrainNoise.Unit(mid.x * 0.05 + 20, mid.z * 0.05 + 20);
            float fine = (float)TerrainNoise.Unit(mid.x * 0.23 + 70, mid.z * 0.23 + 70);
            float dry = (float)TerrainNoise.Unit(mid.x * 0.017 + 300, mid.z * 0.017 + 300);
            Color32 low = MeshBuilder.Mix(ForestFloor, Grass, Ramp(0.3f, 0.7f, patch));
            low = MeshBuilder.Mix(low, Meadow, Ramp(0.55f, 0.85f, dry) * 0.7f);
            low = MeshBuilder.Mix(low, Moss, Ramp(0.62f, 0.9f, fine) * 0.5f);
            Color32 high = MeshBuilder.Mix(AlpineGrass, RockGrey, Ramp(0.45f, 0.7f, patch));
            Color32 ground = MeshBuilder.Mix(low, high, Ramp(0.56f, 0.76f, alt + (fine - 0.5f) * 0.08f));
            float snow = Ramp(0.78f, 0.9f, alt + (patch - 0.5f) * 0.25f);
            if (snow > 0.5f) return MeshBuilder.Shade(Snow, 0.95f + (float)TerrainNoise.Hash(hx, hz, 2) * 0.05f);

            // Trampled ground beside the dirt, fading out into the grass.
            if (path < 3.2) ground = MeshBuilder.Mix(Shoulder, ground, Ramp(1.5f, 3.2f, (float)path + (fine - 0.5f) * 1.2f));
            Color32 rock = MeshBuilder.Mix(RockGrey, RockWarm, fine);
            ground = MeshBuilder.Mix(ground, rock, Ramp(0.13f, 0.24f, steep));
            return MeshBuilder.Shade(ground, 0.95f + (jitter - 0.92f) * 0.6f);
        }

        // ---------- path ----------

        void BuildPath()
        {
            const float Step = 1f;
            const float ChunkM = 48f;
            const float Lift = 0.05f;
            float end = (float)geo.Route.LengthM + 6f;
            MeshBuilder m = null;
            float chunkStart = 0;
            int chunk = 0;
            for (float d = geo.MinDistance; d < end; d += Step)
            {
                if (m == null)
                {
                    m = new MeshBuilder();
                    chunkStart = d;
                }
                // The footbridges carry the path across the streams.
                if (geo.OnBoardwalk(d + Step * 0.5f))
                {
                    AddBoardwalk(m, d, Step);
                }
                else if (!geo.OnBridge(d + Step * 0.5f))
                {
                    Vector3 p0 = geo.PointAt(d) + Vector3.up * Lift, p1 = geo.PointAt(d + Step) + Vector3.up * Lift;
                    Vector3 r0 = geo.RightAt(d) * RouteGeometry.PathHalfWidth, r1 = geo.RightAt(d + Step) * RouteGeometry.PathHalfWidth;
                    int key = Mathf.RoundToInt(d);
                    Color32 dirt = geo.Coast ? RedDirt : Dirt;
                    Color32 left = MeshBuilder.Shade(dirt, 0.93f + (float)TerrainNoise.Hash(key, 0, 7) * 0.14f);
                    Color32 right = MeshBuilder.Shade(dirt, 0.93f + (float)TerrainNoise.Hash(key, 1, 7) * 0.14f);
                    m.Quad(p0 - r0, p1 - r1, p1, p0, left, Vector3.up);
                    m.Quad(p0, p1, p1 + r1, p0 + r0, right, Vector3.up);
                    // A short soft edge down into the ground on each side.
                    Vector3 drop = Vector3.down * (Lift + 0.12f);
                    Color32 edge = MeshBuilder.Shade(geo.Coast ? RedShoulder : Shoulder, 0.95f);
                    m.Quad(p0 - r0, p1 - r1, p1 - r1 * 1.3f + drop, p0 - r0 * 1.3f + drop, edge, Vector3.up);
                    m.Quad(p0 + r0, p1 + r1, p1 + r1 * 1.3f + drop, p0 + r0 * 1.3f + drop, edge, Vector3.up);
                }
                if (d + Step - chunkStart >= ChunkM || d + Step >= end)
                {
                    if (m.VertexCount > 0) m.ToGameObject("Path " + chunk, root, lit, false);
                    chunk++;
                    m = null;
                }
            }
        }

        // ---------- trees, bushes, flowers and rocks ----------

        void Scatter(MeshBuilder m, MeshBuilder small, int i, int j)
        {
            if (geo.Coast)
            {
                ScatterCoast(m, small, i, j);
                return;
            }
            var rng = new System.Random(i * 73856093 ^ j * 19349663);
            TerrainPoint here = corner[i, j];
            float alt = geo.Altitude((float)here.NearestRouteM);
            float cx = x0 + i * Cell, cz = z0 + j * Cell;
            // Woods come in stands: pine on some slopes, leafy trees and birch on others (lower down only).
            float stand = (float)TerrainNoise.Unit(cx * 0.012 + 40, cz * 0.012 + 40);
            float leafy = Ramp(0.45f, 0.62f, stand) * Mathf.Clamp01(1.6f - alt * 3.2f);
            // Glades: open patches with no trees, where the flowers are.
            float glade = Ramp(0.6f, 0.74f, (float)TerrainNoise.Unit(cx * 0.02 + 900, cz * 0.02 + 900));

            // Forest thins out toward the treeline at about 70 % of the climb,
            // and is thicker near the path where it is seen close up.
            float treeChance = Mathf.Clamp01(1.05f - alt * 1.5f) * (here.PathDistance < 30 ? 0.2f : 0.11f) * (1f - glade * 0.85f);
            for (int t = 0; t < 2; t++)
            {
                if (rng.NextDouble() > treeChance) continue;
                TerrainPoint p;
                Vector3 at = Spot(rng, i, j, out p);
                if (p.PathDistance < 4.2 || p.WaterDistance < 2.6 || p.Wet) continue;
                at.y -= 0.3f;
                double kind = rng.NextDouble();
                if (kind < leafy * 0.7f) AddLeafyTree(m, at, rng);
                else if (kind < leafy) AddBirch(m, at, rng);
                else AddPine(m, at, rng, 1f - alt * 0.45f);
            }

            // Bushes, mostly at the edge of the trees and beside the path.
            if (alt < 0.78f && rng.NextDouble() < 0.07 + (here.PathDistance < 14 ? 0.07 : 0))
            {
                TerrainPoint p;
                Vector3 at = Spot(rng, i, j, out p);
                if (p.PathDistance > 2.9 && p.WaterDistance > 1.8 && !p.Wet)
                {
                    float size = 0.45f + (float)rng.NextDouble() * 0.6f;
                    Color32 green = MeshBuilder.Shade(MeshBuilder.Mix(Bush, LeafDark, (float)rng.NextDouble()), 0.9f + (float)rng.NextDouble() * 0.25f);
                    m.Blob(at + Vector3.up * size * 0.45f, new Vector3(size, size * 0.7f, size), green, rng, 0.22f);
                    if (rng.NextDouble() < 0.5)
                    {
                        Vector3 beside = at + new Vector3((float)rng.NextDouble() - 0.5f, 0, (float)rng.NextDouble() - 0.5f) * size * 2.2f;
                        m.Blob(beside + Vector3.up * size * 0.3f, new Vector3(size, size * 0.6f, size) * 0.7f, MeshBuilder.Shade(green, 1.1f), rng, 0.22f);
                    }
                }
            }

            // A fallen log or a stump now and then in the forest.
            if (alt < 0.6f && here.PathDistance < 22 && rng.NextDouble() < 0.02)
            {
                TerrainPoint p;
                Vector3 at = Spot(rng, i, j, out p);
                if (p.PathDistance > 3.4 && p.WaterDistance > 3 && !p.Wet)
                {
                    if (rng.NextDouble() < 0.6)
                    {
                        float turn = (float)rng.NextDouble() * Mathf.PI, length = 1.6f + (float)rng.NextDouble() * 2.2f;
                        Vector3 along = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * length * 0.5f;
                        Vector3 a = at - along, b = at + along;
                        a.y = geo.HeightAt(a.x, a.z) + 0.16f;
                        b.y = geo.HeightAt(b.x, b.z) + 0.16f;
                        WaterBuilder.BoxBetween(m, a, b, 0.17f, 0.17f, MeshBuilder.Shade(Trunk, 0.9f + (float)rng.NextDouble() * 0.3f));
                    }
                    else
                    {
                        m.Cone(at + Vector3.down * 0.2f, 0.26f, 0.2f, 0.6f, 6, Trunk, (float)rng.NextDouble());
                        m.Cone(at + Vector3.up * 0.4f, 0.2f, 0.0f, 0.02f, 6, new Color32(190, 160, 110, 255), 0);
                    }
                }
            }

            float rockChance = 0.012f + alt * 0.07f;
            if (rng.NextDouble() < rockChance)
            {
                TerrainPoint p;
                Vector3 at = Spot(rng, i, j, out p);
                if (p.PathDistance > 2.4 && !(p.Wet && p.StreamDistance > 3))
                {
                    float size = 0.35f + (float)rng.NextDouble() * (0.8f + alt * 1.6f);
                    m.Rock(at + Vector3.up * size * 0.15f, size, MeshBuilder.Mix(RockGrey, RockWarm, (float)rng.NextDouble()), rng);
                }
            }
            // Boulders in and beside the streams.
            if (here.StreamDistance < 6 && rng.NextDouble() < 0.45)
            {
                TerrainPoint p;
                Vector3 at = Spot(rng, i, j, out p);
                if (p.StreamDistance < 3.2 && p.StreamDistance > 0.7 && p.PathDistance > 2.2)
                {
                    float size = 0.3f + (float)rng.NextDouble() * 0.5f;
                    m.Rock(at + Vector3.up * size * 0.2f, size, MeshBuilder.Shade(RockGrey, 0.9f), rng);
                }
            }

            // Close to the path, where you can see them: tufts of grass and drifts of flowers.
            if (here.PathDistance < 20 && alt < 0.86f)
            {
                int tufts = here.PathDistance < 9 ? 4 : 2;
                for (int t = 0; t < tufts; t++)
                {
                    TerrainPoint p;
                    Vector3 at = Spot(rng, i, j, out p);
                    if (p.PathDistance < 1.75 || p.Wet || p.StreamDistance < 1.6) continue;
                    Color32 blade = MeshBuilder.Shade(MeshBuilder.Mix(Blade, BladeDry, Mathf.Clamp01(alt * 1.5f - 0.3f + (float)rng.NextDouble() * 0.3f)), 0.85f + (float)rng.NextDouble() * 0.3f);
                    AddTuft(small, at, rng, blade, p.WaterDistance < 2.5 ? 1.7f : 1f);
                }
                // Each drift is one colour, as wild flowers tend to be.
                float drift = (float)TerrainNoise.Unit(cx * 0.045 + 1200, cz * 0.045 + 1200);
                if (drift > 0.56f && alt < 0.8f)
                {
                    Color32 petal = Petals[(int)(TerrainNoise.Unit(cx * 0.011 + 77, cz * 0.011 + 77) * 5.99)];
                    int flowers = 2 + rng.Next(5);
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

        /// <summary>A random spot in a grid cell, on the ground.</summary>
        Vector3 Spot(System.Random rng, int i, int j, out TerrainPoint p)
        {
            float x = x0 + (i + (float)rng.NextDouble()) * Cell, z = z0 + (j + (float)rng.NextDouble()) * Cell;
            p = terrain.Sample(x, z);
            return new Vector3(x, (float)p.Height, z);
        }

        static void AddPine(MeshBuilder m, Vector3 p, System.Random rng, float scale)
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

        /// <summary>A broad-leaved tree: a trunk and a crown of two or three rounded masses. A few have turned gold or rust.</summary>
        static void AddLeafyTree(MeshBuilder m, Vector3 p, System.Random rng)
        {
            float h = 4.5f + (float)rng.NextDouble() * 4f;
            float r = h * (0.26f + (float)rng.NextDouble() * 0.08f);
            double turn = rng.NextDouble();
            Color32 leaf = turn < 0.08 ? LeafGold : turn < 0.13 ? LeafRust : MeshBuilder.Mix(Leaf, LeafDark, (float)rng.NextDouble());
            leaf = MeshBuilder.Shade(leaf, 0.9f + (float)rng.NextDouble() * 0.2f);
            m.Cone(p, h * 0.045f, h * 0.03f, h * 0.55f, 5, MeshBuilder.Shade(Trunk, 0.9f), (float)rng.NextDouble());
            Vector3 crown = p + Vector3.up * (h * 0.62f);
            m.Blob(crown, new Vector3(r, r * 0.85f, r), leaf, rng, 0.2f);
            int extra = 1 + rng.Next(2);
            for (int k = 0; k < extra; k++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                Vector3 off = new Vector3(Mathf.Cos(a), 0.25f + (float)rng.NextDouble() * 0.5f, Mathf.Sin(a)) * r * 0.7f;
                m.Blob(crown + off, new Vector3(r, r * 0.8f, r) * 0.68f, MeshBuilder.Shade(leaf, 1.07f), rng, 0.2f);
            }
        }

        /// <summary>A birch: a slim pale trunk with dark marks and a light, airy crown.</summary>
        static void AddBirch(MeshBuilder m, Vector3 p, System.Random rng)
        {
            float h = 5.5f + (float)rng.NextDouble() * 3.5f;
            float twist = (float)rng.NextDouble();
            m.Cone(p, 0.11f, 0.06f, h * 0.8f, 5, Birch, twist);
            for (int k = 0; k < 3; k++)
            {
                float y = h * (0.12f + 0.16f * k + (float)rng.NextDouble() * 0.05f);
                m.Cone(p + Vector3.up * y, 0.105f, 0.1f, 0.07f, 5, new Color32(60, 56, 52, 255), twist);
            }
            Color32 leaf = MeshBuilder.Shade(rng.NextDouble() < 0.15 ? LeafGold : new Color32(128, 178, 74, 255), 0.9f + (float)rng.NextDouble() * 0.2f);
            float r = h * 0.17f;
            m.Blob(p + Vector3.up * (h * 0.74f), new Vector3(r, r * 1.5f, r), leaf, rng, 0.25f);
            m.Blob(p + Vector3.up * (h * 0.56f) + new Vector3(r * 0.5f, 0, r * 0.3f), new Vector3(r, r, r) * 0.75f, MeshBuilder.Shade(leaf, 0.92f), rng, 0.25f);
        }

        static void AddTuft(MeshBuilder m, Vector3 p, System.Random rng, Color32 color, float tall)
        {
            int blades = 3 + rng.Next(3);
            for (int k = 0; k < blades; k++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                Vector3 side = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 foot = p + new Vector3((float)rng.NextDouble() - 0.5f, 0, (float)rng.NextDouble() - 0.5f) * 0.3f;
                float h = (0.22f + (float)rng.NextDouble() * 0.26f) * tall;
                Vector3 tip = foot + Vector3.up * h + side * (h * 0.35f);
                Vector3 across = new Vector3(-side.z, 0, side.x) * 0.045f;
                m.Tri(foot - across, foot + across, tip, MeshBuilder.Shade(color, 0.9f + k * 0.05f), Vector3.up);
            }
        }

        static void AddFlower(MeshBuilder m, Vector3 p, System.Random rng, Color32 petal)
        {
            float h = 0.18f + (float)rng.NextDouble() * 0.22f;
            Vector3 head = p + Vector3.up * h;
            Vector3 across = new Vector3(0.012f, 0, 0);
            m.Tri(p - across, p + across, head, new Color32(86, 140, 60, 255), Vector3.up);
            // A little four-sided bloom, tilted so it catches the eye from the path.
            float s = 0.055f + (float)rng.NextDouble() * 0.035f;
            float a = (float)rng.NextDouble() * Mathf.PI;
            Vector3 u = new Vector3(Mathf.Cos(a), 0.3f, Mathf.Sin(a)) * s, v = new Vector3(-Mathf.Sin(a), 0.3f, Mathf.Cos(a)) * s;
            m.Quad(head - u, head - v, head + u, head + v, petal, Vector3.up);
            m.Tri(head - u * 0.35f, head + v * 0.35f, head + u * 0.35f + Vector3.up * 0.02f, new Color32(250, 214, 80, 255), Vector3.up);
        }
    }
}
