using System;
using System.Collections.Generic;
using System.Globalization;
using Treadmill.Core.Workout;

namespace Treadmill.Core.Profiles
{
    /// <summary>
    /// One person who hikes on this treadmill: their settings and their hike history.
    /// Plain public fields so Unity's JsonUtility can save it as is.
    /// </summary>
    [Serializable]
    public sealed class UserProfile
    {
        public const int MaxNameLength = 16;

        public string Id = "";
        public string Name = "";

        /// <summary>Index into the profile colour list, so each hiker has their own colour.</summary>
        public int Color;

        public bool Imperial = true;
        public int PaceLevel = PaceLevels.Default;

        /// <summary>Share of the trail grade the deck follows, 0.5 to 1.</summary>
        public double InclineStrength = 1.0;

        /// <summary>Highest incline the app asks for, 2 to 15 %.</summary>
        public double MaxInclinePercent = 12.0;

        public int MaxHeartRate = 180;
        public double WeightKg = WorkoutSession.DefaultWeightKg;

        /// <summary>True to use <see cref="ZoneStartBpm"/> instead of zones from the maximum heart rate.</summary>
        public bool CustomZones;

        /// <summary>The hiker's own start of zones 1 to 5, in bpm.</summary>
        public int[] ZoneStartBpm = new int[0];

        /// <summary>The zones in use: the hiker's own, or 50 to 90 % of their maximum.</summary>
        public HeartZoneSet Zones
        {
            get { return CustomZones && HeartZoneSet.Valid(ZoneStartBpm) ? new HeartZoneSet(ZoneStartBpm) : HeartZoneSet.FromMax(MaxHeartRate); }
        }

        /// <summary>Every saved hike, oldest first.</summary>
        public List<HikeRecord> Hikes = new List<HikeRecord>();

        /// <summary>Puts every setting back inside its allowed range (after loading a file, say).</summary>
        public void Sanitize()
        {
            Name = CleanName(Name, "Hiker");
            PaceLevel = PaceLevels.Clamp(PaceLevel);
            InclineStrength = Clamp(Math.Round(InclineStrength, 1), 0.5, 1.0);
            MaxInclinePercent = Clamp(Math.Round(MaxInclinePercent), 2, 15);
            MaxHeartRate = (int)Clamp(MaxHeartRate, 120, 220);
            WeightKg = Clamp(WeightKg, 35, 180);
            if (!HeartZoneSet.Valid(ZoneStartBpm))
            {
                ZoneStartBpm = HeartZoneSet.FromMax(MaxHeartRate).Starts;
                CustomZones = false;
            }
            if (Hikes == null) Hikes = new List<HikeRecord>();
            Hikes.RemoveAll(h => h == null);
        }

        /// <summary>Trims a typed name and keeps it short enough for the menu; empty falls back.</summary>
        public static string CleanName(string name, string fallback)
        {
            string n = (name ?? "").Trim();
            if (n.Length > MaxNameLength) n = n.Substring(0, MaxNameLength).TrimEnd();
            return n.Length > 0 ? n : fallback;
        }

        static double Clamp(double v, double lo, double hi)
        {
            if (double.IsNaN(v)) return lo;
            return Math.Max(lo, Math.Min(hi, v));
        }
    }

    /// <summary>The numbers kept from one hike.</summary>
    [Serializable]
    public sealed class HikeRecord
    {
        /// <summary>When the hike started, ISO 8601 in UTC.</summary>
        public string StartedUtc = "";

        /// <summary>The hiker's own calendar day (yyyy-MM-dd), for weeks and streaks.</summary>
        public string LocalDay = "";

        public string RouteId = "";
        public string RouteName = "";
        public bool Finished;

        /// <summary>Share of the route walked, 0 to 1.</summary>
        public double Progress;

        public double DistanceM;
        public double TotalTimeS;
        public double MovingTimeS;
        public double ClimbedM;
        public double EnergyKcal;
        public double AverageSpeedKmh;
        public double MaxSpeedKmh;
        public double MaxInclinePercent;
        public double AverageInclinePercent;

        public int PaceLevel;
        public double InclineStrength;

        /// <summary>0 when no heart rate was recorded.</summary>
        public int AverageHeartRate;
        public int MaxHeartRate;

        /// <summary>Seconds below zone 1 (index 0) and in zones 1 to 5.</summary>
        public double[] ZoneSeconds = new double[6];

        /// <summary>Seconds per trace sample; 0 for hikes saved before traces existed.</summary>
        public double TraceStepS;
        public float[] TraceSpeedKmh = new float[0];
        public float[] TraceHeartRate = new float[0];
        public float[] TraceClimbedM = new float[0];

        public bool HasTrace { get { return TraceStepS > 0 && TraceSpeedKmh != null && TraceSpeedKmh.Length > 1; } }

        /// <summary>A hike shorter than this is not worth keeping (a test start, a mis-tap).</summary>
        public const double MinMovingSeconds = 60;

