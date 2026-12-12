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

        public static PaceCue CueFor(RouteProfile route, double distanceM, double speedKmh)
        {
            int index = route.SegmentIndexAt(distanceM);
            RouteSegment seg = route.Segments[index];
            var cue = new PaceCue { TargetSpeedKmh = seg.SuggestedSpeedKmh, SegmentName = seg.Name };

            if (speedKmh < 0.1)
            {
                cue.Kind = PaceCueKind.StartBelt;
                return cue;
            }

            if (index + 1 < route.Segments.Count)
            {
                RouteSegment next = route.Segments[index + 1];
                double toNext = seg.EndM - distanceM;
                if (toNext <= HeadsUpM && Math.Abs(next.SuggestedSpeedKmh - seg.SuggestedSpeedKmh) >= ToleranceKmh)
                {
                    cue.Kind = PaceCueKind.Upcoming;
                    cue.TargetSpeedKmh = next.SuggestedSpeedKmh;
                    cue.InMetres = toNext;
                    cue.SegmentName = next.Name;
                    return cue;
                }
            }

            double diff = speedKmh - seg.SuggestedSpeedKmh;
            cue.Kind = diff < -ToleranceKmh ? PaceCueKind.SpeedUp : diff > ToleranceKmh ? PaceCueKind.SlowDown : PaceCueKind.OnPace;
            return cue;
        }
    }
}
