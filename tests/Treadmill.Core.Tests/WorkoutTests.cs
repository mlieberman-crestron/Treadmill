using System;
using NUnit.Framework;
using Treadmill.Core.Ftms;
using Treadmill.Core.Routes;
using Treadmill.Core.Workout;

namespace Treadmill.Core.Tests
{
    public class WorkoutTests
    {
        static readonly FtmsRange Xt385Incline = new FtmsRange(0, 15, 0.5);

        [Test]
        public void EagleRidge_HasExpectedShape()
        {
            RouteProfile r = RouteLibrary.EagleRidge();
            Assert.That(r.LengthM, Is.EqualTo(3300).Within(1e-6));
            Assert.That(r.SegmentAt(0).Name, Is.EqualTo("Warm-up"));
            Assert.That(r.GradePercentAt(100), Is.EqualTo(0).Within(1e-9));
            Assert.That(r.TotalAscentM, Is.InRange(180, 200));
            Assert.That(r.ElevationGainAt(r.LengthM), Is.EqualTo(r.TotalAscentM).Within(1e-6));
            Assert.That(r.SegmentAt(1800).Name, Is.EqualTo("Saddle traverse"));
            for (double d = 0; d < r.LengthM - 5; d += 5)
            {
                Assert.That(r.GradePercentAt(d), Is.InRange(0, 14.01));
                // Smoothed: never more than about 0.6 % change per 5 m.
                Assert.That(Math.Abs(r.GradePercentAt(d + 5) - r.GradePercentAt(d)), Is.LessThan(0.6), "at " + d);
            }
        }

        [Test]
        public void Controller_QuantizesScalesAndCaps()
        {
            var c = new InclineController { DifficultyScale = 0.5, MaxInclinePercent = 4 };
            Assert.That(c.Update(10, 9.2, 4.0, 0, Xt385Incline), Is.EqualTo(4.0)); // 4.6 capped to 4
            c = new InclineController { DifficultyScale = 0.5 };
            Assert.That(c.Update(10, 9.2, 4.0, 0, Xt385Incline), Is.EqualTo(4.5)); // 4.6 rounds to 4.5
        }

        [Test]
        public void Controller_SendsNothingWhileBeltStopped_OrWhenOff()
        {
            var c = new InclineController();
            Assert.That(c.Update(10, 8, 0.0, 0, Xt385Incline), Is.Null);
            c.Enabled = false;
            Assert.That(c.Update(20, 8, 5.0, 0, Xt385Incline), Is.Null);
        }

        [Test]
        public void Controller_RateLimitsAndHasHysteresis()
        {
            var c = new InclineController();
            Assert.That(c.Update(10, 5.0, 4, 0, Xt385Incline), Is.EqualTo(5.0));
            Assert.That(c.Update(10.5, 9.0, 4, 0, Xt385Incline), Is.Null, "too soon after the last command");
            Assert.That(c.Update(13, 5.3, 4, 5, Xt385Incline), Is.Null, "within hysteresis band");
            Assert.That(c.Update(16, 5.4, 4, 5, Xt385Incline), Is.EqualTo(5.5));
        }

        [Test]
        public void Controller_PausesWhenUserChangesInclineOnConsole()
        {
            var c = new InclineController();
            Assert.That(c.Update(10, 5.0, 4, 0, Xt385Incline), Is.EqualTo(5.0));
            c.OnTreadmillTargetChanged(5.0); // echo of our own command: fine
            Assert.That(c.PausedByOverride, Is.False);
            c.OnTreadmillTargetChanged(2.0); // user pressed the console keys
            Assert.That(c.PausedByOverride, Is.True);
            Assert.That(c.Update(30, 9.0, 4, 2, Xt385Incline), Is.Null);
            c.Resume();
            Assert.That(c.Update(40, 9.0, 4, 2, Xt385Incline), Is.EqualTo(9.0));
        }

        [Test]
        public void Controller_ResendsThenFlagsUnresponsiveDeck()
        {
            var c = new InclineController();
            Assert.That(c.Update(0, 5.0, 4, 0, Xt385Incline), Is.EqualTo(5.0));
            Assert.That(c.Update(20, 5.0, 4, 0, Xt385Incline), Is.Null);
            Assert.That(c.Update(26, 5.0, 4, 0, Xt385Incline), Is.EqualTo(5.0));
            Assert.That(c.Update(52, 5.0, 4, 0, Xt385Incline), Is.EqualTo(5.0));
            Assert.That(c.Update(78, 5.0, 4, 0, Xt385Incline), Is.Null);
            Assert.That(c.NotResponding, Is.True);
        }

