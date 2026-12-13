using System.Runtime.InteropServices;
using Treadmill.Core.Ftms;
using Treadmill.Core.Workout;

namespace Treadmill.App.Ble
{
    /// <summary>
    /// Bluetooth heart-rate strap (service 0x180D) on iPad/iPhone. A second link
    /// that runs beside the treadmill connection; the native side is the TMHeart
    /// class in Assets/Plugins/iOS/TreadmillBle.mm.
    /// </summary>
    public sealed class IosHeartStrap
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void TMHeart_Connect(string receiverObject);
        [DllImport("__Internal")] static extern void TMHeart_Disconnect();
#endif

        readonly HeartRateSource source;

        public TransportState State { get; private set; }
        public string DeviceName { get; private set; }

        public IosHeartStrap(HeartRateSource source)
        {
            this.source = source;
            DeviceName = "";
        }

        /// <summary>Start looking for a strap and keep the link up from then on.</summary>
        public void Connect()
        {
            BleReceiver.Get().Heart = this;
#if UNITY_IOS && !UNITY_EDITOR
            TMHeart_Connect(BleReceiver.ObjectName);
#else
            State = TransportState.Unavailable;
#endif
        }

        public void Disconnect()
        {
#if UNITY_IOS && !UNITY_EDITOR
            TMHeart_Disconnect();
#endif
        }

        // Native message: "state" or "state|detail".
        internal void HandleState(string message)
        {
            string name = message, detail = "";
            int bar = message.IndexOf('|');
            if (bar >= 0)
            {
                name = message.Substring(0, bar);
                detail = message.Substring(bar + 1);
            }
            switch (name)
            {
                case "scanning": State = TransportState.Scanning; break;
                case "connecting": State = TransportState.Connecting; DeviceName = detail; break;
                case "ready": State = TransportState.Ready; DeviceName = detail; break;
                case "disconnected": State = TransportState.Disconnected; source.OnStrapLost(); break;
                case "unauthorized": State = TransportState.Unauthorized; break;
                case "unavailable": State = TransportState.Unavailable; break;
            }
        }

        // Native message: hex bytes of one Heart Rate Measurement.
        internal void HandleData(string message)
        {
            source.OnStrapMeasurement(Hex.FromHex(message));
        }
    }
}
