using Treadmill.Core.Routes;
using UnityEngine;

namespace Treadmill.App.World
{
    /// <summary>
    /// Turns the height map into meshes: the land as a grid (fine near the path
    /// and the streams, coarse farther out), the dirt path laid on top of it, and
    /// the trees and rocks.
    /// </summary>
    public sealed class TerrainMesher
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
                    for (int i = ci; i < Mathf.Min(nx, ci + ChunkCells); i++)
                    {
                        for (int j = cj; j < Mathf.Min(nz, cj + ChunkCells); j++)
                        {
                            if (!active[i, j]) continue;
                            if (ground == null)
                            {
                                ground = new MeshBuilder();
                                scenery = new MeshBuilder();
                            }
                            if (fine[i, j]) AddFineCell(ground, i, j, grid);
                            else AddQuad(ground, x0 + i * Cell, z0 + j * Cell, Cell, corner[i, j], corner[i + 1, j], corner[i + 1, j + 1], corner[i, j + 1]);
                            Scatter(scenery, i, j);
                        }
                    }
                    if (ground == null) continue;
                    string id = (ci / ChunkCells) + "," + (cj / ChunkCells);
                    ground.ToGameObject("Ground " + id, root, lit);
                    if (scenery.VertexCount > 0) scenery.ToGameObject("Scenery " + id, root, lit);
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
            m.Tri(a, b, c, LandColor(a, b, c, p00, p10, p11), Vector3.up);
            m.Tri(a, c, d, LandColor(a, c, d, p00, p11, p01), Vector3.up);
        }

        Color32 LandColor(Vector3 a, Vector3 b, Vector3 c, TerrainPoint pa, TerrainPoint pb, TerrainPoint pc)
        {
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
            if (steep > 0.2f) return MeshBuilder.Shade(RockGrey, jitter);
            // Trampled ground beside the dirt.
            if (path < 2.1) return MeshBuilder.Shade(Shoulder, jitter);

            float patch = (float)TerrainNoise.Unit(mid.x * 0.05 + 20, mid.z * 0.05 + 20);
            if (alt > 0.82f && patch > 0.42f) return MeshBuilder.Shade(Snow, 0.96f + (float)TerrainNoise.Hash(hx, hz, 2) * 0.04f);
            if (alt > 0.68f) return MeshBuilder.Shade(patch > 0.55f ? RockGrey : AlpineGrass, jitter);
            return MeshBuilder.Shade(patch > 0.5f ? Grass : ForestFloor, jitter);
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
                if (!geo.OnBridge(d + Step * 0.5f))
                {
                    Vector3 p0 = geo.PointAt(d) + Vector3.up * Lift, p1 = geo.PointAt(d + Step) + Vector3.up * Lift;
                    Vector3 r0 = geo.RightAt(d) * RouteGeometry.PathHalfWidth, r1 = geo.RightAt(d + Step) * RouteGeometry.PathHalfWidth;
                    int key = Mathf.RoundToInt(d);
                    Color32 left = MeshBuilder.Shade(Dirt, 0.93f + (float)TerrainNoise.Hash(key, 0, 7) * 0.14f);
                    Color32 right = MeshBuilder.Shade(Dirt, 0.93f + (float)TerrainNoise.Hash(key, 1, 7) * 0.14f);
                    m.Quad(p0 - r0, p1 - r1, p1, p0, left, Vector3.up);
                    m.Quad(p0, p1, p1 + r1, p0 + r0, right, Vector3.up);
                    // A short soft edge down into the ground on each side.
                    Vector3 drop = Vector3.down * (Lift + 0.12f);
                    Color32 edge = MeshBuilder.Shade(Shoulder, 0.95f);
                    m.Quad(p0 - r0, p1 - r1, p1 - r1 * 1.3f + drop, p0 - r0 * 1.3f + drop, edge, Vector3.up);
                    m.Quad(p0 + r0, p1 + r1, p1 + r1 * 1.3f + drop, p0 + r0 * 1.3f + drop, edge, Vector3.up);
                }
                if (d + Step - chunkStart >= ChunkM || d + Step >= end)
                {
                    if (m.VertexCount > 0) m.ToGameObject("Path " + chunk, root, lit);
                    chunk++;
                    m = null;
                }
            }
        }

        // ---------- trees and rocks ----------

        void Scatter(MeshBuilder m, int i, int j)
        {
            var rng = new System.Random(i * 73856093 ^ j * 19349663);
            TerrainPoint here = corner[i, j];
            float alt = geo.Altitude((float)here.NearestRouteM);
            // Forest thins out toward the treeline at about 70 % of the climb,
            // and is thicker near the path where it is seen close up.
            float treeChance = Mathf.Clamp01(1.05f - alt * 1.5f) * (here.PathDistance < 30 ? 0.2f : 0.11f);
            for (int t = 0; t < 2; t++)
            {
                if (rng.NextDouble() > treeChance) continue;
                float x = x0 + (i + (float)rng.NextDouble()) * Cell, z = z0 + (j + (float)rng.NextDouble()) * Cell;
                TerrainPoint p = terrain.Sample(x, z);
                if (p.PathDistance < 4.2 || p.WaterDistance < 2.6 || p.Wet) continue;
                AddTree(m, new Vector3(x, (float)p.Height - 0.3f, z), rng, 1f - alt * 0.45f);
            }

            float rockChance = 0.012f + alt * 0.07f;
            if (rng.NextDouble() < rockChance)
            {
                float x = x0 + (i + (float)rng.NextDouble()) * Cell, z = z0 + (j + (float)rng.NextDouble()) * Cell;
                TerrainPoint p = terrain.Sample(x, z);
                if (p.PathDistance > 2.4 && !(p.Wet && p.StreamDistance > 3))
                {
                    float size = 0.35f + (float)rng.NextDouble() * (0.8f + alt * 1.6f);
                    m.Rock(new Vector3(x, (float)p.Height + size * 0.15f, z), size, RockGrey, rng);
                }
            }
            // Boulders in and beside the streams.
            if (here.StreamDistance < 6 && rng.NextDouble() < 0.45)
            {
                float x = x0 + (i + (float)rng.NextDouble()) * Cell, z = z0 + (j + (float)rng.NextDouble()) * Cell;
                TerrainPoint p = terrain.Sample(x, z);
                if (p.StreamDistance < 3.2 && p.StreamDistance > 0.7 && p.PathDistance > 2.2)
                {
                    float size = 0.3f + (float)rng.NextDouble() * 0.5f;
                    m.Rock(new Vector3(x, (float)p.Height + size * 0.2f, z), size, MeshBuilder.Shade(RockGrey, 0.9f), rng);
                }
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
    }
}