        [Test]
        public void FullHikeOnSimulator_ReachesSummitAndDeckFollowsTrail()
        {
            RouteProfile route = RouteLibrary.EagleRidge();
            var sim = new SimulatedFtmsDevice();
            var t = new FtmsTreadmill(sim);
            var session = new WorkoutSession(route);
            var controller = new InclineController { MaxInclinePercent = 15 };
            t.MachineStatus += e =>
            {
                if (e.Kind == FtmsStatusKind.TargetInclineChanged) controller.OnTreadmillTargetChanged(e.Value);
            };
            t.Connect();

            const double dt = 0.1;
            double now = 0, maxIncline = 0, worstLag = 0;
            bool started = false;
            while (!session.Finished && now < 3600)
            {
                now += dt;
                t.Tick(dt);
                if (t.IsReady && !started)
                {
                    sim.UserSetSpeed(5.0);
                    started = true;
                }
                double speed = t.EffectiveSpeedKmh;
                session.Update(dt, speed, t.InclinePercent, t.HasEnergy ? t.TotalEnergyKcal : -1);
                double ahead = session.DistanceM + speed / 3.6 * 4;
                double? cmd = controller.Update(now, route.GradePercentAt(ahead), speed, t.InclinePercent, t.InclineRange);
                if (cmd.HasValue) t.SetTargetInclination(cmd.Value);
                maxIncline = Math.Max(maxIncline, t.InclinePercent);
                if (session.DistanceM > 100)
                    worstLag = Math.Max(worstLag, Math.Abs(t.InclinePercent - route.GradePercentAt(session.DistanceM)));
            }

            Assert.That(session.Finished, Is.True);
            Assert.That(controller.PausedByOverride, Is.False);
            Assert.That(controller.NotResponding, Is.False);
            Assert.That(maxIncline, Is.EqualTo(14.0).Within(0.01));
            Assert.That(worstLag, Is.LessThan(4.0), "deck should stay close to the trail grade");
            Assert.That(session.ClimbedM, Is.EqualTo(route.TotalAscentM).Within(12));
            Assert.That(session.MovingTimeS, Is.EqualTo(3300 / (5.0 / 3.6)).Within(30));
            Assert.That(session.EnergyKcal, Is.GreaterThan(150));
        }

        [Test]
        public void PaceCoach_Cues()
        {
            RouteProfile route = RouteLibrary.EagleRidge();
            const double mph = Units.KmPerMile;
            // Level 3: Stroll 1.6–1.9, Steady 2.0–2.3, Brisk 2.4–2.7, Push 2.8–3.1 mph.
            Assert.That(PaceLevels.RangeText(3, PaceBand.Stroll, true), Is.EqualTo("1.6–1.9 mph"));
            Assert.That(PaceLevels.RangeText(3, PaceBand.Brisk, true), Is.EqualTo("2.4–2.7 mph"));
            Assert.That(PaceLevels.RangeText(3, PaceBand.Push, true), Is.EqualTo("2.8–3.1 mph"));
            // One level up shifts every band by 0.5 mph.
            Assert.That(PaceLevels.RangeText(4, PaceBand.Brisk, true), Is.EqualTo("2.9–3.2 mph"));
            Assert.That(PaceLevels.MinMph(1, PaceBand.Stroll), Is.GreaterThan(0.5));

            PaceCue start = PaceCoach.CueFor(route, 10, 0, 3);
            Assert.That(start.Kind, Is.EqualTo(PaceCueKind.StartBelt));
            Assert.That(start.Band, Is.EqualTo(PaceBand.Stroll), "the route opens with a warm-up");

            // Trailhead meadow (Brisk) at 400 m.
            Assert.That(PaceCoach.CueFor(route, 400, 2.5 * mph, 3).Kind, Is.EqualTo(PaceCueKind.OnPace));
            Assert.That(PaceCoach.CueFor(route, 400, 2.4 * mph - 0.06, 3).Kind, Is.EqualTo(PaceCueKind.OnPace), "treadmill rounding");
            Assert.That(PaceCoach.CueFor(route, 400, 2.2 * mph, 3).Kind, Is.EqualTo(PaceCueKind.SpeedUp));
            Assert.That(PaceCoach.CueFor(route, 400, 3.1 * mph, 3).Kind, Is.EqualTo(PaceCueKind.SlowDown));
            Assert.That(PaceCoach.CueFor(route, 400, 3.1 * mph, 4).Kind, Is.EqualTo(PaceCueKind.OnPace));

            PaceCue up = PaceCoach.CueFor(route, 1220, 3.0 * mph, 3); // 30 m before Switchbacks
            Assert.That(up.Kind, Is.EqualTo(PaceCueKind.Upcoming));
            Assert.That(up.SegmentName, Is.EqualTo("Switchbacks"));
            Assert.That(up.Band, Is.EqualTo(PaceBand.Stroll));
            Assert.That(up.InMetres, Is.EqualTo(30).Within(1e-6));
        }

