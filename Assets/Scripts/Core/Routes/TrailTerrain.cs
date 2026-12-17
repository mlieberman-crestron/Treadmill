using System;
using System.Collections.Generic;

namespace Treadmill.Core.Routes
{
    /// <summary>Smooth repeatable noise, so the land is the same on every device and in tests.</summary>
    public static class TerrainNoise
    {
        static readonly int[] Perm = BuildPerm();

        static int[] BuildPerm()
        {
            var p = new int[512];
            var rng = new Random(385);
            var b = new int[256];
            for (int i = 0; i < 256; i++) b[i] = i;
            for (int i = 255; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int t = b[i];
                b[i] = b[j];
                b[j] = t;
            }
            for (int i = 0; i < 512; i++) p[i] = b[i & 255];
            return p;
        }

        static double Fade(double t) { return t * t * t * (t * (t * 6 - 15) + 10); }

        static double Grad(int hash, double x, double y)
        {
            switch (hash & 7)
            {
                case 0: return x + y;
                case 1: return x - y;
                case 2: return -x + y;
                case 3: return -x - y;
                case 4: return x;
                case 5: return -x;
                case 6: return y;
                default: return -y;
            }
        }

        /// <summary>Perlin noise, roughly -1 to 1.</summary>
        public static double Signed(double x, double y)
        {
            double fx = Math.Floor(x), fy = Math.Floor(y);
            int xi = (int)fx & 255, yi = (int)fy & 255;
            double xf = x - fx, yf = y - fy;
            double u = Fade(xf), v = Fade(yf);
            int aa = Perm[Perm[xi] + yi], ab = Perm[Perm[xi] + yi + 1];
            int ba = Perm[Perm[xi + 1] + yi], bb = Perm[Perm[xi + 1] + yi + 1];
            double x1 = Grad(aa, xf, yf) + (Grad(ba, xf - 1, yf) - Grad(aa, xf, yf)) * u;
            double x2 = Grad(ab, xf, yf - 1) + (Grad(bb, xf - 1, yf - 1) - Grad(ab, xf, yf - 1)) * u;
            return (x1 + (x2 - x1) * v) * 1.4;
        }

        /// <summary>0 to 1.</summary>
        public static double Unit(double x, double y)
        {
            return Math.Max(0, Math.Min(1, Signed(x, y) * 0.5 + 0.5));
        }

