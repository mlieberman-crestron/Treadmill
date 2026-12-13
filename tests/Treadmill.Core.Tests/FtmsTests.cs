using NUnit.Framework;
using Treadmill.Core.Ftms;

namespace Treadmill.Core.Tests
{
    public class FtmsTests
    {
        [Test]
        public void SetTargetInclination_FivePercent_MatchesBytesThatMovedTheXt385()
        {
            Assert.That(Hex.ToHex(FtmsControlPoint.SetTargetInclination(5.0)), Is.EqualTo("033200"));
            Assert.That(Hex.ToHex(FtmsControlPoint.RequestControl()), Is.EqualTo("00"));
        }

        [Test]
        public void SetTargetSpeed_TwoKmh_MatchesTestBytes()
        {
            Assert.That(Hex.ToHex(FtmsControlPoint.SetTargetSpeed(2.0)), Is.EqualTo("02C800"));
        }

        [Test]
        public void ParsesTreadmillDataWithXt385Fields()
        {
            // flags 0x049C: distance, incline, elevation gain, energy, elapsed time (speed implied)
            // speed 4.83 km/h, distance 1234 m, incline 5.0 %, ramp 2.9 deg, gain 61.7 m,
            // energy 95 kcal (per hour 412, per minute 7), elapsed 925 s
            byte[] d = Hex.FromHex("9C04" + "E301" + "D20400" + "3200" + "1D00" + "6902" + "0000" + "5F00" + "9C01" + "07" + "9D03");
            TreadmillDataPacket p;
            Assert.That(FtmsParser.TryParseTreadmillData(d, out p), Is.True);
            Assert.That(p.SpeedKmh, Is.EqualTo(4.83).Within(1e-9));
            Assert.That(p.TotalDistanceM, Is.EqualTo(1234));
            Assert.That(p.InclinePercent, Is.EqualTo(5.0).Within(1e-9));
            Assert.That(p.RampAngleDeg, Is.EqualTo(2.9).Within(1e-9));
            Assert.That(p.PositiveElevationGainM, Is.EqualTo(61.7).Within(1e-9));
            Assert.That(p.TotalEnergyKcal, Is.EqualTo(95));
            Assert.That(p.ElapsedTimeS, Is.EqualTo(925));
            Assert.That(p.HeartRateBpm, Is.Null);
        }

        [Test]
        public void MoreDataFlag_MeansNoSpeedField()
        {
            // flags 0x0101: more data + heart rate only
            TreadmillDataPacket p;
            Assert.That(FtmsParser.TryParseTreadmillData(Hex.FromHex("0101" + "8C"), out p), Is.True);
            Assert.That(p.SpeedKmh, Is.Null);
            Assert.That(p.HeartRateBpm, Is.EqualTo(140));
        }

        [Test]
        public void TruncatedPacket_IsRejectedWithoutThrowing()
        {
            TreadmillDataPacket p;
            Assert.That(FtmsParser.TryParseTreadmillData(Hex.FromHex("9C04E3"), out p), Is.False);
        }

        [Test]
        public void ParsesRangesAndStatus()
        {
            FtmsRange r;
            Assert.That(FtmsParser.TryParseSpeedRange(Hex.FromHex("3200D0070A00"), out r), Is.True);
            Assert.That(r.Min, Is.EqualTo(0.5).Within(1e-9));
            Assert.That(r.Max, Is.EqualTo(20).Within(1e-9));
            Assert.That(r.Step, Is.EqualTo(0.1).Within(1e-9));
            Assert.That(FtmsParser.TryParseInclinationRange(Hex.FromHex("000096000500"), out r), Is.True);
            Assert.That(r.Max, Is.EqualTo(15).Within(1e-9));
            Assert.That(r.Step, Is.EqualTo(0.5).Within(1e-9));
            Assert.That(r.Quantize(7.3), Is.EqualTo(7.5).Within(1e-9));
            Assert.That(r.Quantize(99), Is.EqualTo(15).Within(1e-9));

            FtmsStatusEvent e;
            Assert.That(FtmsStatusParser.TryParse(Hex.FromHex("063200"), out e), Is.True);
            Assert.That(e.Kind, Is.EqualTo(FtmsStatusKind.TargetInclineChanged));
            Assert.That(e.Value, Is.EqualTo(5.0).Within(1e-9));
            FtmsStatusParser.TryParse(Hex.FromHex("0202"), out e);
            Assert.That(e.Kind, Is.EqualTo(FtmsStatusKind.PausedByUser));
        }