        [Test]
        public void SummaryStats_TrackTimeSpeedClimbAndHeartZones()
        {
            var s = new WorkoutSession(RouteLibrary.EagleRidge());
            for (int i = 0; i < 100; i++) s.Update(0.1, 0, 0, -1, 80, 180);       // 10 s before the belt starts: not counted
            for (int i = 0; i < 6000; i++) s.Update(0.1, 3.6, 0, -1, 100, 180);   // 10 min flat at 1 m/s, zone 1
            for (int i = 0; i < 600; i++) s.Update(0.1, 0, 5, -1, 110, 180);      // 1 min paused, zone 2
            for (int i = 0; i < 6000; i++) s.Update(0.1, 7.2, 5, -1, 150, 180);   // 10 min at 2 m/s up 5 %, zone 4

            Assert.That(s.TotalTimeS, Is.EqualTo(1260).Within(0.01));
            Assert.That(s.MovingTimeS, Is.EqualTo(1200).Within(0.01));
            Assert.That(s.StoppedTimeS, Is.EqualTo(60).Within(0.01));
            Assert.That(s.DistanceM, Is.EqualTo(1800).Within(0.01));
            Assert.That(s.MaxSpeedKmh, Is.EqualTo(7.2));
            Assert.That(s.AverageSpeedKmh, Is.EqualTo(5.4).Within(1e-6));
            Assert.That(s.MovingPaceMinPerKm, Is.EqualTo(20.0 / 1.8).Within(1e-6));
            Assert.That(s.ClimbedM, Is.EqualTo(60).Within(0.01));
            Assert.That(s.ClimbingTimeS, Is.EqualTo(600).Within(0.01));
            Assert.That(s.ClimbRateMPerHour, Is.EqualTo(360).Within(0.1));
            Assert.That(s.MaxInclinePercent, Is.EqualTo(5));
            Assert.That(s.AverageInclinePercent, Is.EqualTo(60.0 / 1800 * 100).Within(1e-6));

            Assert.That(s.HasHeartRate, Is.True);
            Assert.That(s.MaxHeartRate, Is.EqualTo(150));
            Assert.That(s.MinHeartRate, Is.EqualTo(100));
            Assert.That(s.AverageHeartRate, Is.EqualTo((int)Math.Round((100 * 600 + 110 * 60 + 150 * 600) / 1260.0)));
            Assert.That(s.ZoneSeconds[1], Is.EqualTo(600).Within(0.01));
            Assert.That(s.ZoneSeconds[2], Is.EqualTo(60).Within(0.01));
            Assert.That(s.ZoneSeconds[4], Is.EqualTo(600).Within(0.01));
            Assert.That(Units.Pace(s.MovingPaceMinPerKm, true), Is.EqualTo("17:53 /mi"));

            Assert.That(new WorkoutSession(RouteLibrary.EagleRidge()).HasHeartRate, Is.False);
        }

        [Test]
        public void UnitsAndZones()
        {
            Assert.That(Units.Speed(4.83, true), Is.EqualTo("3.0"));
            Assert.That(Units.Time(3725), Is.EqualTo("1:02:05"));
            Assert.That(HeartRateZones.ZoneFor(130, 180), Is.EqualTo(3));
            Assert.That(HeartRateZones.ZoneFor(0, 180), Is.EqualTo(0));
        }
    
