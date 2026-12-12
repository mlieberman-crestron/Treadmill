namespace Treadmill.Core.Ftms
{
    /// <summary>
    /// One Treadmill Data (0x2ACD) notification. A field is null when the
    /// treadmill left it out of this packet (the spec lets a machine split
    /// its data across several notifications).
    /// </summary>
    public struct TreadmillDataPacket
    {
        public double? SpeedKmh;
        public double? AverageSpeedKmh;
        public double? TotalDistanceM;
        public double? InclinePercent;
        public double? RampAngleDeg;
        public double? PositiveElevationGainM;
        public double? NegativeElevationGainM;
        public double? PaceKmPerMin;
        public double? AveragePaceKmPerMin;
        public int? TotalEnergyKcal;
        public int? EnergyPerHourKcal;
        public int? EnergyPerMinuteKcal;
        public int? HeartRateBpm;
        public double? MetabolicEquivalent;
        public int? ElapsedTimeS;
        public int? RemainingTimeS;
        public int? ForceOnBeltN;
        public int? PowerOutputW;
    }
}
