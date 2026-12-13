namespace Treadmill.Core.Workout
{
    /// <summary>
    /// Parser for the Bluetooth Heart Rate Measurement characteristic (0x2A37)
    /// that chest straps and arm bands notify about once a second.
    /// </summary>
    public static class HeartRateMeasurement
    {
        public const ushort ServiceUuid = 0x180D;
        public const ushort CharacteristicUuid = 0x2A37;

        /// <summary>
        /// Returns beats per minute, or 0 when the packet is malformed or the
        /// strap says it has lost skin contact (its number is then meaningless).
        /// </summary>
        public static int ParseBpm(byte[] data)
        {
            if (data == null || data.Length < 2) return 0;
            int flags = data[0];
            bool wide = (flags & 0x01) != 0;
            int contact = (flags >> 1) & 0x03; // 2 = sensor has contact detection and reports none
            if (contact == 2) return 0;
            if (wide)
            {
                if (data.Length < 3) return 0;
                int bpm = data[1] | (data[2] << 8);
                return bpm > 300 ? 0 : bpm;
            }
            return data[1];
        }
    }

    /// <summary>
    /// Picks the heart rate to trust: a strap connected straight to the app
    /// beats the treadmill's own number, which on most consoles comes from the
    /// hand grips and is only there while you hold them.
    /// </summary>
    public sealed class HeartRateSource
    {
        /// <summary>A strap reading older than this is treated as gone.</summary>
        public const double StaleAfterS = 5.0;

        int strapBpm;
        double strapAge = double.MaxValue;

        public void OnStrapMeasurement(byte[] data)
        {
            strapBpm = HeartRateMeasurement.ParseBpm(data);
            strapAge = 0;
        }

        public void OnStrapLost()
        {
            strapBpm = 0;
            strapAge = double.MaxValue;
        }

        public void Tick(double dt)
        {
            if (strapAge < double.MaxValue) strapAge += dt;
        }

        /// <summary>True while the strap is sending fresh packets, with or without skin contact.</summary>
        public bool StrapLive { get { return strapAge <= StaleAfterS; } }

        public int StrapBpm { get { return StrapLive ? strapBpm : 0; } }

        /// <summary>
        /// The rate to show and record. While a strap is live the treadmill's
        /// number is ignored even if the strap reads 0, so the two sources are
        /// never mixed within one stretch of a workout.
        /// </summary>
        public int Best(int treadmillBpm)
        {
            return StrapLive ? strapBpm : (treadmillBpm > 0 ? treadmillBpm : 0);
        }
    }
}
