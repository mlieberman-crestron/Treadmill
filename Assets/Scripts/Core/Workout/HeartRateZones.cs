using System;

namespace Treadmill.Core.Workout
{
    /// <summary>Five classic zones as a share of maximum heart rate.</summary>
    public static class HeartRateZones
    {
        public static readonly string[] Names = { "Rest", "Zone 1", "Zone 2", "Zone 3", "Zone 4", "Zone 5" };

        /// <summary>Returns 0 (below zone 1) to 5.</summary>
        public static int ZoneFor(int bpm, int maxBpm)
        {
            if (bpm <= 0 || maxBpm <= 0) return 0;
            return HeartZoneSet.FromMax(maxBpm).ZoneFor(bpm);
        }
    }

    /// <summary>
    /// Where each of the five zones starts, in beats per minute. Either worked out
    /// from a maximum heart rate (50, 60, 70, 80 and 90 %) or set by the hiker.
    /// </summary>
    public sealed class HeartZoneSet
    {
        public const int Count = 5;
        public const int LowestBpm = 40;
        public const int HighestBpm = 230;

        static readonly double[] Shares = { 0.5, 0.6, 0.7, 0.8, 0.9 };

        /// <summary>Lowest bpm of zones 1 to 5, strictly rising.</summary>
        public readonly int[] Starts;

        public HeartZoneSet(int[] starts)
        {
            if (!Valid(starts)) throw new ArgumentException("Zone starts must be 5 rising values between 40 and 230.");
            Starts = (int[])starts.Clone();
        }

        public static HeartZoneSet FromMax(int maxBpm)
        {
            var s = new int[Count];
            for (int i = 0; i < Count; i++) s[i] = (int)Math.Ceiling(maxBpm * Shares[i] - 1e-9);
            return new HeartZoneSet(s);
        }

        /// <summary>Returns 0 (below zone 1) to 5.</summary>
        public int ZoneFor(int bpm)
        {
            if (bpm <= 0) return 0;
            int zone = 0;
            for (int i = 0; i < Count; i++) if (bpm >= Starts[i]) zone = i + 1;
            return zone;
        }

        /// <summary>Lowest bpm of zone 1 to 5.</summary>
        public int StartOf(int zone)
        {
            return Starts[zone - 1];
        }

        /// <summary>"108-125" style range of a zone; zone 5 is open-ended.</summary>
        public string RangeText(int zone)
        {
            if (zone >= Count) return Starts[Count - 1] + "+";
            return Starts[zone - 1] + "–" + (Starts[zone] - 1);
        }

        public static bool Valid(int[] starts)
        {
            if (starts == null || starts.Length != Count) return false;
            if (starts[0] < LowestBpm || starts[Count - 1] > HighestBpm) return false;
            for (int i = 1; i < Count; i++) if (starts[i] <= starts[i - 1]) return false;
            return true;
        }

        /// <summary>Moves one zone's start, kept between its neighbours so the zones stay in order.</summary>
        public static int[] Adjust(int[] starts, int zone, int delta)
        {
            var s = (int[])starts.Clone();
            int i = zone - 1;
            int lo = i == 0 ? LowestBpm : s[i - 1] + 1;
            int hi = i == Count - 1 ? HighestBpm : s[i + 1] - 1;
            s[i] = Math.Max(lo, Math.Min(hi, s[i] + delta));
            return s;
        }
    }

    public static class Units
    {
        public const double KmPerMile = 1.609344;
        public const double FeetPerMetre = 3.28084;

        public static string Speed(double kmh, bool imperial)
        {
            return (imperial ? kmh / KmPerMile : kmh).ToString("0.0");
        }

        public static string SpeedUnit(bool imperial)
        {
            return imperial ? "mph" : "km/h";
        }

        public static string Distance(double metres, bool imperial)
        {
            return (imperial ? metres / 1000.0 / KmPerMile : metres / 1000.0).ToString("0.00");
        }

        public static string DistanceUnit(bool imperial)
        {
            return imperial ? "mi" : "km";
        }

        public static string Height(double metres, bool imperial)
        {
            return Math.Round(imperial ? metres * FeetPerMetre : metres).ToString("0");
        }

        public static string HeightUnit(bool imperial)
        {
            return imperial ? "ft" : "m";
        }

        public static string ShortDistance(double metres, bool imperial)
        {
            if (imperial) return (Math.Round(metres * FeetPerMetre / 10.0) * 10).ToString("0") + " ft";
            return (Math.Round(metres / 5.0) * 5).ToString("0") + " m";
        }

        /// <summary>Pace as minutes:seconds per mile or per kilometre, from minutes per kilometre.</summary>
        public static string Pace(double minPerKm, bool imperial)
        {
            if (minPerKm <= 0) return "--";
            double minutes = imperial ? minPerKm * KmPerMile : minPerKm;
            int total = (int)Math.Round(minutes * 60);
            return (total / 60) + ":" + (total % 60).ToString("00") + (imperial ? " /mi" : " /km");
        }

        public static string Time(double seconds)
        {
            int s = (int)seconds;
            int h = s / 3600;
            int m = (s % 3600) / 60;
            return h > 0 ? h + ":" + m.ToString("00") + ":" + (s % 60).ToString("00") : m + ":" + (s % 60).ToString("00");
        }
    }
}