        [Test]
        public void HeartRateMeasurement_ParsesStrapPackets()
        {
            // Suunto Smart Sensor style: 8-bit value, contact detected, RR intervals present.
            Assert.That(HeartRateMeasurement.ParseBpm(new byte[] { 0x16, 67, 0x7A, 0x03 }), Is.EqualTo(67));
            // 16-bit value.
            Assert.That(HeartRateMeasurement.ParseBpm(new byte[] { 0x01, 0x2C, 0x01 }), Is.EqualTo(300));
            // Contact detection supported, no contact: the number is not to be trusted.
            Assert.That(HeartRateMeasurement.ParseBpm(new byte[] { 0x04, 80 }), Is.EqualTo(0));
            Assert.That(HeartRateMeasurement.ParseBpm(new byte[] { 0x00 }), Is.EqualTo(0));
            Assert.That(HeartRateMeasurement.ParseBpm(null), Is.EqualTo(0));
        }

        [Test]
        public void HeartRateSource_PrefersLiveStrapOverTreadmill()
        {
            var source = new HeartRateSource();
            Assert.That(source.Best(92), Is.EqualTo(92), "treadmill grips are used when there is no strap");

            source.OnStrapMeasurement(new byte[] { 0x16, 114 });
            source.Tick(1);
            Assert.That(source.StrapLive, Is.True);
            Assert.That(source.Best(92), Is.EqualTo(114));
            Assert.That(source.Best(0), Is.EqualTo(114));

            source.Tick(HeartRateSource.StaleAfterS + 1);
            Assert.That(source.StrapLive, Is.False, "a silent strap times out");
            Assert.That(source.Best(92), Is.EqualTo(92));

            source.OnStrapMeasurement(new byte[] { 0x16, 120 });
            source.OnStrapLost();
            Assert.That(source.Best(0), Is.EqualTo(0));
        }
    
        [Test]
        public void PaceCue_HeadsUpKeepsTheCurrentBand()
        {
            RouteProfile route = RouteLibrary.EagleRidge();
            // 30 m before the end of the first segment (Stroll), with Steady coming next.
            double d = route.Segments[0].EndM - 30;
            PaceCue cue = PaceCoach.CueFor(route, d, 4.0, 4);
            Assert.That(cue.Kind, Is.EqualTo(PaceCueKind.Upcoming));
            Assert.That(cue.Band, Is.EqualTo(route.Segments[1].Band));
            Assert.That(cue.CurrentBand, Is.EqualTo(route.Segments[0].Band));
            Assert.That(cue.CurrentMinKmh, Is.EqualTo(PaceLevels.MinKmh(4, route.Segments[0].Band)).Within(1e-9));
            Assert.That(cue.CurrentMaxKmh, Is.LessThan(cue.MinKmh));
        }
    
        [Test]
        public void Energy_UsesWeightAndKeepsTreadmillTotalsApart()
        {
            RouteProfile route = RouteLibrary.EagleRidge();
            var light = new WorkoutSession(route) { WeightKg = 60 };
            var heavy = new WorkoutSession(route) { WeightKg = 90 };
            // 10 minutes at 4.3 km/h on 5 %; the console starts at 12 kcal and 300 m from an earlier session.
            for (int i = 0; i < 600; i++)
            {
                light.Update(1, 4.3, 5, 12 + i / 12, 0, 0, 300 + i * 1.2);
                heavy.Update(1, 4.3, 5, 12 + i / 12, 0, 0, 300 + i * 1.2);
            }
            Assert.That(heavy.EnergyKcal / light.EnergyKcal, Is.EqualTo(1.5).Within(1e-6));
            // ACSM: 3.5 + 0.1 * 71.67 + 1.8 * 71.67 * 0.05 = 17.1 ml/kg/min, about 7.7 kcal/min at 90 kg.
            Assert.That(heavy.EnergyKcal, Is.EqualTo(77).Within(1.0));
            Assert.That(heavy.TreadmillEnergyKcal, Is.EqualTo(49));
            Assert.That(heavy.TreadmillDistanceM, Is.EqualTo(599 * 1.2).Within(1e-6));

            var none = new WorkoutSession(route);
            none.Update(1, 4.3, 5, -1);
            Assert.That(none.TreadmillEnergyKcal, Is.EqualTo(-1));
            Assert.That(none.TreadmillDistanceM, Is.EqualTo(-1));
        }
    }
}
