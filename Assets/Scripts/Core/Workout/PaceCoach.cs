using System;
using Treadmill.Core.Routes;

namespace Treadmill.Core.Workout
{
    public enum PaceCueKind
    {
        StartBelt,
        OnPace,
        SpeedUp,
        SlowDown,
        Upcoming,
    }

    public struct PaceCue
    {
        public PaceCueKind Kind;

        /// <summary>The speed to aim for, km/h.</summary>
        public double TargetSpeedKmh;

        /// <summary>For Upcoming: metres until the change, and what is coming.</summary>
        public double InMetres;

        public string SegmentName;
    }

    /// <summary>
    /// Speed is the user's job (the XT385 ignores Set Target Speed), so the app
    /// cues it: what pace suits this stretch, and a heads-up before it changes.
    /// </summary>
    public static class PaceCoach
    {
        public const double ToleranceKmh = 0.35;
        public const double HeadsUpM = 60;

        /// <param name="paceScale">The user's flat walking pace divided by <see cref="RouteLibrary.ReferenceFlatSpeedKmh"/>.</param>
        public static PaceCue CueFor(RouteProfile route, double distanceM, double speedKmh, double paceScale = 1.0)
        {
            int index = route.SegmentIndexAt(distanceM);
            RouteSegment seg = route.Segments[index];
            double target = seg.SuggestedSpeedKmh * paceScale;
            var cue = new PaceCue { TargetSpeedKmh = target, SegmentName = seg.Name };

            if (speedKmh < 0.1)
            {
                cue.Kind = PaceCueKind.StartBelt;
                return cue;
            }

            if (index + 1 < route.Segments.Count)
            {
                RouteSegment next = route.Segments[index + 1];
                double toNext = seg.EndM - distanceM;
                double nextTarget = next.SuggestedSpeedKmh * paceScale;
                if (toNext <= HeadsUpM && Math.Abs(nextTarget - target) >= ToleranceKmh * 0.8)
                {
                    cue.Kind = PaceCueKind.Upcoming;
                    cue.TargetSpeedKmh = nextTarget;
                    cue.InMetres = toNext;
                    cue.SegmentName = next.Name;
                    return cue;
                }
            }

            double diff = speedKmh - target;
            cue.Kind = diff < -ToleranceKmh ? PaceCueKind.SpeedUp : diff > ToleranceKmh ? PaceCueKind.SlowDown : PaceCueKind.OnPace;
            return cue;
        }
    }
}
