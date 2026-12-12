using System;
using System.Collections.Generic;

namespace Treadmill.Core.Routes
{
    /// <summary>One named stretch of trail with a steady grade and a suggested walking speed.</summary>
    public sealed class RouteSegment
    {
        public string Name;
        public double LengthM;
        public double GradePercent;
        public double SuggestedSpeedKmh;

        /// <summary>Filled in by <see cref="RouteProfile"/>.</summary>
        public double StartM;

        public double EndM { get { return StartM + LengthM; } }

        public RouteSegment(string name, double lengthM, double gradePercent, double suggestedSpeedKmh)
        {
            Name = name;
            LengthM = lengthM;
            GradePercent = gradePercent;
            SuggestedSpeedKmh = suggestedSpeedKmh;
        }
    }

    /// <summary>
    /// A route described as distance against elevation. The grade is smoothed
    /// where segments meet so the treadmill deck gets gradual changes.
    /// </summary>
    public sealed class RouteProfile
    {
        const double SampleStepM = 5.0;
        const double SmoothingWindowM = 50.0;

        readonly double[] elevation; // at i * SampleStepM, relative to StartElevationM
        readonly double[] grade; // percent, between sample i and i + 1

        public string Name { get; private set; }
        public double StartElevationM { get; private set; }
        public double LengthM { get; private set; }
        public double TotalAscentM { get; private set; }
        public IList<RouteSegment> Segments { get; private set; }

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
        }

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
        /// <summary>Speed the segment speeds are written against: a flat stretch at an easy walk, km/h.</summary>
        public const double ReferenceFlatSpeedKmh = 5.0;

        /// <summary>
        /// The first route: a flat 300 m warm-up, then 3 km to a summit with about 190 m of climbing.
        /// Segment speeds are relative; the app scales them to the user's own walking pace.
        /// </summary>
        public static RouteProfile EagleRidge()
        {
            return new RouteProfile("Eagle Ridge Summit", 1450, new List<RouteSegment>
            {
                new RouteSegment("Warm-up", 150, 0.0, 3.4),
                new RouteSegment("Easy start", 150, 0.0, 4.2),
                new RouteSegment("Trailhead meadow", 300, 1.0, 5.0),
                new RouteSegment("Pine forest climb", 400, 5.0, 4.8),
                new RouteSegment("Creek flat", 250, 1.5, 5.2),
                new RouteSegment("Switchbacks", 450, 9.0, 4.2),
                new RouteSegment("Saddle traverse", 300, 3.0, 5.0),
                new RouteSegment("Rock staircase", 350, 12.0, 3.6),
                new RouteSegment("Alpine meadow", 250, 2.0, 5.0),
                new RouteSegment("Ridge push", 400, 10.0, 4.0),
                new RouteSegment("Summit scramble", 200, 14.0, 3.2),
                new RouteSegment("Summit", 100, 2.0, 4.0),
            });
        }
    }
}
