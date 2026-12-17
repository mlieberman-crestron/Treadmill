using System;
using System.Collections.Generic;

namespace Treadmill.Core.Routes
{
    /// <summary>One stretch of trail walked at one pace.</summary>
    public sealed class PaceStretch
    {
        public double StartM, EndM;
        public PaceBand Band;

        /// <summary>What to call the stretch in a pace cue: the trail segment's name, or the interval's.</summary>
        public string Name;

        /// <summary>Part of a downhill interval set: a push or the recovery after it.</summary>
        public bool Interval;

        /// <summary>The easy half of an interval.</summary>
        public bool Recovery;

        /// <summary>Which push of its downhill this is (1-based) and how many that downhill has. Zero outside intervals.</summary>
        public int Number, Count;

        public double LengthM { get { return EndM - StartM; } }
    }

    /// <summary>
    /// The pace to walk at along a route. Mostly this is the pace of each named
    /// segment. Downhills are different: a treadmill deck cannot tilt down, so a
    /// descent is walked on the flat and would be the dullest part of the hike.
    /// Each long descent becomes interval training instead: push the pace for a
    /// stretch, as you would stride out downhill, then ease off and recover, and again.
    /// </summary>
    public sealed class PacePlan
    {
        /// <summary>Ground counts as downhill when it averages this grade or steeper over 50 m.</summary>
        public const double DownhillGradePercent = -3.0;
        const double GradeWindowM = 50;
        const double JoinGapM = 60;
        const double MinDownhillM = 120;

        /// <summary>One push and its recovery: about a minute and a half of pushing, a minute of recovering.</summary>
        const double CycleM = 200;
        const double PushShare = 0.6;

        /// <summary>The end of the route is a cool-down: no pushes in the last stretch.</summary>
        const double CoolDownM = 150;
        const double TooShortM = 40;

        /// <summary>The longest heads-up before a change of pace.</summary>
        public const double HeadsUpM = 90;

        public const PaceBand PushBand = PaceBand.Push;
        public const PaceBand RecoveryBand = PaceBand.Steady;

        public IList<PaceStretch> Stretches { get; private set; }

        /// <summary>How many downhill pushes the route has.</summary>
        public int PushCount { get; private set; }

        public PaceStretch At(double distanceM)
        {
            return Stretches[IndexAt(distanceM)];
        }

        public int IndexAt(double distanceM)
        {
            for (int i = 0; i < Stretches.Count; i++)
            {
                if (distanceM < Stretches[i].EndM) return i;
            }
            return Stretches.Count - 1;
        }

        /// <summary>
        /// How far ahead of the end of stretch <paramref name="index"/> the next pace is announced:
        /// the usual heads-up, but never more than half the stretch, so a short recovery is not all warning.
        /// </summary>
        public double HeadsUpBeforeEndOf(int index)
        {
            return Math.Min(HeadsUpM, Stretches[index].LengthM * 0.5);
        }

        public PacePlan(RouteProfile route)
        {
            var zones = Downhills(route);
            var list = new List<PaceStretch>();
            double at = 0;
            foreach (double[] zone in zones)
            {
                AddSegments(list, route, at, zone[0]);
                AddIntervals(list, zone[0], zone[1]);
                at = zone[1];
            }
            AddSegments(list, route, at, route.LengthM);
            Tidy(list);
            Stretches = list;
        }

        static List<double[]> Downhills(RouteProfile route)
        {
            const double Step = 5;
            int n = (int)Math.Floor(route.LengthM / Step);
            int half = (int)(GradeWindowM / Step / 2);
            var zones = new List<double[]>();
            double start = -1;
            for (int i = 0; i <= n; i++)
            {
                bool down = false;
                if (i < n)
                {
                    double sum = 0;
                    int count = 0;
                    for (int j = i - half; j <= i + half; j++)
                    {
                        if (j < 0 || j >= n) continue;
                        sum += route.GradePercentAt((j + 0.5) * Step);
                        count++;
                    }
                    down = sum / count <= DownhillGradePercent;
                }
                if (down && start < 0) start = i * Step;
                if (!down && start >= 0)
                {
                    double end = i * Step;
                    if (zones.Count > 0 && start - zones[zones.Count - 1][1] <= JoinGapM) zones[zones.Count - 1][1] = end;
                    else zones.Add(new[] { start, end });
                    start = -1;
                }
            }
            double last = route.LengthM - CoolDownM;
            for (int z = zones.Count - 1; z >= 0; z--)
            {
                zones[z][1] = Math.Min(zones[z][1], last);
                if (zones[z][1] - zones[z][0] < MinDownhillM) zones.RemoveAt(z);
            }
            return zones;
        }

        void AddIntervals(List<PaceStretch> list, double from, double to)
        {
            int cycles = Math.Max(1, (int)Math.Round((to - from) / CycleM));
            double cycle = (to - from) / cycles;
            for (int c = 0; c < cycles; c++)
            {
                double a = from + c * cycle, mid = a + Math.Round(cycle * PushShare / 5) * 5, b = c == cycles - 1 ? to : a + cycle;
                list.Add(new PaceStretch
                {
                    StartM = a, EndM = mid, Band = PushBand, Interval = true, Number = c + 1, Count = cycles,
                    Name = cycles > 1 ? "Downhill push " + (c + 1) + " of " + cycles : "Downhill push",
                });
                list.Add(new PaceStretch
                {
                    StartM = mid, EndM = b, Band = RecoveryBand, Interval = true, Recovery = true, Number = c + 1, Count = cycles,
                    Name = "Recovery",
                });
                PushCount++;
            }
        }

        static void AddSegments(List<PaceStretch> list, RouteProfile route, double from, double to)
        {
            if (to - from < 1e-6) return;
            foreach (RouteSegment s in route.Segments)
            {
                double a = Math.Max(from, s.StartM), b = Math.Min(to, s.EndM);
                if (b - a < 1e-6) continue;
                list.Add(new PaceStretch { StartM = a, EndM = b, Band = s.Band, Name = s.Name });
            }
        }

        /// <summary>
        /// A sliver of a segment left between a downhill and the next segment would flash a pace
        /// for a few seconds: give it to the ordinary stretch beside it.
        /// </summary>
        static void Tidy(List<PaceStretch> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                PaceStretch s = list[i];
                if (s.Interval || s.LengthM >= TooShortM || list.Count == 1) continue;
                if (i + 1 < list.Count && !list[i + 1].Interval)
                {
                    list[i + 1].StartM = s.StartM;
                    list.RemoveAt(i);
                }
                else if (i > 0 && !list[i - 1].Interval)
                {
                    list[i - 1].EndM = s.EndM;
                    list.RemoveAt(i);
                }
                else if (i > 0)
                {
                    // Shut in between a recovery and the end of the route, or two downhills: keep recovering.
                    list[i - 1].EndM = s.EndM;
                    list.RemoveAt(i);
                }
            }
        }
    }
}
