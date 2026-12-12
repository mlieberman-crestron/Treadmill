namespace Treadmill.Core.Ftms
{
    /// <summary>16-bit Bluetooth SIG UUIDs for the Fitness Machine Service (FTMS).</summary>
    public static class FtmsUuids
    {
        public const ushort Service = 0x1826;
        public const ushort Feature = 0x2ACC;
        public const ushort TreadmillData = 0x2ACD;
        public const ushort TrainingStatus = 0x2AD3;
        public const ushort SupportedSpeedRange = 0x2AD4;
        public const ushort SupportedInclinationRange = 0x2AD5;
        public const ushort ControlPoint = 0x2AD9;
        public const ushort Status = 0x2ADA;
    }
}
