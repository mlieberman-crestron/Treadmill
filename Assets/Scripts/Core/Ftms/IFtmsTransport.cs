using System;

namespace Treadmill.Core.Ftms
{
    public enum TransportState
    {
        Idle,
        Scanning,
        Connecting,
        Ready,
        Disconnected,
        Unavailable,
        Unauthorized,
    }

    /// <summary>
    /// The byte-level link to one FTMS treadmill. Implemented by the iOS
    /// CoreBluetooth bridge and by <see cref="SimulatedFtmsDevice"/>, so the
    /// rest of the app runs the same code path with or without hardware.
    /// </summary>
    public interface IFtmsTransport
    {
        /// <summary>New state plus a detail string (device name or reason).</summary>
        event Action<TransportState, string> StateChanged;

        /// <summary>A notification, indication or read result: 16-bit characteristic UUID and value.</summary>
        event Action<ushort, byte[]> CharacteristicUpdated;

        bool IsSimulated { get; }

        /// <summary>Find the first FTMS treadmill and connect to it.</summary>
        void Connect();

        void Disconnect();

        /// <summary>Write to the Fitness Machine Control Point (0x2AD9).</summary>
        void WriteControlPoint(byte[] data);

        void Tick(double dt);
    }
}
