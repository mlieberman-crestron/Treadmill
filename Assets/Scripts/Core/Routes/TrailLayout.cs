using System;
using System.Collections.Generic;

namespace Treadmill.Core.Routes
{
    /// <summary>
    /// The trail seen from above: where the path runs on the map for every metre
    /// of the route. Gentle stretches wind in wide S-bends. Steep stretches climb
    /// in switchbacks: long legs across the hillside joined by tight hairpins.
    ///
    /// The mountain rises to the north (+z) and the path never heads south, so it
    /// cannot cross itself. On a switchback leg the path makes exactly the route's
    /// grade against a hillside of slope <see cref="HillSlopeAt"/>.
    /// </summary>
    public sealed class TrailLayout
    {
        public const double LeadInM = 80;
        public const double RunOutM = 140;

        /// <summary>A real trail that ends at the water needs only a short run past its end.</summary>
        public const double MapRunOutM = 45;
        public const double StepM = 1.0;

        /// <summary>Segments at least this steep are climbed in switchbacks.</summary>
        public const double SwitchbackGradePercent = 8.5;

        /// <summary>Path length of one hairpin, from leg to leg.</summary>
        public const double TurnLengthM = 14;

        const double TargetLegM = 85;
        const double ZoneBlendM = 18;

        /// <summary>A run of steep segments climbed in switchbacks.</summary>
        public sealed class Zone
        {
            public double StartM, EndM;

            /// <summary>Distance of the middle of each hairpin.</summary>
            public double[] Turns;

            /// <summary>+1 if the first leg heads east, -1 if west.</summary>
            public int FirstSide;
        }

        readonly RouteProfile route;
        readonly double[] xs, zs, headings;
        readonly List<Zone> zones = new List<Zone>();

        public RouteProfile Route { get { return route; } }
        public IList<Zone> Zones { get { return zones; } }
        public double MinDistance { get { return -LeadInM; } }
        public double MaxDistance { get { return route.LengthM + RunOut; } }

        /// <summary>How far the land carries on past the end of the route.</summary>
        public double RunOut { get { return route.Map != null ? MapRunOutM : RunOutM; } }

        /// <summary>True where the path follows a real trail's line instead of an invented one.</summary>
        public bool FromMap { get { return route.Map != null; } }
        public int SampleCount { get { return xs.Length; } }

        public TrailLayout(RouteProfile route)
        {
            this.route = route;
            if (route.Map == null) FindZones();

            int n = (int)Math.Ceiling((LeadInM + route.LengthM + RunOut) / StepM) + 2;
            xs = new double[n];
            zs = new double[n];
            headings = new double[n];
            if (route.Map != null)
            {
                FollowMap(n);
                return;
            }
            double x = 0, z = 0;
            for (int i = 0; i < n; i++)
            {
                double d = -LeadInM + i * StepM;
                double h = ComputeHeading(d);
                headings[i] = h;
                xs[i] = x;
                zs[i] = z;
                // Step with the heading at the middle of the step, which keeps tight turns round.
                double hm = ComputeHeading(d + StepM * 0.5);
                x += Math.Sin(hm) * StepM;
                z += Math.Cos(hm) * StepM;
            }
        }

