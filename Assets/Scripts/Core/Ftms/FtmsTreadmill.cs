using System;
using System.Collections.Generic;

namespace Treadmill.Core.Ftms
{
    /// <summary>
    /// FTMS client for one treadmill: keeps the latest live values, and sends
    /// control point commands one at a time (the spec requires waiting for the
    /// indication before the next command).
    /// </summary>
    public sealed class FtmsTreadmill
    {
        // The Spirit XT385 does not always confirm Set Target Inclination promptly (it may
        // stay silent, or answer 00 until the deck arrives), so an unanswered command is
        // normal there and must not hold the queue for long.
        const double CommandTimeoutS = 2.0;
        const int MaxLogLines = 60;

        readonly IFtmsTransport transport;
        readonly List<byte[]> queue = new List<byte[]>();
        byte[] inFlight;
        double inFlightAge;
        double clock;
        double lastDataAt = -1;

        public FtmsTreadmill(IFtmsTransport transport)
        {
            this.transport = transport;
            // Defaults measured on the Spirit XT385; replaced if the machine reports its own.
            SpeedRange = new FtmsRange(0.5, 20.0, 0.1);
            InclineRange = new FtmsRange(0.0, 15.0, 0.5);
            transport.StateChanged += OnState;
            transport.CharacteristicUpdated += OnCharacteristic;
        }

        public IFtmsTransport Transport { get { return transport; } }
        public TransportState State { get; private set; }
        public string StateDetail { get; private set; }
        public string DeviceName { get; private set; }
        public bool IsReady { get { return State == TransportState.Ready; } }

        public double SpeedKmh { get; private set; }
        public double InclinePercent { get; private set; }
        public double TotalDistanceM { get; private set; }
        public double ElevationGainM { get; private set; }
        public int TotalEnergyKcal { get; private set; }
        public int ElapsedTimeS { get; private set; }
        public int HeartRateBpm { get; private set; }
        public bool HasEnergy { get; private set; }
        public bool HasTotalDistance { get; private set; }
        public bool HasHeartRate { get { return HeartRateBpm > 0; } }

        public FtmsRange SpeedRange { get; private set; }
        public FtmsRange InclineRange { get; private set; }

        /// <summary>True once the treadmill has answered Request Control with success.</summary>
        public bool HasControl { get; private set; }

        /// <summary>Seconds since the last Treadmill Data packet, or a large number if none yet.</summary>
        public double SecondsSinceData { get { return lastDataAt < 0 ? 9999 : clock - lastDataAt; } }

        /// <summary>Live speed, or zero when the data has gone stale.</summary>
        public double EffectiveSpeedKmh { get { return IsReady && SecondsSinceData < 5 ? SpeedKmh : 0; } }

        public bool BeltRunning { get { return EffectiveSpeedKmh >= 0.1; } }

        /// <summary>Newest last. Raw traffic for the on-screen log.</summary>
        public readonly List<string> Log = new List<string>();

        public event Action<FtmsStatusEvent> MachineStatus;
        public event Action<byte, FtmsResult> CommandResult;

        public void Connect()
        {
            transport.Connect();
        }

        public void Disconnect()
        {
            transport.Disconnect();
        }

        public void Tick(double dt)
        {
            clock += dt;
            transport.Tick(dt);
            if (inFlight != null)
            {
                inFlightAge += dt;
                if (inFlightAge > CommandTimeoutS)
                {
                    AddLog("   (no confirmation for " + Hex.ToHex(inFlight) + ")");
                    inFlight = null;
                }
            }
            Pump();
        }

        /// <summary>
        /// Ask the deck to move to this incline. Requests control first when needed.
        /// A newer incline request replaces an older one still waiting in the queue.
        /// </summary>
        public void SetTargetInclination(double percent)
        {
            if (!IsReady) return;
            percent = InclineRange.Quantize(percent);
            queue.RemoveAll(c => c[0] == (byte)FtmsOpCode.SetTargetInclination);
            if (!HasControl && !queue.Exists(c => c[0] == (byte)FtmsOpCode.RequestControl)
                && !(inFlight != null && inFlight[0] == (byte)FtmsOpCode.RequestControl))
            {
                queue.Insert(0, FtmsControlPoint.RequestControl());
            }
            queue.Add(FtmsControlPoint.SetTargetInclination(percent));
            Pump();
        }

