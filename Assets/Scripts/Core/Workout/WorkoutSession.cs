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

        /// <param name="dt">Seconds since the last call.</param>
        /// <param name="treadmillEnergyKcal">The treadmill's own running total, or -1 if it does not report one.</param>
        public void Update(double dt, double speedKmh, double inclinePercent, int treadmillEnergyKcal)
        {
            if (Finished || dt <= 0) return;
            if (speedKmh >= 0.1)
            {
                double metres = speedKmh / 3.6 * dt;
                DistanceM += metres;
                MovingTimeS += dt;
                ClimbedM += metres * Math.Max(0, inclinePercent) / 100.0;
                modelEnergyKcal += SimulatedFtmsDevice.KcalPerMinute(speedKmh, inclinePercent, DefaultWeightKg) * dt / 60.0;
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
