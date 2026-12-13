using System;
using Treadmill.Core.Routes;

namespace Treadmill.Core.Workout
{
    /// <summary>
    /// Pace levels 1 to 9. A level sets the speed range of each effort band;
    /// one level up moves every band 0.5 mph faster. Level 3 puts Brisk, the
    /// flat-ground band, at 2.4 to 2.7 mph.
    /// </summary>
    public static class PaceLevels
    {
        public const int Min = 1;
        public const int Max = 9;
        public const int Default = 3;

        public static readonly string[] BandNames = { "Stroll", "Steady", "Brisk", "Push" };

        const double MphPerLevel = 0.5;
        const double BandWidthMph = 0.3;
        const double BandSpacingMph = 0.4;

        public static int Clamp(int level)
        {
            return Math.Max(Min, Math.Min(Max, level));
        }

        public static string Name(PaceBand band)
        {
            return BandNames[(int)band];
        }

        /// <summary>Lower edge of a band, mph.</summary>
        public static double MinMph(int level, PaceBand band)
        {
            double brisk = 0.9 + MphPerLevel * Clamp(level);
            return Math.Round(brisk + BandSpacingMph * ((int)band - (int)PaceBand.Brisk), 1);
        }

        public static double MinKmh(int level, PaceBand band)
        {
            return MinMph(level, band) * Units.KmPerMile;
        }

        public static double MaxKmh(int level, PaceBand band)
        {
            return (MinMph(level, band) + BandWidthMph) * Units.KmPerMile;
        }

        /// <summary>For display, such as "2.4–2.7 mph".</summary>
        public static string RangeText(int level, PaceBand band, bool imperial)
        {
            return Units.Speed(MinKmh(level, band), imperial) + "–" + Units.Speed(MaxKmh(level, band), imperial)
                + " " + Units.SpeedUnit(imperial);
        }
    }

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

        /// <summary>The band to be in (for Upcoming: the band that is coming).</summary>
        public PaceBand Band;

        /// <summary>The band's speed range, km/h.</summary>
        public double MinKmh;
        public double MaxKmh;

        /// <summary>The band of the stretch you are on right now, even while a heads-up shows the next one.</summary>
        public PaceBand CurrentBand;
        public double CurrentMinKmh;
        public double CurrentMaxKmh;

        /// <summary>For Upcoming: metres until the change.</summary>
        public double InMetres;

        public string SegmentName;
    }

    /// <summary>
    /// Speed is the user's job (the XT385 ignores Set Target Speed), so the app
    /// cues it: which band suits this stretch, and a heads-up before it changes.
    /// </summary>
    public static class PaceCoach
    {
        /// <summary>Slack either side of a band, to absorb the treadmill's rounding.</summary>
        public const double ToleranceKmh = 0.1;
        public const double HeadsUpM = 60;

        public static PaceCue CueFor(RouteProfile route, double distanceM, double speedKmh, int level)
        {
            int index = route.SegmentIndexAt(distanceM);
            RouteSegment seg = route.Segments[index];
            var cue = new PaceCue
            {
                Band = seg.Band,
                MinKmh = PaceLevels.MinKmh(level, seg.Band),
                MaxKmh = PaceLevels.MaxKmh(level, seg.Band),
                SegmentName = seg.Name,
            };
            cue.CurrentBand = cue.Band;
            cue.CurrentMinKmh = cue.MinKmh;
            cue.CurrentMaxKmh = cue.MaxKmh;

            if (speedKmh < 0.1)
            {
                cue.Kind = PaceCueKind.StartBelt;
                return cue;
            }

            if (index + 1 < route.Segments.Count)
            {
                RouteSegment next = route.Segments[index + 1];
                double toNext = seg.EndM - distanceM;
                if (toNext <= HeadsUpM && next.Band != seg.Band)
                {
                    cue.Kind = PaceCueKind.Upcoming;
                    cue.Band = next.Band;
                    cue.MinKmh = PaceLevels.MinKmh(level, next.Band);
                    cue.MaxKmh = PaceLevels.MaxKmh(level, next.Band);
                    cue.InMetres = toNext;
                    cue.SegmentName = next.Name;
                    return cue;
                }
            }

            cue.Kind = speedKmh < cue.MinKmh - ToleranceKmh ? PaceCueKind.SpeedUp
                : speedKmh > cue.MaxKmh + ToleranceKmh ? PaceCueKind.SlowDown
                : PaceCueKind.OnPace;
            return cue;
        }
    }
}
