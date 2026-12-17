using Treadmill.App.Audio;
using Treadmill.App.Ble;
using Treadmill.App.UI;
using Treadmill.App.World;
using Treadmill.Core.Ftms;
using Treadmill.Core.Profiles;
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
        History,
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

        /// <summary>Everyone who hikes on this iPad, with their settings and saved hikes.</summary>
        public ProfileBook Profiles { get; private set; }

        /// <summary>The hiker whose settings are in use and whose hikes are saved.</summary>
        public UserProfile User { get { return Profiles.Active; } }

        public bool Imperial { get; private set; }

        /// <summary>Pace level 1 to 9: sets the speed range of each effort band. See <see cref="PaceLevels"/>.</summary>
        public int PaceLevel { get; private set; }
        public int MaxHeartRate { get; private set; }

        /// <summary>The hike just saved to the hiker's history, or null (too short to keep).</summary>
        public HikeRecord LastSaved { get; private set; }

        /// <summary>True when <see cref="LastSaved"/> is the hiker's fastest finish of that trail.</summary>
        public bool LastWasBest { get; private set; }

        System.DateTime hikeStartedLocal;

        /// <summary>Chooses between a strap linked to the app and the treadmill's own heart rate.</summary>
        public HeartRateSource Heart { get; private set; }

        /// <summary>The Bluetooth strap link, or null where Bluetooth is not available (editor).</summary>
        public IosHeartStrap Strap { get; private set; }

        /// <summary>Heart rate shown and recorded right now, or 0 when there is none.</summary>
        public int HeartRateBpm { get; private set; }

        /// <summary>True if any of this hike's heart rate came from the strap.</summary>
        public bool HikeUsedStrap { get; private set; }

        /// <summary>Body weight for the energy estimate.</summary>
        public double WeightKg { get; private set; }

        public void SetWeightKg(double kg)
        {
            User.WeightKg = kg;
            SaveUser();
        }

        public void SetImperial(bool imperial)
        {
            User.Imperial = imperial;
            SaveUser();
        }

        public void SetPaceLevel(int level)
        {
            User.PaceLevel = level;
            SaveUser();
        }

        public void SetInclineStrength(double share)
        {
            User.InclineStrength = share;
            SaveUser();
        }

        public void SetMaxIncline(double percent)
        {
            User.MaxInclinePercent = percent;
            SaveUser();
        }

        /// <summary>Menu only: makes another hiker the active one and loads their settings.</summary>
        public void SwitchUser(string id)
        {
            if (Screen != AppScreen.Menu || !Profiles.Select(id)) return;
            highHeartFor = 0;
            SaveUser();
        }

        /// <summary>Menu only: adds a hiker and makes them active.</summary>
        public void AddUser()
        {
            if (Screen != AppScreen.Menu) return;
            UserProfile p = Profiles.Add("");
            if (p == null) return;
            Profiles.Select(p.Id);
            SaveUser();
        }

        public void RenameUser(string name)
        {
            User.Name = UserProfile.CleanName(name, User.Name);
            SaveUser();
        }

        /// <summary>The active hiker's heart zones (their own, or from their maximum).</summary>
        public HeartZoneSet Zones { get; private set; }

        public void SetCustomZones(bool on)
        {
            User.CustomZones = on;
            SaveUser();
        }

        /// <summary>Moves the start of one of the hiker's own zones (1 to 5) by some bpm.</summary>
        public void AdjustZone(int zone, int delta)
        {
            User.ZoneStartBpm = HeartZoneSet.Adjust(User.Zones.Starts, zone, delta);
            User.CustomZones = true;
            SaveUser();
        }

        /// <summary>Back to 50 to 90 % of the maximum heart rate.</summary>
        public void ResetZones()
        {
            User.ZoneStartBpm = HeartZoneSet.FromMax(User.MaxHeartRate).Starts;
            User.CustomZones = false;
            SaveUser();
        }

        /// <summary>From the menu or a hike's summary: the hiker's past hikes, graphs and heart zones.</summary>
        public void OpenHistory()
        {
            if (Screen == AppScreen.Summary) BackToMenu();
            if (Screen == AppScreen.Menu) Screen = AppScreen.History;
        }

        public void CloseHistory()
        {
            if (Screen == AppScreen.History) Screen = AppScreen.Menu;
        }

        /// <summary>Removes one of the active hiker's saved hikes.</summary>
        public void DeleteHike(HikeRecord hike)
        {
            if (User.Hikes.Remove(hike)) ProfileStore.Save(Profiles);
        }

        /// <summary>Gives a hike saved under the wrong hiker to the right one (kept in date order).</summary>
        public void MoveHike(HikeRecord hike, string toId)
        {
            UserProfile to = Profiles.ById(toId);
            if (to == null || to == User || !User.Hikes.Remove(hike)) return;
            int at = to.Hikes.Count;
            while (at > 0 && string.CompareOrdinal(to.Hikes[at - 1].StartedUtc, hike.StartedUtc) > 0) at--;
            to.Hikes.Insert(at, hike);
            ProfileStore.Save(Profiles);
        }

        WorkoutSession NewSession()
        {
            return new WorkoutSession(Route) { WeightKg = WeightKg, Zones = Zones };
        }

        /// <summary>Clamps the active hiker's settings, copies them into the running app and saves.</summary>
        void SaveUser()
        {
            ApplyUser();
            ProfileStore.Save(Profiles);
        }

        void ApplyUser()
        {
            UserProfile u = User;
            u.Sanitize();
            Imperial = u.Imperial;
            PaceLevel = u.PaceLevel;
            MaxHeartRate = u.MaxHeartRate;
            WeightKg = u.WeightKg;
            Incline.DifficultyScale = u.InclineStrength;
            Incline.MaxInclinePercent = u.MaxInclinePercent;
            Zones = u.Zones;
            if (Session != null)
            {
                Session.WeightKg = WeightKg;
                Session.Zones = Zones;
            }
        }

        const float HighHeartAfterSeconds = 10f;
        float highHeartFor;

        /// <summary>True once the heart rate has stayed in zone 5 (90 % of maximum, or the hiker's own zone 5) for ten seconds.</summary>
        public bool HeartRateHigh { get { return highHeartFor >= HighHeartAfterSeconds; } }

        public void SetMaxHeartRate(int bpm)
        {
            User.MaxHeartRate = bpm;
            SaveUser();
        }

        /// <summary>Simulator only: multiplies how fast the hike passes, for quick testing.</summary>
        public int FastForward = 1;

        /// <summary>Seconds spent scanning or connecting, for the "still looking" hint.</summary>
        public float ConnectingFor { get; private set; }

        /// <summary>Smoothed belt speed used for movement and the speed tile.</summary>
        public double DisplaySpeedKmh { get; private set; }

        /// <summary>What the deck is being asked to do right now, for the incline tile.</summary>
        public double TargetInclinePercent { get; private set; }

        /// <summary>Trail sounds (wind, water, birdsong), with their on/off setting.</summary>
        public Ambience Sound { get; private set; }

        TrailWorld world;
        TrailLife life;
        CameraRig rig;
        double clock;
        string pendingRoute;
        int pendingFrames;

        /// <summary>True while another route's world is about to be built (it takes a moment).</summary>
        public bool LoadingRoute { get { return pendingRoute != null; } }

        /// <summary>Menu only: moves to the next (+1) or previous (-1) route in the library.</summary>
        public void StepRoute(int step)
        {
            if (Screen != AppScreen.Menu || pendingRoute != null) return;
            string[] ids = RouteLibrary.Ids;
            int at = System.Array.IndexOf(ids, Route.Id);
            pendingRoute = ids[((at < 0 ? 0 : at) + step + ids.Length) % ids.Length];
            pendingFrames = 0;
        }

        void LoadRoute(string id)
        {
            if (world != null)
            {
                world.Dispose();
                Sound.Dispose();
            }
            Route = RouteLibrary.ById(id);
            PlayerPrefs.SetString("route", Route.Id);
            Session = NewSession();
            world = new TrailWorld(Route);
            if (rig == null) rig = new CameraRig(world.Geometry);
            else rig.Retarget(world.Geometry);
            rig.Update(0, 0, 0);
            world.FollowCamera(rig.Position);
            life = new TrailLife(world.Geometry, world.Root, world.Lit);
            Sound = new Ambience(world.Geometry, transform);
            // The last route's meshes are no longer used by anything.
            Resources.UnloadUnusedAssets();
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            UnityEngine.Screen.sleepTimeout = SleepTimeout.NeverSleep;
            QualitySettings.antiAliasing = 4;

            Heart = new HeartRateSource();
            if (IosBleTransport.IsSupported)
            {
                // Looks for a strap from launch and reconnects by itself, independent of the treadmill link.
                Strap = new IosHeartStrap(Heart);
                Strap.Connect();
            }

            Incline = new InclineController();
            Profiles = ProfileStore.Load();
            ApplyUser();
            LoadRoute(PlayerPrefs.GetString("route", RouteLibrary.Ids[0]));
            gameObject.AddComponent<Hud>().Init(this);
        }

        public void ConnectRealTreadmill()
        {
            Use(new IosBleTransport(TreadmillNameHint));
        }

        /// <summary>
        /// Simulator only: skips to just before the next stage of the hike (or back to the one before),
        /// so any part of a trail can be tested without walking to it. Never offered on a real treadmill,
        /// where a jump would swing the deck.
        /// </summary>
        public void JumpStage(int direction)
        {
            if (Simulator == null || Screen != AppScreen.Hiking || Session == null || Session.Finished) return;
            Session.JumpTo(Session.StageJumpTarget(direction));
            rig.Snap();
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
            Session = NewSession();
            Incline.Resume();
            HikeUsedStrap = false;
            LastSaved = null;
            LastWasBest = false;
            hikeStartedLocal = System.DateTime.Now;
            life.Reset();
            Screen = AppScreen.Hiking;
        }

        public void EndHike()
        {
            if (Screen != AppScreen.Hiking) return;
            SaveHike();
            Screen = AppScreen.Summary;
        }

        /// <summary>Adds the hike that just ended to the active hiker's history, unless it was too short to count.</summary>
        void SaveHike()
        {
            // A hike moved along by the simulator's stage jump has a made-up distance: not kept.
            if (Session.Jumped || !HikeRecord.WorthKeeping(Session)) return;
            HikeRecord record = HikeRecord.From(Session, hikeStartedLocal, PaceLevel, Incline.DifficultyScale);
            LastWasBest = ProfileStats.IsNewBest(User.Hikes, record);
            User.Hikes.Add(record);
            LastSaved = record;
            ProfileStore.Save(Profiles);
        }

        public void BackToMenu()
        {
            Session = NewSession();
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

            // Building a route's world takes a moment: let the menu draw "Building" first, then do it.
            if (pendingRoute != null && ++pendingFrames >= 2)
            {
                string id = pendingRoute;
                pendingRoute = null;
                LoadRoute(id);
            }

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

            Heart.Tick(dt);
            int treadmillHeart = Treadmill != null && Treadmill.IsReady && Treadmill.SecondsSinceData < 5 ? Treadmill.HeartRateBpm : 0;
            HeartRateBpm = Heart.Best(treadmillHeart);
            if (HeartRateBpm > 0 && HeartRateBpm >= Zones.StartOf(5)) highHeartFor += dt;
            else highHeartFor = 0;

            double routeGrade = 0;
            if (Screen == AppScreen.Hiking)
            {
                int energy = Treadmill != null && Treadmill.HasEnergy ? Treadmill.TotalEnergyKcal : -1;
                if (Heart.StrapLive && HeartRateBpm > 0) HikeUsedStrap = true;
                double treadmillDistance = Treadmill != null && Treadmill.HasTotalDistance ? Treadmill.TotalDistanceM : -1;
                Session.Update(dt * FastForward, DisplaySpeedKmh, incline, energy, HeartRateBpm, MaxHeartRate, treadmillDistance);
                double lead = DisplaySpeedKmh / 3.6 * InclineLeadSeconds * FastForward;
                routeGrade = Route.GradePercentAt(Session.DistanceM + lead);
                Cue = PaceCoach.CueFor(Route, Session.DistanceM, speed, PaceLevel);
                if (Session.Finished) EndHike();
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

            bool hiking = Screen == AppScreen.Hiking;
            float walked = (float)Session.DistanceM;
            float pace = hiking ? FastForward : 0;
            rig.Update(walked, (float)DisplaySpeedKmh * pace, dt);
            world.FollowCamera(rig.Position);
            world.Tick(walked, hiking, Imperial);
            life.Update(walked, (float)DisplaySpeedKmh / 3.6f * pace, dt, hiking, rig.Position);
            Sound.Update(walked, hiking, dt);
        }

        void OnDestroy()
        {
            if (Treadmill != null) Treadmill.Disconnect();
            if (Strap != null) Strap.Disconnect();
        }
    }
}
