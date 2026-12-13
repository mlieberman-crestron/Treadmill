using System;
using Treadmill.Core.Ftms;
using Treadmill.Core.Routes;

namespace Treadmill.Core.Workout
{
    /// <summary>Progress along one route, driven by the treadmill's real belt speed.</summary>
    public sealed class WorkoutSession
    {
        const double DefaultWeightKg = 80;

        int energyAtStart = -1;
        double modelEnergyKcal;

        public RouteProfile Route { get; private set; }
        public double DistanceM { get; private set; }
        public double MovingTimeS { get; private set; }

        /// <summary>Metres actually climbed: belt distance times the deck's real incline.</summary>
        public double ClimbedM { get; private set; }

        public double EnergyKcal { get; private set; }
        public bool Finished { get; private set; }

        public WorkoutSession(RouteProfile route)
        {
            Route = route;
        }

        public double Progress { get { return Math.Min(1, DistanceM / Route.LengthM); } }
        public double RemainingM { get { return Math.Max(0, Route.LengthM - DistanceM); } }
        public double TrailElevationM { get { return Route.StartElevationM + Route.ElevationGainAt(DistanceM); } }
        public double AverageSpeedKmh { get { return MovingTimeS > 1 ? DistanceM / MovingTimeS * 3.6 : 0; } }
        public RouteSegment Segment { get { return Route.SegmentAt(DistanceM); } }

        // ---- end-of-hike statistics ----

        /// <summary>Time since the belt first moved, including pauses.</summary>
        public double TotalTimeS { get; private set; }

        public double StoppedTimeS { get { return Math.Max(0, TotalTimeS - MovingTimeS); } }
        public double MaxSpeedKmh { get; private set; }
        public double MaxInclinePercent { get; private set; }

        /// <summary>Moving time spent on an incline of 1 % or more.</summary>
        public double ClimbingTimeS { get; private set; }

        /// <summary>Distance-weighted average incline, percent.</summary>
        public double AverageInclinePercent { get { return DistanceM > 1 ? ClimbedM / DistanceM * 100.0 : 0; } }

        /// <summary>Vertical metres per hour while climbing (cyclists call this VAM).</summary>
        public double ClimbRateMPerHour { get { return ClimbingTimeS > 30 ? climbedWhileClimbingM / ClimbingTimeS * 3600.0 : 0; } }

        /// <summary>Minutes per kilometre while moving, or 0 before any distance.</summary>
        public double MovingPaceMinPerKm { get { return DistanceM > 10 ? MovingTimeS / 60.0 / (DistanceM / 1000.0) : 0; } }

        public bool HasHeartRate { get { return heartSeconds > 0; } }
        public int MaxHeartRate { get; private set; }
        public int MinHeartRate { get; private set; }
        public int AverageHeartRate { get { return heartSeconds > 0 ? (int)Math.Round(heartSum / heartSeconds) : 0; } }

        /// <summary>Seconds in each heart-rate zone; index 0 is below zone 1, 1 to 5 are the zones.</summary>
        public readonly double[] ZoneSeconds = new double[6];

        double climbedWhileClimbingM;
        double heartSum;
        double heartSeconds;
        bool started;

        /// <param name="dt">Seconds since the last call.</param>
        /// <param name="treadmillEnergyKcal">The treadmill's own running total, or -1 if it does not report one.</param>
        /// <param name="heartRateBpm">Live heart rate, or 0 when there is none.</param>
        /// <param name="maxHeartRateSetting">The user's maximum heart rate, used for zones.</param>
        public void Update(double dt, double speedKmh, double inclinePercent, int treadmillEnergyKcal, int heartRateBpm = 0, int maxHeartRateSetting = 0)
        {
            if (Finished || dt <= 0) return;
            if (speedKmh >= 0.1) started = true;
            if (started) TotalTimeS += dt;
            if (speedKmh >= 0.1)
            {
                double metres = speedKmh / 3.6 * dt;
                double rise = metres * Math.Max(0, inclinePercent) / 100.0;
                DistanceM += metres;
                MovingTimeS += dt;
                ClimbedM += rise;
                modelEnergyKcal += SimulatedFtmsDevice.KcalPerMinute(speedKmh, inclinePercent, DefaultWeightKg) * dt / 60.0;
                MaxSpeedKmh = Math.Max(MaxSpeedKmh, speedKmh);
                MaxInclinePercent = Math.Max(MaxInclinePercent, inclinePercent);
                if (inclinePercent >= 1.0)
                {
                    ClimbingTimeS += dt;
                    climbedWhileClimbingM += rise;
                }
            }

            if (started && heartRateBpm > 0)
            {
                heartSum += heartRateBpm * dt;
                heartSeconds += dt;
                MaxHeartRate = Math.Max(MaxHeartRate, heartRateBpm);
                MinHeartRate = MinHeartRate == 0 ? heartRateBpm : Math.Min(MinHeartRate, heartRateBpm);
                ZoneSeconds[HeartRateZones.ZoneFor(heartRateBpm, maxHeartRateSetting)] += dt;
            }

            if (treadmillEnergyKcal >= 0)
            {
                if (energyAtStart < 0 || treadmillEnergyKcal < energyAtStart) energyAtStart = treadmillEnergyKcal;
                EnergyKcal = treadmillEnergyKcal - energyAtStart;
            }
            else
            {
                EnergyKcal = modelEnergyKcal;
            }

            if (DistanceM >= Route.LengthM)
            {
                DistanceM = Route.LengthM;
                Finished = true;
            }
        }
    }
}