        static FtmsTreadmill ConnectedSim(out SimulatedFtmsDevice sim)
        {
            sim = new SimulatedFtmsDevice();
            var t = new FtmsTreadmill(sim);
            t.Connect();
            Run(t, 3);
            Assert.That(t.IsReady, Is.True);
            return t;
        }

        static void Run(FtmsTreadmill t, double seconds)
        {
            for (double s = 0; s < seconds; s += 0.05) t.Tick(0.05);
        }

        [Test]
        public void Simulator_InclineCommandMovesDeck_OnlyWhileBeltRuns()
        {
            SimulatedFtmsDevice sim;
            var t = ConnectedSim(out sim);

            t.SetTargetInclination(5);
            Run(t, 20);
            Assert.That(t.HasControl, Is.True);
            Assert.That(t.InclinePercent, Is.EqualTo(0).Within(1e-9), "belt stopped: deck must not move");

            sim.UserSetSpeed(4.8);
            Run(t, 8);
            Assert.That(t.SpeedKmh, Is.EqualTo(4.8).Within(0.01));
            t.SetTargetInclination(5);
            Run(t, 20);
            Assert.That(t.InclinePercent, Is.EqualTo(5.0).Within(1e-9));
            Assert.That(t.TotalDistanceM, Is.GreaterThan(20));
            Assert.That(t.HasHeartRate, Is.True);
        }

        [Test]
        public void Simulator_IgnoresSpeedCommands_LikeTheXt385()
        {
            SimulatedFtmsDevice sim;
            var t = ConnectedSim(out sim);
            sim.UserSetSpeed(1.6);
            Run(t, 5);
            sim.WriteControlPoint(FtmsControlPoint.RequestControl());
            sim.WriteControlPoint(FtmsControlPoint.SetTargetSpeed(6.0));
            Run(t, 10);
            Assert.That(t.SpeedKmh, Is.EqualTo(1.6).Within(0.01));
        }

        [Test]
        public void PendingReply_DoesNotCauseResends()
        {
            // Seen on the real XT385: 03 0A 00 is answered 80 03 00 while the deck moves.
            SimulatedFtmsDevice sim;
            var t = ConnectedSim(out sim);
            sim.UserSetSpeed(4);
            Run(t, 6);
            int results = 0;
            FtmsResult last = FtmsResult.Success;
            t.CommandResult += (op, r) => { if (op == 0x03) { results++; last = r; } };
            t.SetTargetInclination(5);
            Run(t, 20);
            Assert.That(results, Is.EqualTo(1));
            Assert.That(last, Is.EqualTo(FtmsResult.AcceptedPending));
            Assert.That(t.Log.FindAll(l => l.Contains("-> 2AD9 033200")).Count, Is.EqualTo(1));
            Assert.That(t.InclinePercent, Is.EqualTo(5.0).Within(1e-9));
        }

        [Test]
        public void NewInclineRequest_ReplacesQueuedOne()
        {
            SimulatedFtmsDevice sim;
            var t = ConnectedSim(out sim);
            sim.UserSetSpeed(4);
            Run(t, 6);
            t.SetTargetInclination(3);
            t.SetTargetInclination(4);
            t.SetTargetInclination(2);
            Run(t, 20);
            Assert.That(sim.TargetInclinePercent, Is.EqualTo(2.0).Within(1e-9));
            Assert.That(t.InclinePercent, Is.EqualTo(2.0).Within(1e-9));
        }
    }
}