        void Pump()
        {
            if (inFlight != null || queue.Count == 0 || !IsReady) return;
            inFlight = queue[0];
            queue.RemoveAt(0);
            inFlightAge = 0;
            AddLog("-> 2AD9 " + Hex.ToHex(inFlight));
            transport.WriteControlPoint(inFlight);
        }

        void OnState(TransportState state, string detail)
        {
            State = state;
            StateDetail = detail;
            if (state == TransportState.Connecting || state == TransportState.Ready)
            {
                if (!string.IsNullOrEmpty(detail)) DeviceName = detail;
            }
            if (state != TransportState.Ready)
            {
                HasControl = false;
                queue.Clear();
                inFlight = null;
            }
            AddLog("state " + state + (string.IsNullOrEmpty(detail) ? "" : " " + detail));
        }

        void OnCharacteristic(ushort uuid, byte[] data)
        {
            switch (uuid)
            {
                case FtmsUuids.TreadmillData:
                    TreadmillDataPacket p;
                    FtmsParser.TryParseTreadmillData(data, out p);
                    Apply(p);
                    break;
                case FtmsUuids.ControlPoint:
                    AddLog("<- 2AD9 " + Hex.ToHex(data));
                    OnControlPoint(data);
                    break;
                case FtmsUuids.Status:
                    AddLog("<- 2ADA " + Hex.ToHex(data));
                    FtmsStatusEvent e;
                    if (FtmsStatusParser.TryParse(data, out e))
                    {
                        if (e.Kind == FtmsStatusKind.ControlPermissionLost || e.Kind == FtmsStatusKind.Reset) HasControl = false;
                        var h = MachineStatus;
                        if (h != null) h(e);
                    }
                    break;
                case FtmsUuids.SupportedSpeedRange:
                    FtmsRange sr;
                    if (FtmsParser.TryParseSpeedRange(data, out sr)) SpeedRange = sr;
                    AddLog("<- 2AD4 " + Hex.ToHex(data));
                    break;
                case FtmsUuids.SupportedInclinationRange:
                    FtmsRange ir;
                    if (FtmsParser.TryParseInclinationRange(data, out ir)) InclineRange = ir;
                    AddLog("<- 2AD5 " + Hex.ToHex(data));
                    break;
            }
        }

        void Apply(TreadmillDataPacket p)
        {
            lastDataAt = clock;
            if (p.SpeedKmh.HasValue) SpeedKmh = p.SpeedKmh.Value;
            if (p.InclinePercent.HasValue) InclinePercent = p.InclinePercent.Value;
            if (p.TotalDistanceM.HasValue)
            {
                TotalDistanceM = p.TotalDistanceM.Value;
                HasTotalDistance = true;
            }
            if (p.PositiveElevationGainM.HasValue) ElevationGainM = p.PositiveElevationGainM.Value;
            if (p.TotalEnergyKcal.HasValue)
            {
                TotalEnergyKcal = p.TotalEnergyKcal.Value;
                HasEnergy = true;
            }
            if (p.ElapsedTimeS.HasValue) ElapsedTimeS = p.ElapsedTimeS.Value;
            if (p.HeartRateBpm.HasValue) HeartRateBpm = p.HeartRateBpm.Value;
        }

        void OnControlPoint(byte[] data)
        {
            byte op;
            FtmsResult result;
            if (!FtmsControlPoint.TryParseResponse(data, out op, out result)) return;
            if (inFlight != null && inFlight[0] == op) inFlight = null;
            if (op == (byte)FtmsOpCode.RequestControl) HasControl = result == FtmsResult.Success;
            if (result == FtmsResult.ControlNotPermitted) HasControl = false;
            var h = CommandResult;
            if (h != null) h(op, result);
            Pump();
        }

        void AddLog(string line)
        {
            Log.Add(FormatClock(clock) + " " + line);
            if (Log.Count > MaxLogLines) Log.RemoveAt(0);
        }

        static string FormatClock(double t)
        {
            int s = (int)t;
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }
    }
}
