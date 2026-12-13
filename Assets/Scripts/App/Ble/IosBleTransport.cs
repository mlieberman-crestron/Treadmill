using System;
using System.Runtime.InteropServices;
using Treadmill.Core.Ftms;
using UnityEngine;

namespace Treadmill.App.Ble
{
    /// <summary>
    /// Real Bluetooth link on iPad/iPhone, backed by the CoreBluetooth plugin in
    /// Assets/Plugins/iOS/TreadmillBle.mm. The native side scans for a Fitness
    /// Machine (0x1826), connects, subscribes, and reports back through
    /// UnitySendMessage to the receiver object created here.
    /// </summary>
    public sealed class IosBleTransport : IFtmsTransport
    {
        const string ReceiverName = BleReceiver.ObjectName;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void TMBle_Init(string receiverObject, string nameHint);
        [DllImport("__Internal")] static extern void TMBle_Connect();
        [DllImport("__Internal")] static extern void TMBle_Disconnect();
        [DllImport("__Internal")] static extern void TMBle_WriteControlPoint(string hex);
#endif

        public event Action<TransportState, string> StateChanged;
        public event Action<ushort, byte[]> CharacteristicUpdated;

        public bool IsSimulated { get { return false; } }

        /// <summary>True on a real iOS device build, the only place Bluetooth is wired up so far.</summary>
        public static bool IsSupported
        {
            get
            {
#if UNITY_IOS && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        /// <param name="nameHint">Also accept a device whose name contains this, even if it does not advertise FTMS.</param>
        public IosBleTransport(string nameHint)
        {
            BleReceiver.Get().Owner = this;
#if UNITY_IOS && !UNITY_EDITOR
            TMBle_Init(ReceiverName, nameHint ?? "");
#endif
        }

        public void Connect()
        {
#if UNITY_IOS && !UNITY_EDITOR
            TMBle_Connect();
#else
            Raise(TransportState.Unavailable, "Bluetooth is only available in the iPad build");
#endif
        }

        public void Disconnect()
        {
#if UNITY_IOS && !UNITY_EDITOR
            TMBle_Disconnect();
#endif
        }

        public void WriteControlPoint(byte[] data)
        {
#if UNITY_IOS && !UNITY_EDITOR
            TMBle_WriteControlPoint(Hex.ToHex(data));
#endif
        }

        public void Tick(double dt)
        {
        }

        void Raise(TransportState state, string detail)
        {
            var h = StateChanged;
            if (h != null) h(state, detail);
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
                case "scanning": Raise(TransportState.Scanning, detail); break;
                case "connecting": Raise(TransportState.Connecting, detail); break;
                case "ready": Raise(TransportState.Ready, detail); break;
                case "disconnected": Raise(TransportState.Disconnected, detail); break;
                case "unauthorized": Raise(TransportState.Unauthorized, detail); break;
                case "unavailable": Raise(TransportState.Unavailable, detail); break;
            }
        }

        // Native message: "2ACD|9C04E301...".
        internal void HandleData(string message)
        {
            int bar = message.IndexOf('|');
            if (bar != 4) return;
            ushort uuid;
            if (!ushort.TryParse(message.Substring(0, 4), System.Globalization.NumberStyles.HexNumber, null, out uuid)) return;
            var h = CharacteristicUpdated;
            if (h != null) h(uuid, Hex.FromHex(message.Substring(5)));
        }
    }

    /// <summary>Target of UnitySendMessage calls from the native plugin.</summary>
    public sealed class BleReceiver : MonoBehaviour
    {
        public const string ObjectName = "TreadmillBleReceiver";

        public IosBleTransport Owner;
        public IosHeartStrap Heart;

        /// <summary>The one receiver object, created on first use.</summary>
        public static BleReceiver Get()
        {
            var go = GameObject.Find(ObjectName);
            if (go == null)
            {
                go = new GameObject(ObjectName);
                DontDestroyOnLoad(go);
                go.AddComponent<BleReceiver>();
            }
            return go.GetComponent<BleReceiver>();
        }

        [UnityEngine.Scripting.Preserve]
        public void OnHeartState(string message)
        {
            if (Heart != null) Heart.HandleState(message);
        }

        [UnityEngine.Scripting.Preserve]
        public void OnHeartData(string message)
        {
            if (Heart != null) Heart.HandleData(message);
        }

        [UnityEngine.Scripting.Preserve]
        public void OnBleState(string message)
        {
            if (Owner != null) Owner.HandleState(message);
        }

        [UnityEngine.Scripting.Preserve]
        public void OnBleData(string message)
        {
            if (Owner != null) Owner.HandleData(message);
        }
    }
}
