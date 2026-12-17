using System;
using System.Collections.Generic;

namespace Treadmill.Core.Routes
{
    /// <summary>How hard a stretch should feel. The speeds behind each band come from the user's pace level.</summary>
    public enum PaceBand
    {
        Stroll,
        Steady,
        Brisk,
        Push,
    }

    /// <summary>What kind of country a route runs through: it decides the plants, the animals, the sky and the sounds.</summary>
    public enum RouteTheme
    {
        /// <summary>Forest climbing to a snowy summit.</summary>
        Alpine,

        /// <summary>Sea cliffs, jungle and a beach.</summary>
        TropicalCoast,
    }

    /// <summary>
    /// A real trail's shape, taken from map data: where the path runs, and how
    /// the land rises and falls to each side of it.
    /// </summary>
    public sealed class RouteMap
    {
        /// <summary>Distance along the path between samples.</summary>
        public double StepM;

        /// <summary>Metres east and north of the start, one per sample.</summary>
        public float[] X, Z;

        /// <summary>Metres right of the path (negative is left) at which the land's height is known.</summary>
        public float[] CrossOffsetsM;

        /// <summary>Height of the land relative to the path: CrossOffsetsM.Length values per sample.</summary>
        public short[] CrossM;

        /// <summary>Compass bearing out to sea in degrees, or NaN if the route is not on a coast.</summary>
        public double OceanBearingDeg = double.NaN;

        /// <summary>The path is a wooden boardwalk up to this distance (0 for none).</summary>
        public double BoardwalkEndM;

        public bool HasOcean { get { return !double.IsNaN(OceanBearingDeg); } }
    }

    /// <summary>One named stretch of trail with a steady grade and the effort it calls for.</summary>
    public sealed class RouteSegment
    {
        public string Name;
        public double LengthM;
        public double GradePercent;
        public PaceBand Band;

        /// <summary>Filled in by <see cref="RouteProfile"/>.</summary>
        public double StartM;

        public double EndM { get { return StartM + LengthM; } }

        public RouteSegment(string name, double lengthM, double gradePercent, PaceBand band)
        {
            Name = name;
            LengthM = lengthM;
            GradePercent = gradePercent;
            Band = band;
        }
    }

    /// <summary>
    /// A route described as distance against elevation. The grade is smoothed
    /// where segments meet so the treadmill deck gets gradual changes.
    /// </summary>
    public sealed class RouteProfile
    {
        const double SampleStepM = 5.0;
        // About two minutes of walking: a 10 % jump between stretches becomes roughly half a percent every 5 to 6 seconds.
        const double SmoothingWindowM = 120.0;

        readonly double[] elevation; // at i * SampleStepM, relative to StartElevationM
        readonly double[] grade; // percent, between sample i and i + 1

        public string Name { get; private set; }

        /// <summary>Short name used to remember which route was picked.</summary>
        public string Id = "";

        /// <summary>Where in the world the route is, for the menu.</summary>
        public string Place = "";

        public RouteTheme Theme = RouteTheme.Alpine;

        /// <summary>What the route ends at, as in "0.5 mi to the summit".</summary>
        public string EndName = "summit";

        /// <summary>Headline on the summary when the whole route was walked.</summary>
        public string FinishTitle = "Summit reached";

        /// <summary>Where the map data came from, shown small on the menu. Empty for invented routes.</summary>
        public string Credit = "";

        /// <summary>The real trail's shape, or null for an invented route.</summary>
        public RouteMap Map;

        /// <summary>The steepest climb on the route, in percent.</summary>
        public double MaxGradePercent { get; private set; }

        /// <summary>Highest point above the start, in metres.</summary>
        public double MaxGainM { get; private set; }

        public double StartElevationM { get; private set; }
        public double LengthM { get; private set; }
        public double TotalAscentM { get; private set; }
        public IList<RouteSegment> Segments { get; private set; }

        /// <summary>Route distances where a stream comes down the mountain and passes under the path. May be null.</summary>
        public double[] StreamsAtM;

        /// <summary>A lake beside the path, or null.</summary>
        public LakeSpec Lake;

