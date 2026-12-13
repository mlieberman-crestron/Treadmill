# Treadmill Hike

A first-person treadmill app where you are the star: your real belt speed walks you up a mountain trail, the trail's grade sets your treadmill's incline, and your numbers fill the screen.

This is the first prototype: one hiking route on iPad, built in Unity 6.3 LTS, tested against a Spirit XT385.

## What works in this cut

- **One route, Eagle Ridge Summit.** a flat 300 m warm-up, then 3 km with about 190 m of climbing, from a trailhead meadow to a summit scramble at 14%.
- **Your belt speed moves you.** The camera walks the trail at the speed the treadmill reports.
- **The trail drives the incline.** The app asks the treadmill for control and sets the deck to the trail's grade, rounded to the treadmill's 0.5% steps, with a strength setting (50 to 100% of the real grade) and a cap you choose.
- **Big live stats.** Speed, incline, distance, metres climbed, time, calories, plus heart rate and zone when the treadmill reports it.
- **Pace cues instead of speed control.** The XT385 accepts speed commands but ignores them, so the app tells you what speed suits each stretch and warns you before it changes. You press the buttons. You pick a pace level from 1 to 9 on the start screen. It sets the speed range of four effort bands (Stroll, Steady, Brisk, Push), and each stretch of trail calls for one of them. Level 3 puts Brisk at 2.4 to 2.7 mph, and each level adds 0.5 mph.
- **A simulated treadmill.** It speaks the same Bluetooth bytes as the XT385, so the whole app runs in the Unity editor on Windows with no hardware.

Not in this cut: the selfie avatar, a direct heart-rate strap connection, saving workouts, and real art. The world is low-poly shapes generated from code.

## Safety rules the app follows

- It never starts the belt and never sends a speed command.
- It sends nothing while the belt is stopped.
- Incline changes are gradual, and limited by your cap and the treadmill's own range.
- If you change incline on the treadmill's own buttons, the app lets go and waits for you to tap **Resume auto incline**.
- When the hike ends, it lowers the deck back to 0%.

The treadmill's stop key always wins.

## Try it on a PC (no treadmill, no iPad)

1. Install [Unity Hub](https://unity.com/download) and Unity **6000.3.30f1** (Unity 6.3 LTS). Add the **iOS Build Support** module if you plan to build for iPad.
2. Open this folder as a project in Unity Hub.
3. Press **Play**. Any scene works, including the empty one Unity opens with; the app builds itself from code.
4. Choose **Try with a simulated treadmill**, then **Start hike**.
5. Use the simulated console panel on the right: **Start** the belt, and **+** / **–** for speed. Up and down arrows and the space bar do the same. **Fast forward** speeds the hike up for testing, and the **Incline** keys let you test the "you took over" behaviour.

The first time Unity opens the project it creates `.meta` files and fills in `ProjectSettings/`. Commit those.

## Run it on the iPad with the treadmill

See [docs/ios-build-setup.md](docs/ios-build-setup.md) for the one-time setup. After that, the **iOS TestFlight** workflow in the Actions tab builds the app in the cloud and sends it to TestFlight.

On the iPad:

1. Close any other app that talks to the treadmill (Zwift, Kinomap, nRF Connect). A treadmill accepts one connection at a time.
2. Open the app, tap **Connect treadmill**, and allow Bluetooth.
3. Tap **Start hike**, then start the belt on the treadmill.

If something looks wrong, tap **Bluetooth log** to see the raw messages going to and from the treadmill.

## How the code is laid out

| Folder | What it holds |
| --- | --- |
| `Assets/Scripts/Core` | Pure C# with no Unity dependency: FTMS encoding and parsing, the treadmill client, the simulated treadmill, the route, the incline controller, pace cues. |
| `Assets/Scripts/App` | Unity side: the procedural trail, camera, on-screen UI, and the iOS Bluetooth transport. |
| `Assets/Plugins/iOS/TreadmillBle.mm` | The CoreBluetooth bridge. |
| `Assets/Editor` | The command-line build and the Xcode project patch (Bluetooth permission text). |
| `tests/Treadmill.Core.Tests` | Tests for the core logic. Run with `dotnet test tests/Treadmill.Core.Tests`; no Unity needed. |

## Treadmill facts this is built on

From a hands-on nRF Connect test of the Spirit XT385 (Bluetooth name `XT385`):

- Fitness Machine Service `0x1826`. Treadmill Data `0x2ACD` notifies speed, distance, incline, elevation gain, energy and elapsed time.
- Speed range 0.5 to 20 km/h in 0.1 steps. Incline 0 to 15% in 0.5 steps.
- Control Point `0x2AD9`: Request Control (`00`) then Set Target Inclination (`03` + sint16 in 0.1% units, so `03 32 00` is 5%) moves the deck while the belt is running.
- Set Target Speed (`02`) is accepted and ignored.
- Machine Status `0x2ADA` notifies start and pause.
