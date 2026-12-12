using System;
using System.Collections.Generic;

namespace Treadmill.Core.Ftms
{
    /// <summary>
    /// A pretend treadmill that speaks real FTMS bytes, modelled on what the
    /// Spirit XT385 did in the nRF Connect test:
    ///  - Treadmill Data carries speed, distance, incline, elevation gain, energy and elapsed time.
    ///  - Request Control then Set Target Inclination moves the deck, but only while the belt runs.
    ///  - Set Target Inclination is answered with result 00 while the deck still has to move.
    ///  - Set Target Speed is answered with success and then ignored.
    /// Belt speed is set by the "person on the treadmill" through <see cref="UserSetSpeed"/>.
    /// </summary>
    public sealed class SimulatedFtmsDevice : IFtmsTransport
    {
        public const string Name = "XT385 (simulated)";
        const double NotifyIntervalS = 0.5;
        const double DeckRatePercentPerS = 0.4;
        const double BeltAccelKmhPerS = 0.8;
        const double WeightKg = 80;

        readonly FtmsRange speedRange = new FtmsRange(0.5, 20.0, 0.1);
        readonly FtmsRange inclineRange = new FtmsRange(0.0, 15.0, 0.5);
        readonly Queue<KeyValuePair<ushort, byte[]>> outbox = new Queue<KeyValuePair<ushort, byte[]>>();

        TransportState state = TransportState.Idle;
        double stateTimer;
        double notifyTimer;
        bool hasControl;
        double beltSpeed;
        double userSpeed;
        double incline;
        double targetIncline;
        double distanceM;
        double elevationGainM;
        double energyKcal;
        double elapsedS;
        double heartRate = 72;

        public event Action<TransportState, string> StateChanged;
        public event Action<ushort, byte[]> CharacteristicUpdated;

        public bool IsSimulated { get { return true; } }

        /// <summary>The speed the pretend user has dialled in on the console, km/h. Zero means belt stopped.</summary>
        public double UserSpeedKmh { get { return userSpeed; } }

        public double TargetInclinePercent { get { return targetIncline; } }

        public void Connect()
        {
            if (state == TransportState.Ready || state == TransportState.Scanning || state == TransportState.Connecting) return;
            SetState(TransportState.Scanning, "");
            stateTimer = 0.7;
        }

        public void Disconnect()
        {
            hasControl = false;
            outbox.Clear();
            SetState(TransportState.Disconnected, "closed");
        }

        /// <summary>Pretend the user pressed the console speed keys. Zero stops the belt.</summary>
        public void UserSetSpeed(double kmh)
        {
            bool wasRunning = userSpeed > 0;
            userSpeed = kmh <= 0 ? 0 : speedRange.Quantize(kmh);
            bool running = userSpeed > 0;
            if (state != TransportState.Ready || wasRunning == running) return;
            // 0x04 started/resumed by user, 0x02 0x01 stopped by user.
            Send(FtmsUuids.Status, running ? new byte[] { 0x04 } : new byte[] { 0x02, 0x01 });
        }

        /// <summary>Pretend the user pressed the console incline keys. The treadmill reports the new target.</summary>
        public void UserSetIncline(double percent)
        {
            targetIncline = inclineRange.Quantize(percent);
            if (state != TransportState.Ready) return;
            short v = (short)Math.Round(targetIncline * 10);
            Send(FtmsUuids.Status, new byte[] { 0x06, (byte)(v & 0xFF), (byte)((v >> 8) & 0xFF) });
        }

        public void WriteControlPoint(byte[] d)
        {
            if (state != TransportState.Ready || d == null || d.Length == 0) return;
            FtmsResult result;
            switch (d[0])
            {
                case (byte)FtmsOpCode.RequestControl:
                    hasControl = true;
                    result = FtmsResult.Success;
                    break;
                case (byte)FtmsOpCode.SetTargetInclination:
                    if (!hasControl) result = FtmsResult.ControlNotPermitted;
                    else if (d.Length < 3) result = FtmsResult.InvalidParameter;
                    else
                    {
                        double pct = (short)(d[1] | (d[2] << 8)) * 0.1;
                        if (pct < inclineRange.Min - 1e-6 || pct > inclineRange.Max + 1e-6) result = FtmsResult.InvalidParameter;
                        else
                        {
                            // Like the real deck: only moves while the belt is running.
                            if (beltSpeed > 0.05 || userSpeed > 0) targetIncline = inclineRange.Quantize(pct);
                            // Like the real XT385: answers 00 ("accepted, deck moving") rather
                            // than the spec's 01 when the deck still has to travel.
                            result = Math.Abs(targetIncline - incline) > 0.05 ? FtmsResult.AcceptedPending : FtmsResult.Success;
                        }
                    }
                    break;
                case (byte)FtmsOpCode.SetTargetSpeed:
                    // Accepted but ignored, exactly as observed on the XT385.
                    result = hasControl ? FtmsResult.Success : FtmsResult.ControlNotPermitted;
                    break;
                default:
                    result = FtmsResult.OpCodeNotSupported;
                    break;
            }
            Send(FtmsUuids.ControlPoint, new byte[] { (byte)FtmsOpCode.ResponseCode, d[0], (byte)result });
        }