        public RouteProfile(string name, double startElevationM, IList<RouteSegment> segments)
        {
            Name = name;
            StartElevationM = startElevationM;
            Segments = segments;

            double d = 0;
            foreach (var s in segments)
            {
                s.StartM = d;
                d += s.LengthM;
            }
            LengthM = d;

            int n = (int)Math.Ceiling(LengthM / SampleStepM);
            var raw = new double[n];
            for (int i = 0; i < n; i++) raw[i] = SegmentAt((i + 0.5) * SampleStepM).GradePercent;

            grade = new double[n];
            int half = (int)(SmoothingWindowM / SampleStepM / 2);
            for (int i = 0; i < n; i++)
            {
                double sum = 0;
                int count = 0;
                for (int j = i - half; j <= i + half; j++)
                {
                    sum += raw[Math.Max(0, Math.Min(n - 1, j))];
                    count++;
                }
                grade[i] = sum / count;
            }

            elevation = new double[n + 1];
            for (int i = 0; i < n; i++)
            {
                double rise = grade[i] / 100.0 * SampleStepM;
                elevation[i + 1] = elevation[i] + rise;
                if (rise > 0) TotalAscentM += rise;
            }
            Measure();
        }

        /// <summary>
        /// A real trail: the height of the path is given every 5 m (above sea level),
        /// already smoothed. The segments only name the stretches and set their pace;
        /// their lengths must add up to the length of the height data, and their grade
        /// is filled in from it.
        /// </summary>
        public RouteProfile(string name, IList<RouteSegment> segments, float[] elevationM)
        {
            Name = name;
            Segments = segments;
            StartElevationM = elevationM[0];
            int n = elevationM.Length - 1;
            LengthM = n * SampleStepM;

            double d = 0;
            for (int s = 0; s < segments.Count; s++)
            {
                segments[s].StartM = d;
                // The last stretch takes up whatever is left.
                if (s == segments.Count - 1) segments[s].LengthM = LengthM - d;
                d += segments[s].LengthM;
            }
            if (segments[segments.Count - 1].LengthM <= 0) throw new ArgumentException("Segments are longer than the height data.");

            elevation = new double[n + 1];
            grade = new double[n];
            for (int i = 0; i <= n; i++) elevation[i] = elevationM[i] - StartElevationM;
            for (int i = 0; i < n; i++)
            {
                double rise = elevation[i + 1] - elevation[i];
                grade[i] = rise / SampleStepM * 100.0;
                if (rise > 0) TotalAscentM += rise;
            }
            foreach (RouteSegment s in segments)
            {
                s.GradePercent = (ElevationGainAt(s.EndM) - ElevationGainAt(s.StartM)) / s.LengthM * 100.0;
            }
            Measure();
        }

        void Measure()
        {
            for (int i = 0; i < grade.Length; i++) MaxGradePercent = Math.Max(MaxGradePercent, grade[i]);
            for (int i = 0; i < elevation.Length; i++) MaxGainM = Math.Max(MaxGainM, elevation[i]);
        }

        PacePlan pace;

        /// <summary>The pace to walk at along the route, with downhills turned into intervals.</summary>
        public PacePlan Pace { get { return pace ?? (pace = new PacePlan(this)); } }

        public RouteSegment SegmentAt(double distanceM)
        {
            return Segments[SegmentIndexAt(distanceM)];
        }

        public int SegmentIndexAt(double distanceM)
        {
            for (int i = 0; i < Segments.Count; i++)
            {
                if (distanceM < Segments[i].EndM) return i;
            }
            return Segments.Count - 1;
        }

        /// <summary>Height above the trailhead in metres. Flat before the start and after the end.</summary>
        public double ElevationGainAt(double distanceM)
        {
            double f = Math.Max(0, Math.Min(LengthM, distanceM)) / SampleStepM;
            int i = Math.Min(elevation.Length - 2, (int)f);
            double t = f - i;
            return elevation[i] + (elevation[i + 1] - elevation[i]) * t;
        }

        /// <summary>Smoothed grade in percent. Zero outside the route.</summary>
        public double GradePercentAt(double distanceM)
        {
            if (distanceM < 0 || distanceM >= LengthM) return 0;
            int i = Math.Min(grade.Length - 1, (int)(distanceM / SampleStepM));
            return grade[i];
        }
    }

    public static class RouteLibrary
    {
        /// <summary>Every route, in the order the menu offers them.</summary>
        public static readonly string[] Ids = { "eagle-ridge", "kalalau" };

        /// <summary>The route with this id, or the first route if there is none.</summary>
        public static RouteProfile ById(string id)
        {
            return id == "kalalau" ? Kalalau() : EagleRidge();
        }