        /// <summary>Lays the path along the real trail's line, running straight on before the start and past the end.</summary>
        void FollowMap(int n)
        {
            RouteMap map = route.Map;
            int last = map.X.Length - 1;
            double length = last * map.StepM;
            // The curve through the map's samples, measured finely, so that a metre walked
            // is a metre along it even round the tight bends.
            const int Fine = 20;
            int count = last * Fine + 1;
            var fx = new double[count];
            var fz = new double[count];
            var arc = new double[count];
            for (int j = 0; j < count; j++)
            {
                int k = Math.Min(last - 1, j / Fine);
                double t = (j - k * Fine) / (double)Fine;
                fx[j] = Spline(map.X, k, t);
                fz[j] = Spline(map.Z, k, t);
                if (j > 0) arc[j] = arc[j - 1] + Math.Sqrt((fx[j] - fx[j - 1]) * (fx[j] - fx[j - 1]) + (fz[j] - fz[j - 1]) * (fz[j] - fz[j - 1]));
            }
            double stretch = arc[count - 1] / length;
            int at = 0;
            for (int i = 0; i < n; i++)
            {
                double d = -LeadInM + i * StepM;
                double x, z;
                if (d <= 0)
                {
                    double tx = fx[Fine] - fx[0], tz = fz[Fine] - fz[0];
                    double tl = Math.Sqrt(tx * tx + tz * tz);
                    x = fx[0] + tx / tl * d;
                    z = fz[0] + tz / tl * d;
                }
                else if (d >= length)
                {
                    double tx = fx[count - 1] - fx[count - 1 - Fine], tz = fz[count - 1] - fz[count - 1 - Fine];
                    double tl = Math.Sqrt(tx * tx + tz * tz);
                    x = fx[count - 1] + tx / tl * (d - length);
                    z = fz[count - 1] + tz / tl * (d - length);
                }
                else
                {
                    double want = d * stretch;
                    while (at < count - 2 && arc[at + 1] < want) at++;
                    double t = (want - arc[at]) / Math.Max(1e-9, arc[at + 1] - arc[at]);
                    x = fx[at] + (fx[at + 1] - fx[at]) * t;
                    z = fz[at] + (fz[at + 1] - fz[at]) * t;
                }
                xs[i] = x;
                zs[i] = z;
            }
            // Headings from the line itself, kept continuous so they can be blended between samples.
            double prev = 0;
            for (int i = 0; i < n; i++)
            {
                int a = Math.Max(0, i - 2), b = Math.Min(n - 1, i + 2);
                double h = Math.Atan2(xs[b] - xs[a], zs[b] - zs[a]);
                if (i > 0)
                {
                    while (h - prev > Math.PI) h -= 2 * Math.PI;
                    while (h - prev < -Math.PI) h += 2 * Math.PI;
                }
                headings[i] = h;
                prev = h;
            }
        }

        /// <summary>A smooth curve through evenly spaced values (Catmull-Rom), between value k and k + 1.</summary>
        static double Spline(float[] v, int k, double t)
        {
            double p0 = v[Math.Max(0, k - 1)], p1 = v[k], p2 = v[k + 1], p3 = v[Math.Min(v.Length - 1, k + 2)];
            return 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t);
        }

        public double DistanceOfSample(int i)
        {
            return -LeadInM + i * StepM;
        }

        void FindZones()
        {
            var segs = route.Segments;
            int i = 0;
            int zoneIndex = 0;
            while (i < segs.Count)
            {
                if (segs[i].GradePercent < SwitchbackGradePercent)
                {
                    i++;
                    continue;
                }
                int j = i;
                while (j + 1 < segs.Count && segs[j + 1].GradePercent >= SwitchbackGradePercent) j++;
                var zone = new Zone { StartM = segs[i].StartM, EndM = segs[j].EndM };
                double length = zone.EndM - zone.StartM;
                int legs = Math.Max(2, (int)Math.Round(length / TargetLegM));
                // Legs of uneven length look less like a staircase drawn with a ruler.
                var weights = new double[legs];
                double total = 0;
                for (int k = 0; k < legs; k++)
                {
                    weights[k] = 1.0 + 0.22 * Math.Sin(k * 2.4 + zoneIndex * 1.7 + 0.6);
                    total += weights[k];
                }
                zone.Turns = new double[legs - 1];
                double at = zone.StartM;
                for (int k = 0; k < legs - 1; k++)
                {
                    at += length * weights[k] / total;
                    zone.Turns[k] = at;
                }
                // Leave the bend before the zone the way it was already curving.
                zone.FirstSide = BaseHeading(zone.StartM) >= 0 ? 1 : -1;
                zones.Add(zone);
                zoneIndex++;
                i = j + 1;
            }
        }

