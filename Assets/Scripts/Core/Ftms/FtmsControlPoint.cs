using System;

namespace Treadmill.Core.Ftms
{
    public enum FtmsOpCode : byte
    {
        RequestControl = 0x00,
        Reset = 0x01,
        SetTargetSpeed = 0x02,
        SetTargetInclination = 0x03,
        StartOrResume = 0x07,
        StopOrPause = 0x08,
        ResponseCode = 0x80,
    }

    public enum FtmsResult : byte
    {
        /// <summary>Not in the FTMS spec. The Spirit XT385 answers Set Target Inclination with this while the deck is still moving, then with Success.</summary>
        AcceptedPending = 0x00,
        Success = 0x01,
        OpCodeNotSupported = 0x02,
        InvalidParameter = 0x03,
        OperationFailed = 0x04,
        ControlNotPermitted = 0x05,
    }

    /// <summary>
    /// Encoders for Fitness Machine Control Point (0x2AD9) commands.
    /// The app deliberately has no "start belt" helper: the belt is only ever
    /// started by the person on the treadmill.
    /// </summary>
    public static class FtmsControlPoint
    {
        public static byte[] RequestControl()
        {
            return new byte[] { (byte)FtmsOpCode.RequestControl };
        }

        /// <summary>Set Target Inclination, sint16 in 0.1 % units. 5.0 % encodes as 03 32 00.</summary>
        public static byte[] SetTargetInclination(double percent)
        {
            short v = (short)Math.Round(percent * 10.0, MidpointRounding.AwayFromZero);
            return new byte[] { (byte)FtmsOpCode.SetTargetInclination, (byte)(v & 0xFF), (byte)((v >> 8) & 0xFF) };
        }

        /// <summary>Set Target Speed, uint16 in 0.01 km/h units. The Spirit XT385 accepts this but ignores it.</summary>
        public static byte[] SetTargetSpeed(double kmh)
        {
            ushort v = (ushort)Math.Round(Math.Max(0, kmh) * 100.0, MidpointRounding.AwayFromZero);
            return new byte[] { (byte)FtmsOpCode.SetTargetSpeed, (byte)(v & 0xFF), (byte)((v >> 8) & 0xFF) };
        }

        /// <summary>Control point indication: 0x80, request op code, result code.</summary>
        public static bool TryParseResponse(byte[] d, out byte requestOpCode, out FtmsResult result)
        {
            requestOpCode = 0;
            result = FtmsResult.OperationFailed;
            if (d == null || d.Length < 3 || d[0] != (byte)FtmsOpCode.ResponseCode) return false;
            requestOpCode = d[1];
            result = (FtmsResult)d[2];
            return true;
        }
    }

    public enum FtmsStatusKind
    {
        Unknown,
        Reset,
        StoppedByUser,
        PausedByUser,
        StoppedBySafetyKey,
        StartedOrResumed,
        TargetSpeedChanged,
        TargetInclineChanged,
        ControlPermissionLost,
    }

    public struct FtmsStatusEvent
    {
        public FtmsStatusKind Kind;

        /// <summary>km/h for TargetSpeedChanged, percent for TargetInclineChanged.</summary>
        public double Value;

        public byte RawOpCode;
    }

    /// <summary>Decoder for Fitness Machine Status (0x2ADA) notifications.</summary>
    public static class FtmsStatusParser
    {
        public static bool TryParse(byte[] d, out FtmsStatusEvent e)
        {
            e = new FtmsStatusEvent();
            if (d == null || d.Length < 1) return false;
            e.RawOpCode = d[0];
            switch (d[0])
            {
                case 0x01:
                    e.Kind = FtmsStatusKind.Reset;
                    break;
                case 0x02:
                    e.Kind = d.Length >= 2 && d[1] == 0x02 ? FtmsStatusKind.PausedByUser : FtmsStatusKind.StoppedByUser;
                    break;
                case 0x03:
                    e.Kind = FtmsStatusKind.StoppedBySafetyKey;
                    break;
                case 0x04:
                    e.Kind = FtmsStatusKind.StartedOrResumed;
                    break;
                case 0x05:
                    e.Kind = FtmsStatusKind.TargetSpeedChanged;
                    if (d.Length >= 3) e.Value = (d[1] | (d[2] << 8)) * 0.01;
                    break;
                case 0x06:
                    e.Kind = FtmsStatusKind.TargetInclineChanged;
                    if (d.Length >= 3) e.Value = (short)(d[1] | (d[2] << 8)) * 0.1;
                    break;
                case 0xFF:
                    e.Kind = FtmsStatusKind.ControlPermissionLost;
                    break;
                default:
                    e.Kind = FtmsStatusKind.Unknown;
                    break;
            }
            return true;
        }
    }

    public static class Hex
    {
        public static string ToHex(byte[] d)
        {
            if (d == null) return "";
            var c = new char[d.Length * 2];
            const string digits = "0123456789ABCDEF";
            for (int i = 0; i < d.Length; i++)
            {
                c[i * 2] = digits[d[i] >> 4];
                c[i * 2 + 1] = digits[d[i] & 0xF];
            }
            return new string(c);
        }

        public static byte[] FromHex(string s)
        {
            if (string.IsNullOrEmpty(s)) return new byte[0];
            var d = new byte[s.Length / 2];
            for (int i = 0; i < d.Length; i++)
            {
                d[i] = (byte)((Nibble(s[i * 2]) << 4) | Nibble(s[i * 2 + 1]));
            }
            return d;
        }

        static int Nibble(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return 0;
        }
    }
}