        public void Tick(double dt)
        {
            if (state == TransportState.Scanning || state == TransportState.Connecting)
            {
                stateTimer -= dt;
                if (stateTimer <= 0)
                {
                    if (state == TransportState.Scanning)
                    {
                        SetState(TransportState.Connecting, Name);
                        stateTimer = 0.7;
                    }
                    else
                    {
                        SetState(TransportState.Ready, Name);
                        Send(FtmsUuids.SupportedSpeedRange, EncodeRange(speedRange, 100));
                        Send(FtmsUuids.SupportedInclinationRange, EncodeRange(inclineRange, 10));
                        notifyTimer = 0;
                    }
                }
            }

            if (state == TransportState.Ready)
            {
                Simulate(dt);
                notifyTimer -= dt;
                if (notifyTimer <= 0)
                {
                    notifyTimer = NotifyIntervalS;
                    Send(FtmsUuids.TreadmillData, EncodeTreadmillData());
                }
            }

            while (outbox.Count > 0)
            {
                var m = outbox.Dequeue();
                var h = CharacteristicUpdated;
                if (h != null) h(m.Key, m.Value);
            }
        }

        void Simulate(double dt)
        {
            beltSpeed = Approach(beltSpeed, userSpeed, BeltAccelKmhPerS * dt);
            incline = Approach(incline, targetIncline, DeckRatePercentPerS * dt);

            double metres = beltSpeed / 3.6 * dt;
            distanceM += metres;
            elevationGainM += metres * incline / 100.0;
            if (beltSpeed > 0.05)
            {
                elapsedS += dt;
                energyKcal += KcalPerMinute(beltSpeed, incline, WeightKg) * dt / 60.0;
            }

            // Simple heart model so the heart-rate tile has something to show.
            double effort = KcalPerMinute(beltSpeed, incline, WeightKg);
            double targetHr = beltSpeed > 0.05 ? Math.Min(185, 78 + effort * 6.5) : 70;
            heartRate += (targetHr - heartRate) * Math.Min(1, dt / 25.0);
        }

        /// <summary>ACSM walking and running equations, kcal per minute.</summary>
        public static double KcalPerMinute(double speedKmh, double inclinePercent, double weightKg)
        {
            if (speedKmh < 0.1) return 0;
            double mPerMin = speedKmh * 1000.0 / 60.0;
            double grade = Math.Max(0, inclinePercent) / 100.0;
            double vo2 = speedKmh < 7.5
                ? 3.5 + 0.1 * mPerMin + 1.8 * mPerMin * grade
                : 3.5 + 0.2 * mPerMin + 0.9 * mPerMin * grade;
            return vo2 * weightKg / 1000.0 * 5.0;
        }

        byte[] EncodeTreadmillData()
        {
            // speed (bit 0 clear) + total distance + inclination + elevation gain + energy + heart rate + elapsed time
            const int flags = (1 << 2) | (1 << 3) | (1 << 4) | (1 << 7) | (1 << 8) | (1 << 10);
            var b = new List<byte>(24);
            U16(b, flags);
            U16(b, (int)Math.Round(beltSpeed * 100));
            int dist = (int)distanceM;
            b.Add((byte)(dist & 0xFF));
            b.Add((byte)((dist >> 8) & 0xFF));
            b.Add((byte)((dist >> 16) & 0xFF));
            U16(b, (short)Math.Round(incline * 10));
            U16(b, (short)Math.Round(Math.Atan(incline / 100.0) * 180.0 / Math.PI * 10));
            U16(b, (int)Math.Round(elevationGainM * 10));
            U16(b, 0);
            U16(b, (int)energyKcal);
            U16(b, (int)Math.Round(KcalPerMinute(beltSpeed, incline, WeightKg) * 60));
            b.Add((byte)Math.Min(254, Math.Round(KcalPerMinute(beltSpeed, incline, WeightKg))));
            b.Add((byte)Math.Round(heartRate));
            U16(b, (int)elapsedS);
            return b.ToArray();
        }

        static byte[] EncodeRange(FtmsRange r, double unitsPerOne)
        {
            var b = new List<byte>(6);
            U16(b, (int)Math.Round(r.Min * unitsPerOne));
            U16(b, (int)Math.Round(r.Max * unitsPerOne));
            U16(b, (int)Math.Round(r.Step * unitsPerOne));
            return b.ToArray();
        }

        static void U16(List<byte> b, int v)
        {
            b.Add((byte)(v & 0xFF));
            b.Add((byte)((v >> 8) & 0xFF));
        }

        static double Approach(double current, double target, double maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta) return target;
            return current + Math.Sign(target - current) * maxDelta;
        }

        void Send(ushort uuid, byte[] data)
        {
            outbox.Enqueue(new KeyValuePair<ushort, byte[]>(uuid, data));
        }

        void SetState(TransportState s, string detail)
        {
            state = s;
            var h = StateChanged;
            if (h != null) h(s, detail);
        }
    }
}
