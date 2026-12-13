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
            double share = (double)bpm / maxBpm;
            if (share < 0.5) return 0;
            if (share < 0.6) return 1;
            if (share < 0.7) return 2;
            if (share < 0.8) return 3;
            if (share < 0.9) return 4;
            return 5;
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