        /// <summary>
        /// The first two miles of the Kalalau Trail on Kaua'i's Na Pali coast, from real map data:
        /// a flat boardwalk through the taro fields from the car park to Ke'e Beach, then up the
        /// sea cliffs to about 500 ft, in and out of the gulches, and down to Hanakapi'ai Stream
        /// and its beach. The treadmill cannot tilt downhill, so the descents are walked level,
        /// as push-and-recover intervals (see <see cref="PacePlan"/>).
        /// </summary>
        public static RouteProfile Kalalau()
        {
            var route = new RouteProfile("Kalalau Trail", new List<RouteSegment>
            {
                new RouteSegment("Warm-up", 150, 0, PaceBand.Stroll),
                new RouteSegment("Taro field boardwalk", Data.KalalauData.TrailheadM - 150, 0, PaceBand.Steady),
                new RouteSegment("Ke'e Beach climb", 320, 0, PaceBand.Stroll),
                new RouteSegment("Hala forest climb", 400, 0, PaceBand.Stroll),
                new RouteSegment("First gulch", 200, 0, PaceBand.Steady),
                new RouteSegment("Climb to the high point", 300, 0, PaceBand.Stroll),
                new RouteSegment("Na Pali lookout", 200, 0, PaceBand.Brisk),
                new RouteSegment("Sea cliff traverse", 400, 0, PaceBand.Steady),
                new RouteSegment("Red dirt ledges", 300, 0, PaceBand.Brisk),
                new RouteSegment("Descent to Hanakapi'ai", 600, 0, PaceBand.Push),
                new RouteSegment("Hanakapi'ai valley", 400, 0, PaceBand.Brisk),
                new RouteSegment("Stream crossing", 110, 0, PaceBand.Steady),
                new RouteSegment("Hanakapi'ai Beach", 0, 0, PaceBand.Stroll),
            }, Data.KalalauData.ElevationM);
            route.Id = "kalalau";
            route.Place = "Na Pali Coast, Kaua'i, Hawai'i";
            route.Theme = RouteTheme.TropicalCoast;
            route.EndName = "beach";
            route.FinishTitle = "Hanakapi'ai Beach reached";
            route.Credit = "Trail line (c) OpenStreetMap contributors. Heights from USGS data.";
            route.Map = new RouteMap
            {
                StepM = Data.KalalauData.StepM,
                X = Data.KalalauData.X,
                Z = Data.KalalauData.Z,
                CrossOffsetsM = Data.KalalauData.CrossOffsetsM,
                CrossM = Data.KalalauData.CrossM,
                OceanBearingDeg = Data.KalalauData.OceanBearingDeg,
                BoardwalkEndM = Data.KalalauData.TrailheadM - 6,
            };
            // Small streams come down two of the gulches; the big one is Hanakapi'ai Stream.
            route.StreamsAtM = new[] { Data.KalalauData.GulchesM[0], Data.KalalauData.GulchesM[2], Data.KalalauData.StreamM };
            return route;
        }

        /// <summary>
        /// The first route: a flat 300 m warm-up, then 3 km to a summit with about 190 m of climbing.
        /// Flats are brisk, climbs ease off, and the steepest pitches are a stroll.
        /// </summary>
        public static RouteProfile EagleRidge()
        {
            var route = new RouteProfile("Eagle Ridge Summit", 1450, new List<RouteSegment>
            {
                new RouteSegment("Warm-up", 150, 0.0, PaceBand.Stroll),
                new RouteSegment("Easy start", 150, 0.0, PaceBand.Steady),
                new RouteSegment("Trailhead meadow", 300, 1.0, PaceBand.Brisk),
                new RouteSegment("Pine forest climb", 400, 5.0, PaceBand.Steady),
                new RouteSegment("Creek flat", 250, 1.5, PaceBand.Push),
                new RouteSegment("Switchbacks", 450, 9.0, PaceBand.Stroll),
                new RouteSegment("Saddle traverse", 300, 3.0, PaceBand.Brisk),
                new RouteSegment("Rock staircase", 350, 12.0, PaceBand.Stroll),
                new RouteSegment("Alpine meadow", 250, 2.0, PaceBand.Brisk),
                new RouteSegment("Ridge push", 400, 10.0, PaceBand.Stroll),
                new RouteSegment("Summit scramble", 200, 14.0, PaceBand.Stroll),
                new RouteSegment("Summit", 100, 2.0, PaceBand.Steady),
            });
            // One stream at the creek flat, one tumbling down through the rock staircase.
            route.Id = "eagle-ridge";
            route.Place = "An invented mountain";
            route.StreamsAtM = new[] { 1130.0, 2130.0 };
            route.Lake = new LakeSpec { AtM = 2475 };
            return route;
        }
    }
}
