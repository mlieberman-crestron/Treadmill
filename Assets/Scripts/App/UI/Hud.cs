using Treadmill.App.Ble;
using System.Collections.Generic;
using Treadmill.Core.Ftms;
using Treadmill.Core.Profiles;
using Treadmill.Core.Routes;
using Treadmill.Core.Workout;
using UnityEngine;

namespace Treadmill.App.UI
{
    /// <summary>
    /// All on-screen UI, drawn with Unity's immediate-mode GUI so it needs no
    /// scene setup. Laid out on a virtual canvas 1024 units tall and scaled to
    /// the real screen.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        const float CanvasHeight = 1024f;

        static readonly Color Panel = new Color(0.06f, 0.09f, 0.12f, 0.78f);
        static readonly Color PanelStrong = new Color(0.05f, 0.07f, 0.1f, 0.92f);
        static readonly Color Accent = new Color(0.98f, 0.72f, 0.2f);
        static readonly Color Good = new Color(0.36f, 0.82f, 0.48f);
        static readonly Color Warn = new Color(0.98f, 0.6f, 0.2f);
        static readonly Color Muted = new Color(0.72f, 0.78f, 0.84f);
        static readonly Color[] BandColors = Treadmill.App.World.PaceGlow.BandColors;
        static readonly Color[] ZoneColors =
        {
            new Color(0.6f, 0.65f, 0.7f), new Color(0.45f, 0.7f, 0.95f), new Color(0.36f, 0.82f, 0.48f),
            new Color(0.98f, 0.82f, 0.25f), new Color(0.98f, 0.55f, 0.2f), new Color(0.95f, 0.3f, 0.3f),
        };

        AppController app;
        Texture2D white;
        Texture2D profile;
        RouteProfile profileOf;
        GUIStyle label;
        GUIStyle button;
        float width;
        bool showLog;

        public void Init(AppController controller)
        {
            app = controller;
        }

