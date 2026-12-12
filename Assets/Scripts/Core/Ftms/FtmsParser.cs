using System;

namespace Treadmill.Core.Ftms
{
    public struct FtmsRange
    {
        public double Min;
        public double Max;
        public double Step;

        public FtmsRange(double min, double max, double step)
        {
            Min = min;
            Max = max;
            Step = step;
        }

        public double Clamp(double v)
        {
            return Math.Max(Min, Math.Min(Max, v));
        }

        /// <summary>Clamp to the range and round to the nearest supported step.</summary>
        public double Quantize(double v)
        {
            v = Clamp(v);
            if (Step <= 0) return v;
            double steps = Math.Round((v - Min) / Step, MidpointRounding.AwayFromZero);
            return Clamp(Min + steps * Step);
        }
    }

    /// <summary>Decoders for the FTMS characteristics a treadmill sends.</summary>
    public static class FtmsParser
    {
        // Treadmill Data flag bits (FTMS 1.0, section 4.9.1).
        const int MoreData = 1 << 0; // 0 means Instantaneous Speed IS present
        const int AverageSpeed = 1 << 1;
        const int TotalDistance = 1 << 2;
        const int Inclination = 1 << 3;
        const int ElevationGain = 1 << 4;
        const int InstantaneousPace = 1 << 5;
        const int AveragePace = 1 << 6;
        const int ExpendedEnergy = 1 << 7;
        const int HeartRate = 1 << 8;
        const int MetabolicEquivalent = 1 << 9;
        const int ElapsedTime = 1 << 10;
        const int RemainingTime = 1 << 11;
        const int ForceAndPower = 1 << 12;

        public static bool TryParseTreadmillData(byte[] d, out TreadmillDataPacket p)
        {
            p = new TreadmillDataPacket();
            if (d == null || d.Length < 2) return false;
            int flags = d[0] | (d[1] << 8);
            int i = 2;
            try
            {
                if ((flags & MoreData) == 0) p.SpeedKmh = U16(d, ref i) * 0.01;
                if ((flags & AverageSpeed) != 0) p.AverageSpeedKmh = U16(d, ref i) * 0.01;
                if ((flags & TotalDistance) != 0) p.TotalDistanceM = U24(d, ref i);
                if ((flags & Inclination) != 0)
                {
                    int incline = S16(d, ref i);
                    int ramp = S16(d, ref i);
                    if (incline != 0x7FFF) p.InclinePercent = incline * 0.1;
                    if (ramp != 0x7FFF) p.RampAngleDeg = ramp * 0.1;
                }
                if ((flags & ElevationGain) != 0)
                {
                    p.PositiveElevationGainM = U16(d, ref i) * 0.1;
                    p.NegativeElevationGainM = U16(d, ref i) * 0.1;
                }
                if ((flags & InstantaneousPace) != 0) p.PaceKmPerMin = U8(d, ref i) * 0.1;
                if ((flags & AveragePace) != 0) p.AveragePaceKmPerMin = U8(d, ref i) * 0.1;
                if ((flags & ExpendedEnergy) != 0)
                {
                    int total = U16(d, ref i);
                    int perHour = U16(d, ref i);
                    int perMinute = U8(d, ref i);
                    if (total != 0xFFFF) p.TotalEnergyKcal = total;
                    if (perHour != 0xFFFF) p.EnergyPerHourKcal = perHour;
                    if (perMinute != 0xFF) p.EnergyPerMinuteKcal = perMinute;
                }
                if ((flags & HeartRate) != 0) p.HeartRateBpm = U8(d, ref i);
                if ((flags & MetabolicEquivalent) != 0) p.MetabolicEquivalent = U8(d, ref i) * 0.1;
                if ((flags & ElapsedTime) != 0) p.ElapsedTimeS = U16(d, ref i);
                if ((flags & RemainingTime) != 0) p.RemainingTimeS = U16(d, ref i);
                if ((flags & ForceAndPower) != 0)
                {
                    int force = S16(d, ref i);
                    int power = S16(d, ref i);
                    if (force != 0x7FFF) p.ForceOnBeltN = force;
                    if (power != 0x7FFF) p.PowerOutputW = power;
                }
            }
            catch (IndexOutOfRangeException)
            {
                // Packet shorter than its flags claim: keep what was read.
                return false;
            }
            return true;
        }

        /// <summary>Supported Speed Range (0x2AD4): min, max, step in 0.01 km/h.</summary>
        public static bool TryParseSpeedRange(byte[] d, out FtmsRange range)
        {
            range = default(FtmsRange);
            if (d == null || d.Length < 6) return false;
            int i = 0;
            range = new FtmsRange(U16(d, ref i) * 0.01, U16(d, ref i) * 0.01, U16(d, ref i) * 0.01);
            return range.Max > range.Min;
        }

        /// <summary>Supported Inclination Range (0x2AD5): min, max (sint16), step (uint16) in 0.1 %.</summary>
        public static bool TryParseInclinationRange(byte[] d, out FtmsRange range)
        {
            range = default(FtmsRange);
            if (d == null || d.Length < 6) return false;
            int i = 0;
            range = new FtmsRange(S16(d, ref i) * 0.1, S16(d, ref i) * 0.1, U16(d, ref i) * 0.1);
            return range.Max > range.Min;
        }

        static int U8(byte[] d, ref int i)
        {
            return d[i++];
        }

        static int U16(byte[] d, ref int i)
        {
            int v = d[i] | (d[i + 1] << 8);
            i += 2;
            return v;
        }

        static int S16(byte[] d, ref int i)
        {
            return (short)U16(d, ref i);
        }

        static int U24(byte[] d, ref int i)
        {
            int v = d[i] | (d[i + 1] << 8) | (d[i + 2] << 16);
            i += 3;
            return v;
        }
    }
}
