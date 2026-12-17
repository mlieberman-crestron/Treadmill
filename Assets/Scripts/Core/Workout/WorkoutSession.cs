using System;
using System.Collections.Generic;
using Treadmill.Core.Ftms;
using Treadmill.Core.Routes;

namespace Treadmill.Core.Workout
{
    /// <summary>Progress along one route, driven by the treadmill's real belt speed.</summary>
    public sealed class WorkoutSession
    {
        public const double DefaultWeightKg = 80;

        int energyAtStart = -1;
        double distanceAtStart = -1;

        /// <summary>The hiker's heart zones; null means zones from the maximum given to <see cref="Update"/>.</summary>
        public HeartZoneSet Zones;

        // ---- trace: the hike over time, for graphs ----

        /// <summary>Trace samples are averaged over this many seconds at first; the step doubles on long hikes.</summary>
        public const double FirstTraceStepS = 10;

        /// <summary>Most samples kept; past this, neighbours merge and the step doubles.</summary>
        public const int MaxTraceSamples = 720;

        public double TraceStepS { get; private set; } = FirstTraceStepS;

        /// <summary>Average belt speed of each step.</summary>
        public readonly List<float> TraceSpeedKmh = new List<float>();

        /// <summary>Average heart rate of each step, 0 where there was none.</summary>
        public readonly List<float> TraceHeartRate = new List<float>();

        /// <summary>Metres climbed so far at the end of each step.</summary>
        public readonly List<float> TraceClimbedM = new List<float>();

        double traceTime, traceSpeedSum, traceHeartSum, traceHeartTime;

        /// <summary>Body weight used for the energy estimate.</summary>
        public double WeightKg = DefaultWeightKg;

        /// <summary>The treadmill's own energy count for this hike, or -1 if it reports none. It assumes the console's default weight.</summary>
        public double TreadmillEnergyKcal { get; private set; } = -1;

        /// <summary>The treadmill's own distance for this hike, or -1 if it reports none.</summary>
        public double TreadmillDistanceM { get; private set; } = -1;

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

        /// <summary>Set once the hike was moved along by hand (testing), so its distance is not what was walked.</summary>
        public bool Jumped { get; private set; }

        /// <summary>
        /// Testing aid: puts the walker at another place on the route. Time, climb and energy
        /// stay as they are. The very end is out of reach, so a jump never finishes the hike.
        /// </summary>
        public void JumpTo(double distanceM)
        {
            if (Finished) return;
            DistanceM = Math.Max(0, Math.Min(Route.LengthM - 5, distanceM));
            Jumped = true;
        }

        /// <summary>
        /// Where a jump of one stage lands: a little before the start of the next pace stretch
        /// (or the one before), so the heads-up and the change of pace are seen on arrival.
        /// </summary>
        public double StageJumpTarget(int direction, double runUpM = 25)
        {
            var stretches = Route.Pace.Stretches;
            if (direction > 0)
            {
                foreach (PaceStretch s in stretches)
                {
                    double land = s.StartM - Math.Min(runUpM, s.StartM);
                    if (land > DistanceM + 1) return land;
                }
                // Past the last stage: the final steps before the end.
                return Math.Max(DistanceM, Route.LengthM - runUpM);
            }
            for (int i = stretches.Count - 1; i >= 0; i--)
            {
                double land = stretches[i].StartM - Math.Min(runUpM, stretches[i].StartM);
                if (land < DistanceM - 12) return land;
            }
            return 0;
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
        /// <param name="treadmillDistanceM">The treadmill's own running total, or -1 if it does not report one.</param>
        public void Update(double dt, double speedKmh, double inclinePercent, int treadmillEnergyKcal, int heartRateBpm = 0, int maxHeartRateSetting = 0, double treadmillDistanceM = -1)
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
                // Energy comes from speed, incline and the user's weight (ACSM walking equation).
                // The console's own count assumes its default weight and read low against a watch.
                EnergyKcal += SimulatedFtmsDevice.KcalPerMinute(speedKmh, inclinePercent, WeightKg) * dt / 60.0;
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
                ZoneSeconds[Zones != null ? Zones.ZoneFor(heartRateBpm) : HeartRateZones.ZoneFor(heartRateBpm, maxHeartRateSetting)] += dt;
            }

            if (started) Trace(dt, speedKmh >= 0.1 ? speedKmh : 0, heartRateBpm);

            if (treadmillEnergyKcal >= 0)
            {
                if (energyAtStart < 0 || treadmillEnergyKcal < energyAtStart) energyAtStart = treadmillEnergyKcal;
                TreadmillEnergyKcal = treadmillEnergyKcal - energyAtStart;
            }
            if (treadmillDistanceM >= 0)
            {
                if (distanceAtStart < 0 || treadmillDistanceM < distanceAtStart) distanceAtStart = treadmillDistanceM;
                TreadmillDistanceM = treadmillDistanceM - distanceAtStart;
            }

            if (DistanceM >= Route.LengthM)
            {
                DistanceM = Route.LengthM;
                Finished = true;
                FlushTrace();
            }
        }

        void Trace(double dt, double speedKmh, int heartRateBpm)
        {
            traceTime += dt;
            traceSpeedSum += speedKmh * dt;
            if (heartRateBpm > 0)
            {
                traceHeartSum += heartRateBpm * dt;
                traceHeartTime += dt;
            }
            if (traceTime >= TraceStepS) FlushTrace();
        }

        /// <summary>Closes the step in progress, so a hike that ends mid-step keeps its last seconds.</summary>
        public void FlushTrace()
        {
            if (traceTime <= 0) return;
            TraceSpeedKmh.Add((float)(traceSpeedSum / traceTime));
            TraceHeartRate.Add(traceHeartTime > 0 ? (float)(traceHeartSum / traceHeartTime) : 0f);
            TraceClimbedM.Add((float)ClimbedM);
            traceTime = traceSpeedSum = traceHeartSum = traceHeartTime = 0;
            if (TraceSpeedKmh.Count > MaxTraceSamples) HalveTrace();
        }

        void HalveTrace()
        {
            int n = TraceSpeedKmh.Count / 2;
            for (int i = 0; i < n; i++)
            {
                int a = 2 * i, b = a + 1;
                float ha = TraceHeartRate[a], hb = TraceHeartRate[b];
                TraceSpeedKmh[i] = (TraceSpeedKmh[a] + TraceSpeedKmh[b]) / 2f;
                TraceHeartRate[i] = ha > 0 && hb > 0 ? (ha + hb) / 2f : Math.Max(ha, hb);
                TraceClimbedM[i] = TraceClimbedM[b];
            }
            // An odd last sample stays as it is.
            int keep = n + (TraceSpeedKmh.Count % 2);
            if (TraceSpeedKmh.Count % 2 == 1)
            {
                int last = TraceSpeedKmh.Count - 1;
                TraceSpeedKmh[n] = TraceSpeedKmh[last];
                TraceHeartRate[n] = TraceHeartRate[last];
                TraceClimbedM[n] = TraceClimbedM[last];
            }
            TraceSpeedKmh.RemoveRange(keep, TraceSpeedKmh.Count - keep);
            TraceHeartRate.RemoveRange(keep, TraceHeartRate.Count - keep);
            TraceClimbedM.RemoveRange(keep, TraceClimbedM.Count - keep);
            TraceStepS *= 2;
        }
    }
}