        static double BaseHeading(double d)
        {
            // Wide S-bends. The heading stays within about 75 degrees of north.
            return 0.85 * Math.Sin(d / 190.0) + 0.45 * Math.Sin(d / 83.0 + 1.3);
        }

        /// <summary>Steepness of the hillside the switchbacks climb (rise over run) where the path has this grade.</summary>
        public static double HillSlopeFor(double gradePercent)
        {
            double g = Math.Max(0, gradePercent) / 100.0;
            return Math.Max(0.22, Math.Min(0.5, g / 0.2));
        }

        public double HillSlopeAt(double d)
        {
            return HillSlopeFor(route.GradePercentAt(d));
        }

        double LegHeading(Zone zone, double d)
        {
            double g = Math.Max(0.02, route.GradePercentAt(Math.Max(0, Math.Min(route.LengthM - 1, d))) / 100.0);
            double s = HillSlopeFor(g * 100.0);
            // A leg crosses the slope at the angle that gives the route's grade.
            double climb = Math.Asin(Math.Min(0.5, g / s));
            double across = Math.PI / 2 - climb;

            // Side flips at every hairpin, easing through north (straight uphill) in the middle.
            double side = zone.FirstSide;
            for (int k = 0; k < zone.Turns.Length; k++)
            {
                double t = (d - (zone.Turns[k] - TurnLengthM / 2)) / TurnLengthM;
                if (t <= 0) break;
                if (t >= 1)
                {
                    side = -side;
                    continue;
                }
                side *= Math.Cos(Math.PI * t);
                break;
            }
            return side * across;
        }

        /// <summary>0 outside the switchbacks, 1 inside, easing over a few metres at each end.</summary>
        public double ZoneWeightAt(double d, out Zone zone)
        {
            zone = null;
            for (int k = 0; k < zones.Count; k++)
            {
                Zone z = zones[k];
                if (d < z.StartM - ZoneBlendM || d > z.EndM + ZoneBlendM) continue;
                zone = z;
                double a = Smooth((d - (z.StartM - ZoneBlendM)) / (2 * ZoneBlendM));
                double b = Smooth(((z.EndM + ZoneBlendM) - d) / (2 * ZoneBlendM));
                return Math.Min(a, b);
            }
            return 0;
        }

        public bool InSwitchbacks(double d)
        {
            Zone z;
            return ZoneWeightAt(d, out z) > 0.5;
        }

        double ComputeHeading(double d)
        {
            Zone zone;
            double w = ZoneWeightAt(d, out zone);
            double h = BaseHeading(d);
            if (w <= 0) return h;
            return h * (1 - w) + LegHeading(zone, d) * w;
        }

        static double Smooth(double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return t * t * (3 - 2 * t);
        }

        void Locate(double d, out int i, out double t)
        {
            double f = Math.Max(0, Math.Min(xs.Length - 1.001, (d + LeadInM) / StepM));
            i = (int)f;
            t = f - i;
        }

        /// <summary>Map position of the path centre at a distance along the route.</summary>
        public void PointAt(double d, out double x, out double z)
        {
            int i;
            double t;
            Locate(d, out i, out t);
            x = xs[i] + (xs[i + 1] - xs[i]) * t;
            z = zs[i] + (zs[i + 1] - zs[i]) * t;
        }

        /// <summary>Compass heading in radians: 0 is north (+z), positive turns east (+x).</summary>
        public double HeadingAt(double d)
        {
            int i;
            double t;
            Locate(d, out i, out t);
            return headings[i] + (headings[i + 1] - headings[i]) * t;
        }

        /// <summary>Height of the path above the trailhead.</summary>
        public double ElevationAt(double d)
        {
            return route.ElevationGainAt(d);
        }

        public double SampleX(int i) { return xs[i]; }
        public double SampleZ(int i) { return zs[i]; }
        public double SampleHeading(int i) { return headings[i]; }
    }
}