        public static bool WorthKeeping(WorkoutSession s)
        {
            return s != null && (s.MovingTimeS >= MinMovingSeconds || s.Finished);
        }

        /// <param name="startedLocal">Local time the hike started.</param>
        public static HikeRecord From(WorkoutSession s, DateTime startedLocal, int paceLevel, double inclineStrength)
        {
            s.FlushTrace();
            var r = new HikeRecord
            {
                StartedUtc = startedLocal.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture),
                LocalDay = startedLocal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                RouteId = s.Route.Id ?? "",
                RouteName = s.Route.Name ?? "",
                Finished = s.Finished,
                Progress = s.Progress,
                DistanceM = s.DistanceM,
                TotalTimeS = s.TotalTimeS,
                MovingTimeS = s.MovingTimeS,
                ClimbedM = s.ClimbedM,
                EnergyKcal = s.EnergyKcal,
                AverageSpeedKmh = s.AverageSpeedKmh,
                MaxSpeedKmh = s.MaxSpeedKmh,
                MaxInclinePercent = s.MaxInclinePercent,
                AverageInclinePercent = s.AverageInclinePercent,
                PaceLevel = paceLevel,
                InclineStrength = inclineStrength,
                AverageHeartRate = s.HasHeartRate ? s.AverageHeartRate : 0,
                MaxHeartRate = s.HasHeartRate ? s.MaxHeartRate : 0,
                ZoneSeconds = (double[])s.ZoneSeconds.Clone(),
                TraceStepS = s.TraceStepS,
                TraceSpeedKmh = s.TraceSpeedKmh.ToArray(),
                TraceHeartRate = s.TraceHeartRate.ToArray(),
                TraceClimbedM = s.TraceClimbedM.ToArray(),
            };
            return r;
        }

        /// <summary>The local day as a date, or null if it cannot be read.</summary>
        public DateTime? Day
        {
            get
            {
                DateTime d;
                return DateTime.TryParseExact(LocalDay, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : (DateTime?)null;
            }
        }
    }

    /// <summary>Everyone who uses the app, and who is hiking now. This is what is saved to disk.</summary>
    [Serializable]
    public sealed class ProfileBook
    {
        public const int MaxProfiles = 5;
        public const int ColorCount = 5;

        public int Version = 1;
        public string ActiveId = "";
        public List<UserProfile> Profiles = new List<UserProfile>();

        public UserProfile Active
        {
            get
            {
                UserProfile p = ById(ActiveId);
                return p ?? (Profiles.Count > 0 ? Profiles[0] : null);
            }
        }

        public UserProfile ById(string id)
        {
            foreach (UserProfile p in Profiles) if (p.Id == id) return p;
            return null;
        }

        public bool CanAdd { get { return Profiles.Count < MaxProfiles; } }

        /// <summary>Adds a hiker with default settings and their own colour. Returns null when full.</summary>
        public UserProfile Add(string name)
        {
            if (!CanAdd) return null;
            int n = 1;
            while (ById("u" + n) != null) n++;
            var used = new HashSet<int>();
            foreach (UserProfile p in Profiles) used.Add(p.Color);
            int color = 0;
            while (used.Contains(color) && color < ColorCount - 1) color++;
            var profile = new UserProfile { Id = "u" + n, Name = UserProfile.CleanName(name, "Hiker " + n), Color = color };
            Profiles.Add(profile);
            if (Active == null || ById(ActiveId) == null) ActiveId = profile.Id;
            return profile;
        }

        public bool Select(string id)
        {
            if (ById(id) == null) return false;
            ActiveId = id;
            return true;
        }

        /// <summary>Repairs a loaded book: at least one hiker, unique ids, a valid active hiker.</summary>
        public void Sanitize(string firstName)
        {
            if (Profiles == null) Profiles = new List<UserProfile>();
            Profiles.RemoveAll(p => p == null);
            var ids = new HashSet<string>();
            foreach (UserProfile p in Profiles)
            {
                p.Sanitize();
                p.Color = ((p.Color % ColorCount) + ColorCount) % ColorCount;
                if (string.IsNullOrEmpty(p.Id) || ids.Contains(p.Id))
                {
                    int n = 1;
                    while (ids.Contains("u" + n) || ById("u" + n) != null) n++;
                    p.Id = "u" + n;
                }
                ids.Add(p.Id);
            }
            if (Profiles.Count == 0) Add(firstName);
            if (ById(ActiveId) == null) ActiveId = Profiles[0].Id;
        }

        /// <summary>A fresh book with the given hikers, the first one active.</summary>
        public static ProfileBook Create(params string[] names)
        {
            var book = new ProfileBook();
            foreach (string n in names) book.Add(n);
            if (book.Profiles.Count == 0) book.Add("Hiker 1");
            book.ActiveId = book.Profiles[0].Id;
            return book;
        }
    }
}
