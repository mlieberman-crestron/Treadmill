using Treadmill.App.Ble;
using Treadmill.App.UI;
using Treadmill.App.World;
using Treadmill.Core.Ftms;
using Treadmill.Core.Routes;
using Treadmill.Core.Workout;
using UnityEngine;

namespace Treadmill.App
{
    public enum AppScreen
    {
        Menu,
        Hiking,
        Summary,
    }

    /// <summary>Owns the treadmill link, the workout and the world, and ties them together each frame.</summary>
    public sealed class AppController : MonoBehaviour
    {
        /// <summary>BLE name of Mitch's Spirit treadmill, used as a fallback match while scanning.</summary>
        const string TreadmillNameHint = "XT385";

        /// <summary>How far ahead to read the trail grade, to cover the deck's lag.</summary>
        const double InclineLeadSeconds = 4.0;

        public AppScreen Screen { get; private set; }
        public RouteProfile Route { get; private set; }
        public FtmsTreadmill Treadmill { get; private set; }
        public SimulatedFtmsDevice Simulator { get; private set; }
        public WorkoutSession Session { get; private set; }
        public InclineController Incline { get; private set; }
        public PaceCue Cue { get; private set; }

        public bool Imperial = true;

        /// <summary>Pace level 1 to 9: sets the speed range of each effort band. See <see cref="PaceLevels"/>.</summary>
        public int PaceLevel = PaceLevels.Default;
        public int MaxHeartRate = 180;

        /// <summary>Simulator only: multiplies how fast the hike passes, for quick testing.</summary>
        public int FastForward = 1;

        /// <summary>Seconds spent scanning or connecting, for the "still looking" hint.</summary>
        public float ConnectingFor { get; private set; }

        /// <summary>Smoothed belt speed used for movement and the speed tile.</summary>
        public double DisplaySpeedKmh { get; private set; }

        /// <summary>What the deck is being asked to do right now, for the incline tile.</summary>
        public double TargetInclinePercent { get; private set; }

        TrailWorld world;
        CameraRig rig;
        double clock;

        void Awake()
        {
            Application.targetFrameRate = 60;
            UnityEngine.Screen.sleepTimeout = SleepTimeout.NeverSleep;
            QualitySettings.antiAliasing = 4;

            Route = RouteLibrary.EagleRidge();
            Incline = new InclineController();
            Session = new WorkoutSession(Route);
            world = new TrailWorld(Route);
            rig = new CameraRig(world.Geometry);
            rig.Update(0, 0, 0);
            world.FollowCamera(rig.Position);
            gameObject.AddComponent<Hud>().Init(this);
        }

        public void ConnectRealTreadmill()
        {
            Use(new IosBleTransport(TreadmillNameHint));
        }

        public void ConnectSimulator()
        {
            Simulator = new SimulatedFtmsDevice();
            Use(Simulator);
        }

        void Use(IFtmsTransport transport)
        {
            if (Treadmill != null) Treadmill.Disconnect();
            if (!transport.IsSimulated) Simulator = null;
            FastForward = 1;
            ConnectingFor = 0;
            Treadmill = new FtmsTreadmill(transport);
            Treadmill.MachineStatus += OnMachineStatus;
            Treadmill.CommandResult += OnCommandResult;
            Treadmill.Connect();
        }

        public void DisconnectTreadmill()
        {
            if (Treadmill != null) Treadmill.Disconnect();
            Treadmill = null;
            Simulator = null;
        }

        public void StartHike()
        {
            Session = new WorkoutSession(Route);
            Incline.Resume();
            Screen = AppScreen.Hiking;
        }

        public void EndHike()
        {
            Screen = AppScreen.Summary;
        }

        public void BackToMenu()
        {
            Session = new WorkoutSession(Route);
            Screen = AppScreen.Menu;
        }

        void OnMachineStatus(FtmsStatusEvent e)
        {
            if (e.Kind == FtmsStatusKind.TargetInclineChanged) Incline.OnTreadmillTargetChanged(e.Value);
            if (e.Kind == FtmsStatusKind.ControlPermissionLost || e.Kind == FtmsStatusKind.Reset) Incline.Forget();
            // After a pause or stop the deck may have dropped, so send the incline afresh once the belt runs again.
            if (e.Kind == FtmsStatusKind.StartedOrResumed || e.Kind == FtmsStatusKind.PausedByUser || e.Kind == FtmsStatusKind.StoppedByUser) Incline.Forget();
        }

        void OnCommandResult(byte opCode, FtmsResult result)
        {
            // Only "control not permitted" is worth an immediate retry (the client re-requests
            // control first). The XT385 answers 00 while the deck is moving and 01 when it
            // arrives, and re-sending on every 00 just floods it with the same command.
            if (opCode == (byte)FtmsOpCode.SetTargetInclination && result == FtmsResult.ControlNotPermitted) Incline.Forget();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            clock += dt;

            double speed = 0, incline = 0;
            if (Treadmill != null)
            {
                Treadmill.Tick(dt);
                speed = Treadmill.EffectiveSpeedKmh;
                incline = Treadmill.InclinePercent;
                if (Treadmill.IsReady) ConnectingFor = 0;
                else ConnectingFor += dt;
                if (!Treadmill.IsReady) Incline.Forget();
            }
            DisplaySpeedKmh += (speed - DisplaySpeedKmh) * (1 - Mathf.Exp(-5f * dt));
            if (DisplaySpeedKmh < 0.02 && speed <= 0) DisplaySpeedKmh = 0;

            double routeGrade = 0;
            if (Screen == AppScreen.Hiking)
            {
                int energy = Treadmill != null && Treadmill.HasEnergy ? Treadmill.TotalEnergyKcal : -1;
                int heart = Treadmill != null && Treadmill.IsReady && Treadmill.SecondsSinceData < 5 ? Treadmill.HeartRateBpm : 0;
                Session.Update(dt * FastForward, DisplaySpeedKmh, incline, energy, heart, MaxHeartRate);
                double lead = DisplaySpeedKmh / 3.6 * InclineLeadSeconds * FastForward;
                routeGrade = Route.GradePercentAt(Session.DistanceM + lead);
                Cue = PaceCoach.CueFor(Route, Session.DistanceM, speed, PaceLevel);
                if (Session.Finished) Screen = AppScreen.Summary;
            }

            // On the menu and the summary the trail grade is zero, so a deck left
            // raised is lowered again while the belt is still moving.
            if (Treadmill != null && Treadmill.IsReady)
            {
                TargetInclinePercent = Incline.IsDriving ? Incline.TargetFor(routeGrade, Treadmill.InclineRange) : incline;
                if (Screen != AppScreen.Menu)
                {
                    double? command = Incline.Update(clock, routeGrade, speed, incline, Treadmill.InclineRange);
                    if (command.HasValue) Treadmill.SetTargetInclination(command.Value);
                }
            }

            rig.Update((float)Session.DistanceM, (float)DisplaySpeedKmh * (Screen == AppScreen.Hiking ? FastForward : 0), dt);
            world.FollowCamera(rig.Position);
        }

        void OnDestroy()
        {
            if (Treadmill != null) Treadmill.Disconnect();
        }
    }
}