        void EnsureResources()
        {
            if (white == null)
            {
                white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                white.SetPixel(0, 0, Color.white);
                white.Apply();
            }
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { wordWrap = false, richText = false };
                label.normal.textColor = Color.white;
                button = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                button.normal.textColor = Color.white;
                field = new GUIStyle(GUI.skin.textField) { fontSize = 24, alignment = TextAnchor.MiddleLeft };
            }
            if (profile == null || profileOf != app.Route)
            {
                if (profile != null) Destroy(profile);
                profile = BuildProfileTexture(app.Route, 512, 96);
                profileOf = app.Route;
            }
        }

        void OnGUI()
        {
            if (app == null) return;
            EnsureResources();
            float scale = Screen.height / CanvasHeight;
            width = Screen.width / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));

            HandleKeys();
            switch (app.Screen)
            {
                case AppScreen.Menu: DrawMenu(); break;
                case AppScreen.Hiking: DrawHike(); break;
                case AppScreen.Summary: DrawSummary(); break;
            }
            if (app.Simulator != null && app.Screen != AppScreen.Summary) DrawSimulatorPanel();
            if (app.Treadmill != null) DrawLog();
        }

        // ---------- menu ----------

        void DrawMenu()
        {
            float w = 700, h = 946, y = (CanvasHeight - h) / 2;
            // Centred, but moved right if needed to make room for the hikers panel on the left.
            float x = Mathf.Max((width - w) / 2, 24 + PeopleWidth + 16);
            DrawPeople(y, h);
            Box(new Rect(x, y, w, h), PanelStrong);
            RouteProfile r = app.Route;
            // Trail picker: the arrows step through the trails; the world behind the menu changes to match.
            Color arrow = new Color(0.3f, 0.34f, 0.4f);
            if (Button(new Rect(x + 24, y + 30, 64, 64), "<", arrow, 40)) app.StepRoute(-1);
            if (Button(new Rect(x + w - 88, y + 30, 64, 64), ">", arrow, 40)) app.StepRoute(1);
            Text(new Rect(x + 90, y + 22, w - 180, 66), app.LoadingRoute ? "Building trail…" : r.Name, 52, Color.white, TextAnchor.MiddleCenter, true);
            int at = System.Array.IndexOf(RouteLibrary.Ids, r.Id);
            Text(new Rect(x, y + 88, w, 28), r.Place + "   ·   trail " + (at + 1) + " of " + RouteLibrary.Ids.Length, 20, Muted, TextAnchor.MiddleCenter, false);
            string facts = Units.Distance(r.LengthM, app.Imperial) + " " + Units.DistanceUnit(app.Imperial) + "   ·   "
                + Units.Height(r.TotalAscentM, app.Imperial) + " " + Units.HeightUnit(app.Imperial) + " of climbing   ·   up to "
                + Mathf.RoundToInt(Mathf.Min(15f, (float)r.MaxGradePercent)) + "% grade";
            Text(new Rect(x, y + 118, w, 36), facts, 24, Muted, TextAnchor.MiddleCenter, false);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x + 60, y + 164, w - 120, 92), profile);
            if (r.Credit.Length > 0) Text(new Rect(x, y + h + 6, w, 26), r.Credit, 17, Muted, TextAnchor.MiddleCenter, false);

            float cy = y + 290;
            FtmsTreadmill t = app.Treadmill;
            if (t == null)
            {
                bool ble = IosBleTransport.IsSupported;
                if (Button(new Rect(x + 60, cy, w - 120, 84), "Connect treadmill", ble ? Accent : new Color(0.3f, 0.33f, 0.36f), 32) && ble)
                {
                    app.ConnectRealTreadmill();
                }
                if (!ble)
                {
                    Text(new Rect(x, cy + 86, w, 30), "Bluetooth works in the iPad build. Here, use the simulator.", 20, Muted, TextAnchor.MiddleCenter, false);
                }
                if (Button(new Rect(x + 60, cy + 124, w - 120, 84), "Try with a simulated treadmill", new Color(0.2f, 0.45f, 0.7f), 30))
                {
                    app.ConnectSimulator();
                }
            }
            else
            {
                Color c = t.IsReady ? Good : Warn;
                // Status lines wrap inside the panel, so long ones are never cut off at the sides.
                Wrapped(new Rect(x + 30, cy - 14, w - 60, 72), ConnectionText(t), 28, c, TextAnchor.MiddleCenter, true);
                if (!t.IsReady && app.ConnectingFor > 12 && !t.Transport.IsSimulated)
                {
                    Wrapped(new Rect(x + 50, cy + 56, w - 100, 84),
                        "Still looking. Wake the treadmill, and close Zwift, Kinomap or nRF Connect on any device: a treadmill talks to one app at a time.",
                        20, Muted, TextAnchor.UpperCenter, false);
                }
                if (t.IsReady)
                {
                    if (Button(new Rect(x + 60, cy + 60, w - 120, 96), "Start hike", Good, 38)) app.StartHike();
                    Text(new Rect(x, cy + 160, w, 30), "You start the belt and set the speed. The app sets the incline.", 20, Muted, TextAnchor.MiddleCenter, false);
                }
                if (Button(new Rect(x + w - 190, y + h - 190, 140, 44), "Disconnect", new Color(0.35f, 0.38f, 0.42f), 20)) app.DisconnectTreadmill();
            }

            // settings rows
            float sy = y + h - 432;
            Text(new Rect(x + 50, sy, 250, 40), "Incline strength", 24, Muted, TextAnchor.MiddleLeft, false);
            if (Button(new Rect(x + 300, sy, 56, 44), "–", new Color(0.3f, 0.34f, 0.4f), 28))
                app.SetInclineStrength(app.Incline.DifficultyScale - 0.1);
            Text(new Rect(x + 360, sy, 110, 44), Mathf.RoundToInt((float)app.Incline.DifficultyScale * 100) + "%", 28, Color.white, TextAnchor.MiddleCenter, true);
            if (Button(new Rect(x + 474, sy, 56, 44), "+", new Color(0.3f, 0.34f, 0.4f), 28))
                app.SetInclineStrength(app.Incline.DifficultyScale + 0.1);
            Text(new Rect(x + 540, sy, 150, 44), "of trail grade", 20, Muted, TextAnchor.MiddleLeft, false);

            sy += 56;
            Text(new Rect(x + 50, sy, 250, 40), "Highest incline", 24, Muted, TextAnchor.MiddleLeft, false);
            if (Button(new Rect(x + 300, sy, 56, 44), "–", new Color(0.3f, 0.34f, 0.4f), 28))
                app.SetMaxIncline(app.Incline.MaxInclinePercent - 1);
            Text(new Rect(x + 360, sy, 110, 44), app.Incline.MaxInclinePercent.ToString("0") + "%", 28, Color.white, TextAnchor.MiddleCenter, true);
            if (Button(new Rect(x + 474, sy, 56, 44), "+", new Color(0.3f, 0.34f, 0.4f), 28))
                app.SetMaxIncline(app.Incline.MaxInclinePercent + 1);

            sy += 56;
            Text(new Rect(x + 50, sy, 250, 40), "Pace level", 24, Muted, TextAnchor.MiddleLeft, false);
            if (Button(new Rect(x + 300, sy, 56, 44), "–", new Color(0.3f, 0.34f, 0.4f), 28)) app.SetPaceLevel(app.PaceLevel - 1);
            Text(new Rect(x + 360, sy, 110, 44), app.PaceLevel + " / " + PaceLevels.Max, 28, Color.white, TextAnchor.MiddleCenter, true);
            if (Button(new Rect(x + 474, sy, 56, 44), "+", new Color(0.3f, 0.34f, 0.4f), 28)) app.SetPaceLevel(app.PaceLevel + 1);
            Text(new Rect(x + 540, sy, 150, 44), "sets the speeds", 20, Muted, TextAnchor.MiddleLeft, false);

            // the four effort bands at this level
            sy += 50;
            float bw = (w - 100 - 18) / 4f;
            for (int i = 0; i < 4; i++)
            {
                var band = (PaceBand)i;
                Rect br = new Rect(x + 50 + i * (bw + 6), sy, bw, 68);
                Box(br, new Color(1f, 1f, 1f, 0.06f));
                Box(new Rect(br.x, br.y, br.width, 5), BandColors[i]);
                Text(new Rect(br.x, br.y + 8, br.width, 28), PaceLevels.Name(band), 20, BandColors[i], TextAnchor.MiddleCenter, true);
                Text(new Rect(br.x, br.y + 36, br.width, 26), PaceLevels.RangeText(app.PaceLevel, band, app.Imperial), 18, Color.white, TextAnchor.MiddleCenter, false);
            }
            sy += 18;

            sy += 56;
            Text(new Rect(x + 50, sy, 250, 40), "Units", 24, Muted, TextAnchor.MiddleLeft, false);
            if (Button(new Rect(x + 300, sy, 190, 44), app.Imperial ? "mph · mi · ft" : "km/h · km · m", new Color(0.3f, 0.34f, 0.4f), 20))
                app.SetImperial(!app.Imperial);
            if (Button(new Rect(x + 500, sy, 150, 44), app.Sound.Enabled ? "Sound on" : "Sound off", app.Sound.Enabled ? new Color(0.24f, 0.46f, 0.36f) : new Color(0.3f, 0.34f, 0.4f), 20))
                app.Sound.SetEnabled(!app.Sound.Enabled);

            sy += 56;
            Text(new Rect(x + 50, sy, 250, 40), "Max heart rate", 24, Muted, TextAnchor.MiddleLeft, false);
            if (Button(new Rect(x + 300, sy, 56, 44), "–", new Color(0.3f, 0.34f, 0.4f), 28)) app.SetMaxHeartRate(app.MaxHeartRate - 5);
            Text(new Rect(x + 360, sy, 110, 44), app.MaxHeartRate.ToString(), 28, Color.white, TextAnchor.MiddleCenter, true);
            if (Button(new Rect(x + 474, sy, 56, 44), "+", new Color(0.3f, 0.34f, 0.4f), 28)) app.SetMaxHeartRate(app.MaxHeartRate + 5);
            Text(new Rect(x + 540, sy, 150, 44), StrapText(), 18, app.Heart.StrapLive ? Good : Muted, TextAnchor.MiddleLeft, false);

            sy += 56;
            const double KgPerLb = 0.45359237;
            Text(new Rect(x + 50, sy, 250, 40), "Your weight", 24, Muted, TextAnchor.MiddleLeft, false);
            double weightStep = app.Imperial ? 5 * KgPerLb : 2;
            if (Button(new Rect(x + 300, sy, 56, 44), "–", new Color(0.3f, 0.34f, 0.4f), 28)) app.SetWeightKg(app.WeightKg - weightStep);
            Text(new Rect(x + 360, sy, 110, 44),
                app.Imperial ? Mathf.RoundToInt((float)(app.WeightKg / KgPerLb)) + " lb" : Mathf.RoundToInt((float)app.WeightKg) + " kg",
                28, Color.white, TextAnchor.MiddleCenter, true);
            if (Button(new Rect(x + 474, sy, 56, 44), "+", new Color(0.3f, 0.34f, 0.4f), 28)) app.SetWeightKg(app.WeightKg + weightStep);
            Text(new Rect(x + 540, sy, 150, 44), "for calories", 20, Muted, TextAnchor.MiddleLeft, false);
        }

        // ---------- hikers ----------

        const float PeopleWidth = 300;

        static readonly Color[] PersonColors =
        {
            new Color(0.3f, 0.62f, 0.95f), new Color(0.93f, 0.42f, 0.62f), new Color(0.98f, 0.72f, 0.2f),
            new Color(0.4f, 0.8f, 0.5f), new Color(0.7f, 0.5f, 0.95f),
        };

        static Color PersonColor(UserProfile p)
        {
            return PersonColors[Mathf.Clamp(p.Color, 0, PersonColors.Length - 1)];
        }

        TouchScreenKeyboard keyboard;
        string renamingId;
        string nameDraft;
        GUIStyle field;

        void Update()
        {
            // The iPad's own keyboard edits a hiker's name; pick up the result once it closes.
            if (keyboard == null) return;
            if (keyboard.status == TouchScreenKeyboard.Status.Done)
            {
                if (app.User.Id == renamingId) app.RenameUser(keyboard.text);
                keyboard = null;
                renamingId = null;
            }
            else if (keyboard.status != TouchScreenKeyboard.Status.Visible)
            {
                keyboard = null;
                renamingId = null;
            }
        }

        void StartRename()
        {
            renamingId = app.User.Id;
            nameDraft = app.User.Name;
            if (TouchScreenKeyboard.isSupported)
            {
                keyboard = TouchScreenKeyboard.Open(app.User.Name, TouchScreenKeyboardType.Default, false, false, false, false, "Name", UserProfile.MaxNameLength);
            }
        }

        void FinishRename()
        {
            if (renamingId == app.User.Id && nameDraft != null) app.RenameUser(nameDraft);
            renamingId = null;
            nameDraft = null;
        }

        /// <summary>Left of the menu: who is hiking, and that hiker's own numbers.</summary>
        void DrawPeople(float top, float h)
        {
            float x = 24, w = PeopleWidth;
            Box(new Rect(x, top, w, h), PanelStrong);
            Text(new Rect(x + 20, top + 12, w - 40, 30), "WHO'S HIKING", 18, Accent, TextAnchor.MiddleLeft, true);

            UserProfile me = app.User;
            bool typingHere = renamingId == me.Id && keyboard == null && !TouchScreenKeyboard.isSupported;
            float py = top + 48;
            foreach (UserProfile p in app.Profiles.Profiles)
            {
                bool active = p == me;
                Rect row = new Rect(x + 16, py, w - 32, 52);
                Box(row, active ? new Color(1f, 1f, 1f, 0.16f) : new Color(1f, 1f, 1f, 0.05f));
                Box(new Rect(row.x, row.y, 8, row.height), PersonColor(p));
                Rect nameRect = new Rect(row.x + 22, row.y + 4, row.width - 30, row.height - 8);
                if (active && typingHere)
                {
                    // Editor and desktop: type into the row; Enter saves.
                    Event e = Event.current;
                    if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
                    {
                        FinishRename();
                        e.Use();
                    }
                    else nameDraft = GUI.TextField(nameRect, nameDraft ?? "", UserProfile.MaxNameLength, field);
                }
                else
                {
                    string shown = active && keyboard != null && renamingId == p.Id ? keyboard.text : p.Name;
                    Text(nameRect, shown, 26, active ? Color.white : Muted, TextAnchor.MiddleLeft, active);
                    if (!active && GUI.Button(row, GUIContent.none, GUIStyle.none))
                    {
                        renamingId = null;
                        keyboard = null;
                        app.SwitchUser(p.Id);
                    }
                }
                py += 58;
            }

            Color grey = new Color(0.3f, 0.34f, 0.4f);
            float bw = (w - 32 - 8) / 2f;
            if (typingHere)
            {
                if (Button(new Rect(x + 16, py, bw, 44), "Save name", Good, 20)) FinishRename();
            }
            else if (Button(new Rect(x + 16, py, bw, 44), "Rename", grey, 20)) StartRename();
            if (app.Profiles.CanAdd && Button(new Rect(x + 16 + bw + 8, py, bw, 44), "+ Add hiker", grey, 20))
            {
                renamingId = null;
                app.AddUser();
                StartRename();
            }
            py += 64;

            DrawPersonStats(x + 20, py, w - 40, top + h - 10);
        }

        void DrawPersonStats(float x, float y, float w, float bottom)
        {
            UserProfile me = app.User;
            bool imp = app.Imperial;
            List<HikeRecord> hikes = me.Hikes;
            Text(new Rect(x, y, w, 28), me.Name.ToUpperInvariant() + "'S HIKES", 18, PersonColor(me), TextAnchor.MiddleLeft, true);
            Box(new Rect(x, y + 30, w, 2), new Color(1f, 1f, 1f, 0.15f));
            y += 38;
            if (hikes.Count == 0)
            {
                Wrapped(new Rect(x, y, w, 120), "No hikes yet. Each hike you finish or end (a minute or more) is saved here, with a best time for every trail.", 19, Muted, TextAnchor.UpperLeft, false);
                return;
            }

            System.DateTime today = System.DateTime.Today;
            HikeTotals week = ProfileStats.Since(hikes, ProfileStats.WeekStart(today));
            HikeTotals all = ProfileStats.Totals(hikes);
            int streak = ProfileStats.DayStreak(hikes, today);
            string du = " " + Units.DistanceUnit(imp);
            y = StatRow(x, y, w, "This week", Units.Distance(week.DistanceM, imp) + du + " · " + week.Hikes + (week.Hikes == 1 ? " hike" : " hikes"));
            y = StatRow(x, y, w, "Day streak", streak + (streak == 1 ? " day" : " days"));
            y = StatRow(x, y, w, "All hikes", all.Hikes + " (" + all.Finished + " finished)");
            y = StatRow(x, y, w, "Distance", Units.Distance(all.DistanceM, imp) + du);
            y = StatRow(x, y, w, "Climbed", Units.Height(all.ClimbedM, imp) + " " + Units.HeightUnit(imp));
            y = StatRow(x, y, w, "Time", Units.Time(all.MovingTimeS));

            y += 12;
            Text(new Rect(x, y, w, 28), "ON THIS TRAIL", 18, Accent, TextAnchor.MiddleLeft, true);
            Box(new Rect(x, y + 30, w, 2), new Color(1f, 1f, 1f, 0.15f));
            y += 38;
            HikeRecord best = ProfileStats.BestOnRoute(hikes, app.Route.Id);
            int times = ProfileStats.TimesOnRoute(hikes, app.Route.Id);
            y = StatRow(x, y, w, "Best time", best != null ? Units.Time(best.MovingTimeS) : "--");
            y = StatRow(x, y, w, "Hiked", times + (times == 1 ? " time" : " times"));

            y += 12;
            Text(new Rect(x, y, w, 28), "RECENT", 18, Accent, TextAnchor.MiddleLeft, true);
            Box(new Rect(x, y + 30, w, 2), new Color(1f, 1f, 1f, 0.15f));
            y += 38;
            foreach (HikeRecord hk in ProfileStats.Recent(hikes, 3))
            {
                if (y + 46 > bottom) break;
                System.DateTime? day = hk.Day;
                string when = day.HasValue ? day.Value.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture) : "";
                Text(new Rect(x, y, w, 24), when + "  ·  " + hk.RouteName, 18, Color.white, TextAnchor.MiddleLeft, true);
                Text(new Rect(x, y + 22, w, 22),
                    Units.Distance(hk.DistanceM, imp) + du + "  ·  " + Units.Time(hk.MovingTimeS) + "  ·  " + Units.Height(hk.ClimbedM, imp) + " " + Units.HeightUnit(imp)
                        + (hk.Finished ? "" : "  ·  ended early"),
                    17, Muted, TextAnchor.MiddleLeft, false);
                y += 50;
            }
        }

        float StatRow(float x, float y, float w, string name, string value)
        {
            Text(new Rect(x, y, w, 30), name, 19, Muted, TextAnchor.MiddleLeft, false);
            Text(new Rect(x, y, w, 30), value, 20, Color.white, TextAnchor.MiddleRight, true);
            return y + 32;
        }

        /// <summary>Short status of the heart-rate strap for the menu.</summary>
        string StrapText()
        {
            if (app.Heart.StrapLive) return app.Heart.StrapBpm > 0 ? "Strap: " + app.Heart.StrapBpm + " bpm" : "Strap: no contact";
            if (app.Strap == null) return "Strap: iPad only";
            switch (app.Strap.State)
            {
                case TransportState.Connecting:
                case TransportState.Ready: return "Strap: connecting";
                case TransportState.Unauthorized: return "Strap: allow\nBluetooth";
                case TransportState.Unavailable: return "Strap: Bluetooth off";
                default: return "Strap: searching";
            }
        }

        static string ConnectionText(FtmsTreadmill t)
        {
            switch (t.State)
            {
                case TransportState.Ready: return "Connected to " + t.DeviceName;
                case TransportState.Connecting: return "Connecting to " + t.DeviceName + "…";
                case TransportState.Disconnected: return "Treadmill disconnected. Reconnecting…";
                case TransportState.Unauthorized: return "Bluetooth permission needed: " + t.StateDetail;
                case TransportState.Unavailable: return t.StateDetail;
                default: return "Looking for your treadmill…";
            }
        }

        // ---------- hike ----------

        void DrawHike()
        {
            WorkoutSession s = app.Session;
            FtmsTreadmill t = app.Treadmill;
            bool imp = app.Imperial;

            // top left: where you are
            Box(new Rect(24, 24, 340, 190), Panel);
            Text(new Rect(42, 30, 304, 38), s.Segment.Name, 26, Color.white, TextAnchor.MiddleLeft, true);
            Text(new Rect(42, 66, 304, 26), Units.Distance(s.RemainingM, imp) + " " + Units.DistanceUnit(imp) + " to the " + app.Route.EndName, 20, Muted, TextAnchor.MiddleLeft, false);
            Text(new Rect(42, 90, 304, 26), "Elevation " + Units.Height(s.TrailElevationM, imp) + " " + Units.HeightUnit(imp), 20, Muted, TextAnchor.MiddleLeft, false);
            Rect chart = new Rect(42, 124, 304, 76);
            GUI.color = Color.white;
            GUI.DrawTexture(chart, profile);
            float px = chart.x + chart.width * (float)s.Progress;
            Box(new Rect(px - 2, chart.y - 4, 4, chart.height + 8), Accent);

            // top centre: pace cue
            DrawCue();

            // top right: auto incline switch
            float rx = width - 24 - 300;
            Box(new Rect(rx, 24, 300, 190), Panel);
            InclineController inc = app.Incline;
            string state = !inc.Enabled ? "OFF" : inc.PausedByOverride ? "PAUSED" : "ON";
            Color stateColor = !inc.Enabled ? Muted : inc.PausedByOverride ? Warn : Good;
            Text(new Rect(rx + 20, 32, 200, 30), "AUTO INCLINE", 20, Muted, TextAnchor.MiddleLeft, true);
            Text(new Rect(rx + 170, 32, 110, 30), state, 22, stateColor, TextAnchor.MiddleRight, true);
            if (inc.PausedByOverride)
            {
                Text(new Rect(rx + 20, 64, 270, 50), "You changed incline on the\ntreadmill, so the app let go.", 18, Muted, TextAnchor.UpperLeft, false);
                if (Button(new Rect(rx + 20, 126, 260, 68), "Resume auto incline", Good, 24)) inc.Resume();
            }
            else
            {
                string note = inc.NotResponding ? "The deck is not following.\nCheck the treadmill."
                    : inc.Enabled ? "Following the trail at " + Mathf.RoundToInt((float)inc.DifficultyScale * 100) + "%,\ncapped at " + inc.MaxInclinePercent.ToString("0") + "%."
                    : "You control the incline.";
                Text(new Rect(rx + 20, 64, 270, 50), note, 18, inc.NotResponding ? Warn : Muted, TextAnchor.UpperLeft, false);
                if (Button(new Rect(rx + 20, 126, 260, 68), inc.Enabled ? "Turn off" : "Turn on", inc.Enabled ? new Color(0.35f, 0.38f, 0.42f) : Good, 24))
                {
                    inc.Enabled = !inc.Enabled;
                    inc.Resume();
                }
            }

            // link trouble banner
            if (t == null || !t.IsReady)
            {
                Box(new Rect(width / 2 - 330, 370, 660, 60), new Color(0.6f, 0.2f, 0.15f, 0.92f));
                Text(new Rect(width / 2 - 330, 370, 660, 60), t == null ? "No treadmill connected" : ConnectionText(t), 26, Color.white, TextAnchor.MiddleCenter, true);
            }

            // high heart rate warning
            if (app.HeartRateHigh)
            {
                Rect hr = new Rect(width / 2 - 380, 440, 760, 84);
                Box(hr, new Color(0.75f, 0.12f, 0.1f, 0.95f));
                Text(new Rect(hr.x, hr.y + 6, hr.width, 40), "Heart rate is high: " + app.HeartRateBpm + " bpm", 30, Color.white, TextAnchor.MiddleCenter, true);
                Text(new Rect(hr.x, hr.y + 44, hr.width, 32), "Slow the belt down. You can turn auto incline off to lower the deck.", 20, Color.white, TextAnchor.MiddleCenter, false);
            }

            // bottom: the big numbers
            float bandH = 232, by = CanvasHeight - bandH - 24;
            float gap = 14, tw = (width - 48 - gap * 4) / 5f;
            double actual = t != null ? t.InclinePercent : 0;
            string inclineNote = "";
            Color inclineNoteColor = Muted;
            if (t != null && t.IsReady && inc.IsDriving && Mathf.Abs((float)(app.TargetInclinePercent - actual)) > 0.26f)
            {
                inclineNote = t.BeltRunning
                    ? (app.TargetInclinePercent > actual ? "▲ going to " : "▼ going to ") + app.TargetInclinePercent.ToString("0.0") + "%"
                    : app.TargetInclinePercent.ToString("0.0") + "% once the belt runs";
                inclineNoteColor = Accent;
            }
            else if (inc.IsDriving) inclineNote = "trail " + app.Route.GradePercentAt(s.DistanceM).ToString("0") + "%";

            Tile(new Rect(24, by, tw, bandH), "SPEED", Units.Speed(app.DisplaySpeedKmh, imp), Units.SpeedUnit(imp),
                PaceLevels.Name(app.Cue.CurrentBand) + " " + Units.Speed(app.Cue.CurrentMinKmh, imp) + "–" + Units.Speed(app.Cue.CurrentMaxKmh, imp), BandColors[(int)app.Cue.CurrentBand]);
            Tile(new Rect(24 + (tw + gap), by, tw, bandH), "INCLINE", actual.ToString("0.0"), "%", inclineNote, inclineNoteColor);
            Tile(new Rect(24 + (tw + gap) * 2, by, tw, bandH), "DISTANCE", Units.Distance(s.DistanceM, imp), Units.DistanceUnit(imp),
                Mathf.RoundToInt((float)s.Progress * 100) + "% of the route", Muted);
            Tile(new Rect(24 + (tw + gap) * 3, by, tw, bandH), "CLIMBED", Units.Height(s.ClimbedM, imp), Units.HeightUnit(imp),
                "of " + Units.Height(app.Route.TotalAscentM * inc.DifficultyScale, imp) + " " + Units.HeightUnit(imp), Muted);
            Tile(new Rect(24 + (tw + gap) * 4, by, tw, bandH), "TIME", Units.Time(s.MovingTimeS), "",
                Mathf.RoundToInt((float)s.EnergyKcal) + " kcal", Muted);

            // heart rate, above the band on the right
            DrawHeartRate(new Rect(width - 24 - 300, by - 112, 300, 98));

            if (Button(new Rect(24, by - 78, 190, 64), "End hike", new Color(0.35f, 0.38f, 0.42f, 0.95f), 24)) app.EndHike();
        }

        void DrawCue()
        {
            PaceCue cue = app.Cue;
            bool imp = app.Imperial;
            string band = PaceLevels.Name(cue.Band);
            string range = Units.Speed(cue.MinKmh, imp) + "–" + Units.Speed(cue.MaxKmh, imp) + " " + Units.SpeedUnit(imp);
            string title, detail;
            Color color;
            switch (cue.Kind)
            {
                case PaceCueKind.StartBelt:
                    title = "Start the belt when you're ready";
                    detail = band + ": " + range;
                    color = Accent;
                    break;
                case PaceCueKind.SpeedUp:
                    title = "Speed up to " + range;
                    detail = band + " · " + cue.SegmentName;
                    color = Warn;
                    break;
                case PaceCueKind.SlowDown:
                    title = "Ease down to " + range;
                    detail = band + " · " + cue.SegmentName;
                    color = Warn;
                    break;
                case PaceCueKind.Upcoming:
                    title = cue.SegmentName + " in " + Units.ShortDistance(cue.InMetres, imp);
                    detail = "Now " + PaceLevels.Name(cue.CurrentBand) + " " + Units.Speed(cue.CurrentMinKmh, imp) + "–" + Units.Speed(cue.CurrentMaxKmh, imp)
                        + "  ·  then " + band + " " + range;
                    color = Accent;
                    break;
                default:
                    title = "Good pace";
                    detail = band + " · hold " + range;
                    color = Good;
                    break;
            }
            // Sits between the two top panels; drops below them on a narrow screen.
            float w = 620, x = (width - w) / 2, y = 24;
            if (x < 24 + 340 + 12 || x + w > width - 24 - 300 - 12) y = 230;
            Box(new Rect(x, y, w, 120), Panel);
            Box(new Rect(x, y, 10, 120), color);
            Text(new Rect(x + 28, y + 12, w - 40, 54), title, 34, Color.white, TextAnchor.MiddleLeft, true);
            Text(new Rect(x + 28, y + 66, w - 40, 40), detail, 24, color, TextAnchor.MiddleLeft, false);
        }

        void DrawHeartRate(Rect r)
        {
            Box(r, Panel);
            Text(new Rect(r.x + 20, r.y + 8, 200, 26), "HEART RATE", 18, Muted, TextAnchor.MiddleLeft, true);
            int bpm = app.HeartRateBpm;
            Text(new Rect(r.x + 160, r.y + 8, 125, 26), app.Heart.StrapLive ? "STRAP" : (bpm > 0 ? "TREADMILL" : ""), 14, Muted, TextAnchor.MiddleRight, true);
            if (bpm > 0)
            {
                int zone = HeartRateZones.ZoneFor(bpm, app.MaxHeartRate);
                Box(new Rect(r.x, r.y, 10, r.height), ZoneColors[zone]);
                Text(new Rect(r.x + 20, r.y + 30, 150, 64), bpm.ToString(), 56, Color.white, TextAnchor.MiddleLeft, true);
                Text(new Rect(r.x + 140, r.y + 52, 60, 30), "bpm", 20, Muted, TextAnchor.MiddleLeft, false);
                Text(new Rect(r.x + 170, r.y + 34, 115, 56), HeartRateZones.Names[zone], 28, ZoneColors[zone], TextAnchor.MiddleRight, true);
            }
            else
            {
                Text(new Rect(r.x + 20, r.y + 30, 80, 64), "--", 56, Muted, TextAnchor.MiddleLeft, true);
                Text(new Rect(r.x + 96, r.y + 36, 196, 56), app.Heart.StrapLive ? "Strap has no\nskin contact" : "Put on your Bluetooth\nheart strap", 16, Muted, TextAnchor.MiddleLeft, false);
            }
        }

        void Tile(Rect r, string title, string value, string unit, string note, Color noteColor)
        {
            Box(r, Panel);
            Text(new Rect(r.x + 20, r.y + 14, r.width - 40, 30), title, 22, Muted, TextAnchor.MiddleLeft, true);
            float size = value.Length > 4 ? 68 : 84;
            Text(new Rect(r.x + 16, r.y + 44, r.width - 32, 124), value, (int)size, Color.white, TextAnchor.MiddleLeft, true);
            if (unit.Length > 0) Text(new Rect(r.x + 16, r.y + 44, r.width - 36, 118), unit, 26, Muted, TextAnchor.LowerRight, false);
            Text(new Rect(r.x + 20, r.y + r.height - 56, r.width - 40, 40), note, 22, noteColor, TextAnchor.MiddleLeft, false);
        }

        // ---------- summary ----------

        void DrawSummary()
        {
            WorkoutSession s = app.Session;
            bool imp = app.Imperial;
            float w = Mathf.Min(1180, width - 48), h = 916, x = (width - w) / 2, y = (CanvasHeight - h) / 2;
            Box(new Rect(x, y, w, h), PanelStrong);
            Text(new Rect(x, y + 22, w, 64), s.Finished ? app.Route.FinishTitle : "Hike ended", 50, s.Finished ? Good : Color.white, TextAnchor.MiddleCenter, true);
            Text(new Rect(x, y + 84, w, 30), app.Route.Name + "  ·  " + Mathf.RoundToInt((float)s.Progress * 100) + "% of the route", 22, Muted, TextAnchor.MiddleCenter, false);
            // Where the hike went: the active hiker's history, and whether it beat their best.
            string saved;
            Color savedColor = Muted;
            if (app.LastSaved == null) saved = "Not saved: hikes under a minute are not kept";
            else if (app.LastWasBest)
            {
                saved = "New best time on this trail for " + app.User.Name + "!  Saved to " + app.User.Name + "'s hikes";
                savedColor = Accent;
            }
            else
            {
                HikeRecord best = ProfileStats.BestOnRoute(app.User.Hikes, app.Route.Id);
                saved = "Saved to " + app.User.Name + "'s hikes" + (best != null ? "   ·   best on this trail " + Units.Time(best.MovingTimeS) : "");
                savedColor = PersonColor(app.User);
            }
            Text(new Rect(x, y + 114, w, 30), saved, 22, savedColor, TextAnchor.MiddleCenter, true);

            string speedUnit = " " + Units.SpeedUnit(imp), heightUnit = " " + Units.HeightUnit(imp);
            string[] leftNames = { "Total time", "Moving time", "Stopped time", "Distance", "Average moving speed", "Max speed", "Moving pace" };
            string[] leftValues =
            {
                Units.Time(s.TotalTimeS),
                Units.Time(s.MovingTimeS),
                Units.Time(s.StoppedTimeS),
                Units.Distance(s.DistanceM, imp) + " " + Units.DistanceUnit(imp),
                Units.Speed(s.AverageSpeedKmh, imp) + speedUnit,
                Units.Speed(s.MaxSpeedKmh, imp) + speedUnit,
                Units.Pace(s.MovingPaceMinPerKm, imp),
            };
            // The console's own totals, shown as a cross-check on the app's numbers.
            string treadmillSays = "--";
            if (s.TreadmillDistanceM >= 0)
            {
                treadmillSays = Units.Distance(s.TreadmillDistanceM, imp) + " " + Units.DistanceUnit(imp);
                if (s.TreadmillEnergyKcal >= 0) treadmillSays += " · " + Mathf.RoundToInt((float)s.TreadmillEnergyKcal) + " kcal";
            }
            string[] rightNames = { "Climbed", "Climbing time", "Climb rate", "Max incline", "Average incline", "Energy", "Treadmill's own count" };
            string[] rightValues =
            {
                Units.Height(s.ClimbedM, imp) + heightUnit,
                Units.Time(s.ClimbingTimeS),
                s.ClimbRateMPerHour > 0 ? Units.Height(s.ClimbRateMPerHour, imp) + heightUnit + "/h" : "--",
                s.MaxInclinePercent.ToString("0.0") + "%",
                s.AverageInclinePercent.ToString("0.0") + "%",
                Mathf.RoundToInt((float)s.EnergyKcal) + " kcal",
                treadmillSays,
            };
            float colW = (w - 140) / 2f, top = y + 172;
            SummaryColumn(x + 50, top, colW, "TIME AND DISTANCE", leftNames, leftValues);
            SummaryColumn(x + 90 + colW, top, colW, "CLIMB AND EFFORT", rightNames, rightValues);

            // heart rate
            float hy = top + 46 + 7 * 46 + 18;
            Text(new Rect(x + 50, hy, 400, 28), "HEART RATE", 18, Accent, TextAnchor.MiddleLeft, true);
            Box(new Rect(x + 50, hy + 30, w - 100, 2), new Color(1f, 1f, 1f, 0.15f));
            if (s.HasHeartRate)
            {
                Text(new Rect(x + 50, hy + 40, w - 100, 40),
                    "Average " + s.AverageHeartRate + " bpm     Max " + s.MaxHeartRate + " bpm     Min " + s.MinHeartRate + " bpm     "
                        + (app.HikeUsedStrap ? "(strap)" : "(treadmill grips)"),
                    26, Color.white, TextAnchor.MiddleLeft, true);
                float zw = (w - 100 - 4 * 8) / 5f;
                for (int z = 1; z <= 5; z++)
                {
                    Rect zr = new Rect(x + 50 + (z - 1) * (zw + 8), hy + 88, zw, 64);
                    Box(zr, new Color(1f, 1f, 1f, 0.06f));
                    Box(new Rect(zr.x, zr.y, zr.width, 5), ZoneColors[z]);
                    Text(new Rect(zr.x, zr.y + 8, zr.width, 26), HeartRateZones.Names[z], 18, ZoneColors[z], TextAnchor.MiddleCenter, true);
                    Text(new Rect(zr.x, zr.y + 34, zr.width, 26), Units.Time(s.ZoneSeconds[z] + (z == 1 ? s.ZoneSeconds[0] : 0)), 22, Color.white, TextAnchor.MiddleCenter, false);
                }
            }
            else
            {
                Text(new Rect(x + 50, hy + 44, w - 100, 60),
                    "No heart rate was recorded. Wear a Bluetooth heart strap and the app picks it up by itself:\naverage, max, min and time in each zone will show here.",
                    20, Muted, TextAnchor.UpperLeft, false);
            }

            FtmsTreadmill t = app.Treadmill;
            if (t != null && t.IsReady && t.InclinePercent > 0.3 && app.Incline.IsDriving)
            {
                Text(new Rect(x, y + h - 118, w, 28), "Lowering the deck. Slow the belt down when you're ready.", 20, Accent, TextAnchor.MiddleCenter, false);
            }
            if (Button(new Rect(x + w / 2 - 190, y + h - 84, 380, 64), "Back to the trailhead", Accent, 26)) app.BackToMenu();
        }

        void SummaryColumn(float x, float y, float w, string title, string[] names, string[] values)
        {
            Text(new Rect(x, y, w, 28), title, 18, Accent, TextAnchor.MiddleLeft, true);
            Box(new Rect(x, y + 30, w, 2), new Color(1f, 1f, 1f, 0.15f));
            for (int i = 0; i < names.Length; i++)
            {
                float ry = y + 40 + i * 46;
                Text(new Rect(x, ry, w, 42), names[i], 24, Muted, TextAnchor.MiddleLeft, false);
                Text(new Rect(x, ry, w, 42), values[i], 30, Color.white, TextAnchor.MiddleRight, true);
            }
        }

        // ---------- simulator and log ----------

        void DrawSimulatorPanel()
        {
            var sim = app.Simulator;
            bool imp = app.Imperial;
            float w = 300, h = 300, x = width - 24 - w, y = 230;
            if (app.Screen == AppScreen.Menu) y = 24;
            Box(new Rect(x, y, w, h), new Color(0.1f, 0.16f, 0.26f, 0.9f));
            Text(new Rect(x + 16, y + 8, w - 32, 28), "SIMULATED CONSOLE", 16, Muted, TextAnchor.MiddleLeft, true);
            Text(new Rect(x + 16, y + 40, 120, 30), "Belt speed", 18, Muted, TextAnchor.MiddleLeft, false);
            Text(new Rect(x + 140, y + 40, w - 156, 30), Units.Speed(sim.UserSpeedKmh, imp) + " " + Units.SpeedUnit(imp), 22, Color.white, TextAnchor.MiddleRight, true);
            if (Button(new Rect(x + 16, y + 76, 84, 60), "–", new Color(0.25f, 0.32f, 0.42f), 34)) NudgeSimSpeed(-1);
            if (Button(new Rect(x + 108, y + 76, 84, 60), sim.UserSpeedKmh > 0 ? "Stop" : "Start", sim.UserSpeedKmh > 0 ? new Color(0.6f, 0.25f, 0.2f) : new Color(0.2f, 0.5f, 0.3f), 22))
                sim.UserSetSpeed(sim.UserSpeedKmh > 0 ? 0 : StartSpeedKmh());
            if (Button(new Rect(x + 200, y + 76, 84, 60), "+", new Color(0.25f, 0.32f, 0.42f), 34)) NudgeSimSpeed(1);

            Text(new Rect(x + 16, y + 146, w - 32, 30), "Console incline keys (tests override)", 16, Muted, TextAnchor.MiddleLeft, false);
            if (Button(new Rect(x + 16, y + 178, 130, 50), "Incline –", new Color(0.25f, 0.32f, 0.42f), 20)) sim.UserSetIncline(sim.TargetInclinePercent - 0.5);
            if (Button(new Rect(x + 154, y + 178, 130, 50), "Incline +", new Color(0.25f, 0.32f, 0.42f), 20)) sim.UserSetIncline(sim.TargetInclinePercent + 0.5);

            if (Button(new Rect(x + 16, y + 238, w - 32, 50), "Fast forward ×" + app.FastForward, app.FastForward > 1 ? Accent : new Color(0.25f, 0.32f, 0.42f), 20))
                app.FastForward = app.FastForward == 1 ? 5 : app.FastForward == 5 ? 20 : 1;
        }

        void DrawLog()
        {
            FtmsTreadmill t = app.Treadmill;
            float bx = app.Screen == AppScreen.Hiking ? 228 : 24;
            float byy = app.Screen == AppScreen.Hiking ? CanvasHeight - 232 - 24 - 78 : CanvasHeight - 24 - 56;
            if (Button(new Rect(bx, byy, 170, app.Screen == AppScreen.Hiking ? 64 : 56), showLog ? "Hide log" : "Bluetooth log", new Color(0.35f, 0.38f, 0.42f, 0.95f), 20))
                showLog = !showLog;
            if (!showLog) return;

            float w = 520, h = 420, x = 24, y = 230;
            Box(new Rect(x, y, w, h), PanelStrong);
            string head = t.DeviceName + "  ·  " + (t.HasControl ? "control granted" : t.BeltRunning ? "control not held" : "control is taken once the belt runs")
                + "  ·  incline range " + t.InclineRange.Min.ToString("0.#") + "–" + t.InclineRange.Max.ToString("0.#") + "%";
            Text(new Rect(x + 14, y + 8, w - 28, 26), head, 16, Accent, TextAnchor.MiddleLeft, false);
            int lines = Mathf.Min(t.Log.Count, 17);
            for (int i = 0; i < lines; i++)
            {
                string line = t.Log[t.Log.Count - lines + i];
                Text(new Rect(x + 14, y + 38 + i * 22, w - 28, 22), line, 16, Color.white, TextAnchor.MiddleLeft, false);
            }
        }

        void HandleKeys()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || app.Simulator == null) return;
            var sim = app.Simulator;
            if (e.keyCode == KeyCode.UpArrow) NudgeSimSpeed(1);
            else if (e.keyCode == KeyCode.DownArrow) NudgeSimSpeed(-1);
            else if (e.keyCode == KeyCode.Space) sim.UserSetSpeed(sim.UserSpeedKmh > 0 ? 0 : StartSpeedKmh());
            else return;
            e.Use();
        }

        // The simulated console steps like a real one: 0.1 in whichever unit is shown,
        // always landing on a round number so any cued speed can be matched exactly.
        void NudgeSimSpeed(int steps)
        {
            var sim = app.Simulator;
            double perUnit = app.Imperial ? Units.KmPerMile : 1.0;
            double shown = System.Math.Round(sim.UserSpeedKmh / perUnit, 1) + steps * 0.1;
            double kmh = System.Math.Round(shown, 1) * perUnit;
            sim.UserSetSpeed(kmh < 0.5 ? (steps > 0 ? 0.5 : 0) : kmh);
        }

        double StartSpeedKmh()
        {
            return app.Imperial ? 2.0 * Units.KmPerMile : 3.0;
        }

        // ---------- drawing helpers ----------

        void Box(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = Color.white;
        }

        void Text(Rect r, string s, int size, Color c, TextAnchor anchor, bool bold)
        {
            label.fontSize = size;
            label.alignment = anchor;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = c;
            GUI.Label(r, s, label);
        }

        /// <summary>Text that wraps onto more lines to stay inside its box.</summary>
        void Wrapped(Rect r, string s, int size, Color c, TextAnchor anchor, bool bold)
        {
            label.wordWrap = true;
            Text(r, s, size, c, anchor, bold);
            label.wordWrap = false;
        }

        bool Button(Rect r, string s, Color c, int size)
        {
            Box(r, c);
            button.fontSize = size;
            return GUI.Button(r, s, button);
        }

        static Texture2D BuildProfileTexture(RouteProfile route, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            Color32 clear = new Color32(255, 255, 255, 22);
            float max = Mathf.Max(1f, (float)route.MaxGainM);
            for (int x = 0; x < w; x++)
            {
                float d = (float)route.LengthM * x / (w - 1);
                float e = Mathf.Clamp01((float)route.ElevationGainAt(d) / max);
                int top = Mathf.RoundToInt(4 + e * (h - 10));
                float g = Mathf.Clamp01((float)route.GradePercentAt(d) / 14f);
                // flat stretches green, steep ones orange-red
                Color32 fill = Color.Lerp(new Color(0.36f, 0.75f, 0.5f, 0.95f), new Color(0.95f, 0.42f, 0.22f, 0.95f), g);
                for (int y = 0; y < h; y++) px[y * w + x] = y <= top ? fill : clear;
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