        /// <summary>A repeatable pseudo-random number 0 to 1 for a whole-number grid position.</summary>
        public static double Hash(int x, int y, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) ^ (uint)(y * 668265263) ^ (uint)(salt * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (double)0x1000000;
            }
        }
    }

    /// <summary>Everything the world needs to know about one spot on the map.</summary>
    public struct TerrainPoint
    {
        public double Height;

        /// <summary>Horizontal distance to the centre of the path.</summary>
        public double PathDistance;

        /// <summary>Route distance of the nearest bit of path.</summary>
        public double NearestRouteM;

        /// <summary>Horizontal distance to the nearest stream centre or lake shore (0 inside the lake); large if none is near.</summary>
        public double WaterDistance;

        /// <summary>Horizontal distance to the nearest stream centre; large if none is near.</summary>
        public double StreamDistance;

        /// <summary>True where the spot is under the lake or in a stream bed.</summary>
        public bool Wet;
    }

    /// <summary>
    /// The land around the trail as a height map. Each metre of path says "I am
    /// at this height and the hillside here slopes this way"; a spot on the map
    /// takes a blend of what the nearby path says, weighted strongly to the
    /// nearest. That makes the ground between two switchback legs a natural
    /// slope from the lower leg to the upper one. A level bench is cut for the
    /// path, then the stream beds and the lake are dug out.
    /// </summary>
    public sealed class TrailTerrain
    {
        /// <summary>Half-width of the level bench the path sits on.</summary>
        public const double BenchM = 2.8;

        /// <summary>Distance from the path centre at which the natural hillside is back.</summary>
        public const double BlendM = 6.0;

        const double CellM = 16;

        readonly TrailLayout layout;
        readonly int n;
        readonly double[] px, pz, pe, dirx, dirz, grade, crossx, crossz, summit;
        // Real trails only: the land's height relative to the path at set distances left and right of it.
        readonly float[] sideAt, sideHeight;
        readonly int sideCount;
        // Path samples by map cell. Far from the path the land only needs every 4th or 12th sample.
        static readonly int[] Strides = { 1, 4, 12 };
        readonly Dictionary<long, List<int>>[] cellsByStride = new Dictionary<long, List<int>>[3];
        Dictionary<long, List<int>> cells;
        readonly List<TrailStream> streams = new List<TrailStream>();

        public TrailLayout Layout { get { return layout; } }
        public IList<TrailStream> Streams { get { return streams; } }
        public TrailLake Lake { get; private set; }

        /// <summary>True where the route runs beside the sea.</summary>
        public bool HasSea { get; private set; }

        /// <summary>Height of the sea's surface, on the same scale as every other height here (0 is the trailhead).</summary>
        public double SeaLevel { get; private set; }

        public double MinX { get; private set; }
        public double MaxX { get; private set; }
        public double MinZ { get; private set; }
        public double MaxZ { get; private set; }

        public TrailTerrain(TrailLayout layout)
        {
            this.layout = layout;
            RouteProfile route = layout.Route;
            n = layout.SampleCount;
            px = new double[n];
            pz = new double[n];
            pe = new double[n];
            dirx = new double[n];
            dirz = new double[n];
            grade = new double[n];
            crossx = new double[n];
            crossz = new double[n];
            summit = new double[n];
            RouteMap map = route.Map;
            if (map != null)
            {
                // The path itself is one more known spot: level with itself.
                sideCount = map.CrossOffsetsM.Length + 1;
                sideAt = new float[sideCount];
                int zeroAt = 0;
                while (zeroAt < map.CrossOffsetsM.Length && map.CrossOffsetsM[zeroAt] < 0) zeroAt++;
                for (int k = 0; k < sideCount; k++) sideAt[k] = k < zeroAt ? map.CrossOffsetsM[k] : k == zeroAt ? 0 : map.CrossOffsetsM[k - 1];
                sideHeight = new float[n * sideCount];
                int rows = map.X.Length, per = map.CrossOffsetsM.Length;
                for (int i = 0; i < n; i++)
                {
                    double f = Math.Max(0, Math.Min(rows - 1, layout.DistanceOfSample(i) / map.StepM));
                    int r0 = Math.Min(rows - 2, (int)f);
                    double t = f - r0;
                    for (int k = 0; k < sideCount; k++)
                    {
                        if (k == zeroAt) continue;
                        int c = k < zeroAt ? k : k - 1;
                        sideHeight[i * sideCount + k] = (float)(map.CrossM[r0 * per + c] * (1 - t) + map.CrossM[(r0 + 1) * per + c] * t);
                    }
                }
                HasSea = map.HasOcean;
                SeaLevel = -route.StartElevationM;
            }
            MinX = MinZ = double.MaxValue;
            MaxX = MaxZ = double.MinValue;

            for (int i = 0; i < n; i++)
            {
                double d = layout.DistanceOfSample(i);
                px[i] = layout.SampleX(i);
                pz[i] = layout.SampleZ(i);
                pe[i] = PathHeight(d);
                double h = layout.SampleHeading(i);
                dirx[i] = Math.Sin(h);
                dirz[i] = Math.Cos(h);
                grade[i] = (PathHeight(d + 1) - PathHeight(d - 1)) / 2.0;

                // Which way the hillside climbs. In the switchbacks it is the slope the
                // legs were laid out on; elsewhere the mountain still rises to the north,
                // with a slow sideways lean that comes and goes.
                TrailLayout.Zone zone;
                double w = layout.ZoneWeightAt(d, out zone);
                // Only an invented mountain has a summit that falls away on every side.
                double past = map != null ? 0 : Smooth((d - (route.LengthM - 70)) / 80.0);
                summit[i] = past;
                double north = 0.3 * (1 - past) - 0.3 * past;
                double lean = 0.12 * Math.Sin(d / 230.0);
                double gx = lean * dirz[i], gz = north - lean * dirx[i];
                double s = layout.HillSlopeAt(d);
                gx = gx * (1 - w);
                gz = gz * (1 - w) + s * w;
                // Only the part across the path counts; along the path the route's own grade rules.
                double along = gx * dirx[i] + gz * dirz[i];
                crossx[i] = gx - along * dirx[i];
                crossz[i] = gz - along * dirz[i];

                MinX = Math.Min(MinX, px[i]);
                MaxX = Math.Max(MaxX, px[i]);
                MinZ = Math.Min(MinZ, pz[i]);
                MaxZ = Math.Max(MaxZ, pz[i]);

                long key = Key((int)Math.Floor(px[i] / CellM), (int)Math.Floor(pz[i] / CellM));
                for (int level = 0; level < Strides.Length; level++)
                {
                    if (cellsByStride[level] == null) cellsByStride[level] = new Dictionary<long, List<int>>();
                    if (i % Strides[level] != 0) continue;
                    List<int> list;
                    if (!cellsByStride[level].TryGetValue(key, out list))
                    {
                        list = new List<int>();
                        cellsByStride[level][key] = list;
                    }
                    list.Add(i);
                }
            }
            cells = cellsByStride[0];

            if (route.Lake != null) Lake = new TrailLake(this, route.Lake);
            if (route.StreamsAtM != null)
            {
                foreach (double at in route.StreamsAtM) streams.Add(new TrailStream(this, at));
            }
        }

        /// <summary>Path height above the trailhead. Past the summit the ground drops away again.</summary>
        public double PathHeight(double d)
        {
            double e = layout.ElevationAt(d);
            if (layout.FromMap)
            {
                // A real trail that ends on a beach: the sand runs gently on down into the sea.
                double beyond = d - (layout.Route.LengthM + 4);
                if (beyond > 0 && HasSea) e -= beyond * 0.09;
                return e;
            }
            double over = d - (layout.Route.LengthM + 12);
            if (over > 0) e -= Math.Min(over * 0.3, over * over * 0.012);
            return e;
        }

        static long Key(int cx, int cz)
        {
            return ((long)cx << 32) ^ (uint)cz;
        }

        static double Smooth(double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return t * t * (3 - 2 * t);
        }

        /// <summary>Nearest path sample to a map position: its index and its distance.</summary>
        public int Nearest(double x, double z, out double distance)
        {
            int cx = (int)Math.Floor(x / CellM), cz = (int)Math.Floor(z / CellM);
            int best = -1;
            double bestD2 = double.MaxValue;
            for (int ring = 0; ring < 64; ring++)
            {
                // Once something is found, one more ring is enough to be sure nothing nearer was missed.
                if (best >= 0 && bestD2 <= (ring - 1) * CellM * (ring - 1) * CellM) break;
                for (int ix = cx - ring; ix <= cx + ring; ix++)
                {
                    for (int iz = cz - ring; iz <= cz + ring; iz++)
                    {
                        if (Math.Max(Math.Abs(ix - cx), Math.Abs(iz - cz)) != ring) continue;
                        List<int> list;
                        if (!cells.TryGetValue(Key(ix, iz), out list)) continue;
                        for (int k = 0; k < list.Count; k++)
                        {
                            int i = list[k];
                            double dx = x - px[i], dz = z - pz[i];
                            double d2 = dx * dx + dz * dz;
                            if (d2 < bestD2)
                            {
                                bestD2 = d2;
                                best = i;
                            }
                        }
                    }
                }
            }
            distance = Math.Sqrt(bestD2);
            return best;
        }

        /// <summary>True if any part of the path is within the given range (a cheap test, slightly generous).</summary>
        public bool PathWithin(double x, double z, double range)
        {
            int c0x = (int)Math.Floor((x - range) / CellM), c1x = (int)Math.Floor((x + range) / CellM);
            int c0z = (int)Math.Floor((z - range) / CellM), c1z = (int)Math.Floor((z + range) / CellM);
            for (int ix = c0x; ix <= c1x; ix++)
            {
                for (int iz = c0z; iz <= c1z; iz++)
                {
                    if (cells.ContainsKey(Key(ix, iz))) return true;
                }
            }
            return false;
        }

        /// <summary>The land before any water is dug into it.</summary>
        public double DryHeight(double x, double z, out double pathDistance, out double nearestRouteM)
        {
            double nearest;
            int ni = Nearest(x, z, out nearest);
            pathDistance = nearest;
            nearestRouteM = layout.DistanceOfSample(ni);

            // Near the path every sample counts; farther out a thinner set is enough.
            // The two sets are cross-faded so the land has no seam where they swap.
            double height;
            if (nearest < 12) height = Blend(x, z, nearest, 0);
            else if (nearest < 18) height = Mix(Blend(x, z, nearest, 0), Blend(x, z, nearest, 1), (nearest - 12) / 6);
            else if (nearest < 36) height = Blend(x, z, nearest, 1);
            else if (nearest < 46) height = Mix(Blend(x, z, nearest, 1), Blend(x, z, nearest, 2), (nearest - 36) / 10);
            else height = Blend(x, z, nearest, 2);

            // Roughness grows away from the path; the bench itself stays clean.
            double t = Math.Max(0, nearest - BlendM);
            double top = summit[ni];
            double rough = TerrainNoise.Signed(x * 0.028 + 500, z * 0.028 + 500) * Math.Min(t * 0.22, 8)
                + TerrainNoise.Signed(x * 0.11 + 90, z * 0.11 + 90) * Math.Min(t * 0.2, 1.4);
            if (sideHeight != null)
            {
                // The real land already has its own shape; add only a little, and none to the sea bed.
                rough *= 0.45;
                if (HasSea) rough *= Math.Max(0, Math.Min(1, (height - SeaLevel - 0.6) / 4.0));
            }
            height += rough;
            // The top of the mountain falls away on every side.
            height -= top * Math.Min(t * t * 0.01, t * 0.45);
            return height;
        }

        static double Mix(double a, double b, double t)
        {
            return a + (b - a) * Smooth(t);
        }

        double Blend(double x, double z, double nearest, int level)
        {
            double radius = Math.Max(16, nearest * 2.4);
            double r2 = radius * radius;
            Dictionary<long, List<int>> table = cellsByStride[level];
            int c0x = (int)Math.Floor((x - radius) / CellM), c1x = (int)Math.Floor((x + radius) / CellM);
            int c0z = (int)Math.Floor((z - radius) / CellM), c1z = (int)Math.Floor((z + radius) / CellM);
            double sum = 0, weights = 0;
            for (int ix = c0x; ix <= c1x; ix++)
            {
                for (int iz = c0z; iz <= c1z; iz++)
                {
                    List<int> list;
                    if (!table.TryGetValue(Key(ix, iz), out list)) continue;
                    for (int k = 0; k < list.Count; k++)
                    {
                        int i = list[k];
                        double dx = x - px[i], dz = z - pz[i];
                        double d2 = dx * dx + dz * dz;
                        if (d2 >= r2) continue;
                        double q = d2 + 0.5;
                        // Fades to nothing at the edge of the search circle, so samples never pop in.
                        double edge = 1 - d2 / r2;
                        double w = edge * edge / (q * q * Math.Sqrt(q));
                        double along = dx * dirx[i] + dz * dirz[i];
                        double dist = Math.Sqrt(d2);
                        // Level across the bench, then the hillside takes over.
                        double m = Smooth((dist - BenchM) / (BlendM - BenchM));
                        double side = sideHeight != null ? SideHeight(i, dx * dirz[i] - dz * dirx[i]) : crossx[i] * dx + crossz[i] * dz;
                        double est = pe[i] + grade[i] * along + m * side;
                        sum += est * w;
                        weights += w;
                    }
                }
            }
            // The thinner sets can miss the circle on a tight bend; the full set never does.
            if (weights <= 0) return level == 0 ? pe[Math.Max(0, Nearest(x, z, out nearest))] : Blend(x, z, nearest, 0);
            return sum / weights;
        }

        /// <summary>Real trails: the land's height relative to path sample i, at a distance to the right of it (negative is left).</summary>
        double SideHeight(int i, double lateral)
        {
            int row = i * sideCount;
            if (lateral <= sideAt[0]) return sideHeight[row];
            for (int k = 1; k < sideCount; k++)
            {
                if (lateral > sideAt[k]) continue;
                double t = (lateral - sideAt[k - 1]) / (sideAt[k] - sideAt[k - 1]);
                return sideHeight[row + k - 1] + (sideHeight[row + k] - sideHeight[row + k - 1]) * t;
            }
            return sideHeight[row + sideCount - 1];
        }

        public TerrainPoint Sample(double x, double z)
        {
            var p = new TerrainPoint { WaterDistance = 1e9, StreamDistance = 1e9 };
            p.Height = DryHeight(x, z, out p.PathDistance, out p.NearestRouteM);
            if (Lake != null) Lake.Apply(x, z, ref p);
            for (int i = 0; i < streams.Count; i++) streams[i].Apply(x, z, ref p);
            return p;
        }

        public double HeightAt(double x, double z)
        {
            return Sample(x, z).Height;
        }
    }

    /// <summary>Where a route wants its lake: beside the path at a distance along the route.</summary>
    public sealed class LakeSpec
    {
        public double AtM;
        public double OffsetM = 34;
        public double RadiusM = 19;
    }

    /// <summary>A small mountain lake in a hollow beside the path.</summary>
    public sealed class TrailLake
    {
        const double ShoreM = 20;

        public double X { get; private set; }
        public double Z { get; private set; }
        public double Radius { get; private set; }

        /// <summary>Height of the water surface above the trailhead.</summary>
        public double Level { get; private set; }

        public double NearRouteM { get; private set; }

        public TrailLake(TrailTerrain terrain, LakeSpec spec)
        {
            TrailLayout layout = terrain.Layout;
            double x, z;
            layout.PointAt(spec.AtM, out x, out z);
            double h = layout.HeadingAt(spec.AtM);
            double rx = Math.Cos(h), rz = -Math.Sin(h);
            // Water collects on the low side of the path.
            double pd, rm;
            double right = terrain.DryHeight(x + rx * spec.OffsetM, z + rz * spec.OffsetM, out pd, out rm);
            double left = terrain.DryHeight(x - rx * spec.OffsetM, z - rz * spec.OffsetM, out pd, out rm);
            double side = right <= left ? 1 : -1;
            X = x + rx * spec.OffsetM * side;
            Z = z + rz * spec.OffsetM * side;
            Radius = spec.RadiusM;
            NearRouteM = spec.AtM;
            Level = Math.Min(right, left) + 0.8;
            // Never above the path: a lake that floods the trail is a different app.
            Level = Math.Min(Level, layout.ElevationAt(spec.AtM) - 1.2);
        }

        /// <summary>Shore radius in a given direction: not quite round.</summary>
        public double RadiusToward(double dx, double dz)
        {
            double a = Math.Atan2(dz, dx);
            return Radius * (1 + 0.14 * Math.Sin(a * 3 + 0.7) + 0.08 * Math.Sin(a * 5 + 2.1));
        }

        public void Apply(double x, double z, ref TerrainPoint p)
        {
            double dx = x - X, dz = z - Z;
            double r = Math.Sqrt(dx * dx + dz * dz);
            double shore = RadiusToward(dx, dz);
            if (r > shore + ShoreM) return;
            p.WaterDistance = Math.Min(p.WaterDistance, Math.Max(0, r - shore));
            if (r <= shore)
            {
                double k = 1 - r / shore;
                p.Height = Level - 0.15 - 1.6 * k * (2 - k);
                p.Wet = true;
                return;
            }
            // A gentle beach, then back to the hillside. The path's bench is left alone.
            double t = (r - shore) / ShoreM;
            double beach = Level + 0.1 + t * 0.6;
            double keep = t * t * (3 - 2 * t);
            double nearPath = 1 - Math.Max(0, Math.Min(1, (p.PathDistance - TrailTerrain.BenchM) / 3.0));
            keep = Math.Max(keep, nearPath);
            p.Height = beach + (p.Height - beach) * keep;
        }
    }

    /// <summary>A footbridge where a stream passes under the path.</summary>
    public sealed class StreamCrossing
    {
        public double RouteM;
        public double LengthM;
    }

    /// <summary>
    /// A stream running down the mountain, wandering a little. It runs as close
    /// to straight downhill (south) as it can while still meeting the path at a
    /// decent angle. Wherever it meets the path there is a footbridge, so in the
    /// switchbacks one stream is crossed again on every leg.
    /// </summary>
    public sealed class TrailStream
    {
        public const double ReachM = 95;
        public const double BedHalfWidthM = 1.1;
        const double BankSlope = 0.75;
        const double DepthM = 0.9;

        readonly double anchorX, anchorZ;
        // Unit vector pointing upstream, and the one to its right.
        readonly double upX, upZ, sideX, sideZ;
        readonly double[] bed; // every metre from -ReachM (downstream end) to +ReachM

        public IList<StreamCrossing> Crossings { get; private set; }

        public TrailStream(TrailTerrain terrain, double atRouteM)
        {
            TrailLayout layout = terrain.Layout;
            layout.PointAt(atRouteM, out anchorX, out anchorZ);

            // Square to the path where possible, but never more than 50 degrees off the fall line.
            double h = layout.HeadingAt(atRouteM);
            if (layout.FromMap)
            {
                // On a real coast trail the land climbs to the left of the path and the sea is to the right:
                // the stream comes straight down across the path.
                upX = -Math.Cos(h);
                upZ = Math.Sin(h);
            }
            else
            {
                double tilt = h >= 0 ? h - Math.PI / 2 : h + Math.PI / 2;
                tilt = Math.Max(-0.87, Math.Min(0.87, tilt));
                upX = Math.Sin(tilt);
                upZ = Math.Cos(tilt);
            }
            sideX = upZ;
            sideZ = -upX;

            int count = (int)(2 * ReachM) + 1;

            // Bridges: every place the path changes side of the stream.
            Crossings = new List<StreamCrossing>();
            var crossingT = new List<double>();
            var crossingLimit = new List<double>();
            bool had = false;
            bool prevRight = false;
            for (int i = 0; i < layout.SampleCount; i++)
            {
                double t, off;
                ToStream(layout.SampleX(i), layout.SampleZ(i), out t, out off);
                if (Math.Abs(t) > ReachM - 12)
                {
                    had = false;
                    continue;
                }
                bool right = off >= 0;
                if (had && right != prevRight)
                {
                    double d = layout.DistanceOfSample(i) - 0.5;
                    double ph = layout.SampleHeading(i);
                    double across = Math.Abs(Math.Sin(ph) * sideX + Math.Cos(ph) * sideZ);
                    Crossings.Add(new StreamCrossing
                    {
                        RouteM = d,
                        LengthM = Math.Min(14, 2 * (BedHalfWidthM + DepthM / BankSlope) / Math.Max(0.3, across) + 2.5),
                    });
                    crossingT.Add(t);
                    crossingLimit.Add(terrain.PathHeight(d) - DepthM);
                }
                had = true;
                prevRight = right;
            }

            // The bed follows the land down and water never runs uphill: fit the
            // closest always-falling line to the ground, digging through humps and
            // banking up across dips, and pinned under every bridge.
            var want = new double[count];
            var weight = new double[count];
            for (int k = 0; k < count; k++)
            {
                double x, z;
                PointAt(k - ReachM, out x, out z);
                double pd, rm;
                double ground = terrain.DryHeight(x, z, out pd, out rm);
                if (terrain.Lake != null)
                {
                    var p = new TerrainPoint { Height = ground, PathDistance = pd, WaterDistance = 1e9 };
                    terrain.Lake.Apply(x, z, ref p);
                    ground = p.Height;
                }
                want[k] = ground - DepthM;
                weight[k] = 1;
            }
            for (int c = 0; c < crossingT.Count; c++)
            {
                int k = Math.Max(0, Math.Min(count - 1, (int)Math.Round(crossingT[c] + ReachM)));
                want[k] = crossingLimit[c];
                weight[k] = 500;
            }
            bed = Rising(want, weight);
            for (int c = 0; c < crossingT.Count; c++)
            {
                int kc = Math.Max(0, Math.Min(count - 1, (int)Math.Round(crossingT[c] + ReachM)));
                for (int k = Math.Min(count - 1, kc + 6); k >= 0; k--) bed[k] = Math.Min(bed[k], crossingLimit[c]);
            }
        }

        /// <summary>Closest never-falling sequence to the values given (weighted least squares).</summary>
        static double[] Rising(double[] values, double[] weights)
        {
            int n = values.Length;
            var mean = new double[n];
            var total = new double[n];
            var size = new int[n];
            int blocks = 0;
            for (int i = 0; i < n; i++)
            {
                mean[blocks] = values[i];
                total[blocks] = weights[i];
                size[blocks] = 1;
                blocks++;
                while (blocks > 1 && mean[blocks - 2] > mean[blocks - 1])
                {
                    double w = total[blocks - 2] + total[blocks - 1];
                    mean[blocks - 2] = (mean[blocks - 2] * total[blocks - 2] + mean[blocks - 1] * total[blocks - 1]) / w;
                    total[blocks - 2] = w;
                    size[blocks - 2] += size[blocks - 1];
                    blocks--;
                }
            }
            var result = new double[n];
            int at = 0;
            for (int b = 0; b < blocks; b++)
            {
                for (int k = 0; k < size[b]; k++) result[at++] = mean[b];
            }
            return result;
        }

        static double Meander(double t)
        {
            return 3.2 * Math.Sin(t / 17.0) + 1.4 * Math.Sin(t / 7.3);
        }

        /// <summary>Map position to stream coordinates: metres upstream of the anchor, and metres right of the stream centre.</summary>
        public void ToStream(double x, double z, out double t, out double off)
        {
            double dx = x - anchorX, dz = z - anchorZ;
            t = dx * upX + dz * upZ;
            off = dx * sideX + dz * sideZ - Meander(t);
        }

        /// <summary>Map position of the stream centre, t metres upstream of the anchor (negative is downstream).</summary>
        public void PointAt(double t, out double x, out double z)
        {
            double m = Meander(t);
            x = anchorX + upX * t + sideX * m;
            z = anchorZ + upZ * t + sideZ * m;
        }

        /// <summary>Height of the stream bed, t metres upstream of the anchor.</summary>
        public double BedAt(double t)
        {
            double f = Math.Max(0, Math.Min(bed.Length - 1.001, t + ReachM));
            int i = (int)f;
            return bed[i] + (bed[i + 1] - bed[i]) * (f - i);
        }

        /// <summary>Height of the water surface.</summary>
        public double SurfaceAt(double t)
        {
            return BedAt(t) + 0.28;
        }

        /// <summary>1 along the stream, fading to 0 at the two ends so the channel does not stop at a wall.</summary>
        public static double EndFade(double t)
        {
            return Math.Max(0, Math.Min(1, (ReachM - Math.Abs(t)) / 10.0));
        }

        public void Apply(double x, double z, ref TerrainPoint p)
        {
            double t, off;
            ToStream(x, z, out t, out off);
            if (Math.Abs(t) > ReachM) return;
            off = Math.Abs(off);
            if (off > 30) return;
            double ends = EndFade(t);
            p.WaterDistance = Math.Min(p.WaterDistance, off);
            p.StreamDistance = Math.Min(p.StreamDistance, off);
            double bedHere = BedAt(t);
            double channel = bedHere + Math.Max(0, off - BedHalfWidthM) * BankSlope;
            if (channel < p.Height)
            {
                p.Height = p.Height + (channel - p.Height) * ends;
                if (off < BedHalfWidthM + 0.4 && ends > 0.5) p.Wet = true;
                return;
            }
            // Across a dip the stream runs between low banks of its own.
            double bank = bedHere + Math.Min(0.55, Math.Max(0, off - BedHalfWidthM) * BankSlope);
            double hold = 1 - Math.Max(0, Math.Min(1, (off - 2.5) / 5.0));
            hold = hold * hold * (3 - 2 * hold) * ends;
            if (bank > p.Height) p.Height = p.Height + (bank - p.Height) * hold;
            if (off < BedHalfWidthM + 0.4 && ends > 0.5) p.Wet = true;
        }
    }
}
