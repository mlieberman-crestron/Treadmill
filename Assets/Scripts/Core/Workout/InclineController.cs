using System;
using Treadmill.Core.Ftms;

namespace Treadmill.Core.Workout
{
    /// <summary>
    /// Turns the trail's grade into incline commands, following the safety
    /// rules in the concept doc:
    ///  - changes are gradual (smoothed route grade, rate-limited commands),
    ///  - incline is capped per user and by the treadmill's own range,
    ///  - control pauses the moment the user changes incline on the console,
    ///  - nothing is sent while the belt is stopped, and the belt is never started.
    /// </summary>
    public sealed class InclineController
    {
        const double MinSecondsBetweenCommands = 2.0;
        const double ResendAfterSeconds = 25.0;
        const int MaxResends = 2;

        double lastCommandAt = -1000;
        int resends;

        /// <summary>The user's on/off switch for automatic incline.</summary>
        public bool Enabled = true;

        /// <summary>Share of the real trail grade to apply, 0.5 to 1.0.</summary>
        public double DifficultyScale = 1.0;

        /// <summary>User cap in percent, applied on top of the treadmill's range.</summary>
        public double MaxInclinePercent = 12.0;

        /// <summary>Set when the user changed incline on the treadmill itself. Cleared by <see cref="Resume"/>.</summary>
        public bool PausedByOverride { get; private set; }

        /// <summary>Set when the deck did not follow repeated commands.</summary>
        public bool NotResponding { get; private set; }

        /// <summary>The last incline sent to the treadmill, if any.</summary>
        public double? LastCommanded { get; private set; }

        public bool IsDriving { get { return Enabled && !PausedByOverride; } }

        /// <summary>What the deck should be at for this route grade, after scale, caps and rounding.</summary>
        public double TargetFor(double routeGradePercent, FtmsRange range)
        {
            double cap = Math.Min(range.Max, MaxInclinePercent);
            double raw = Math.Max(Math.Max(0, range.Min), Math.Min(cap, routeGradePercent * DifficultyScale));
            return Math.Min(cap, range.Quantize(raw));
        }

        /// <summary>
        /// Call every frame. Returns an incline to send to the treadmill, or null for no command.
        /// </summary>
        public double? Update(double now, double routeGradePercent, double beltSpeedKmh, double actualInclinePercent, FtmsRange range)
        {
            if (!IsDriving || beltSpeedKmh < 0.4) return null;
            if (now - lastCommandAt < MinSecondsBetweenCommands) return null;

            double cap = Math.Min(range.Max, MaxInclinePercent);
            double raw = Math.Max(Math.Max(0, range.Min), Math.Min(cap, routeGradePercent * DifficultyScale));
            double step = range.Step > 0 ? range.Step : 0.5;

            // Hysteresis: only move once the grade has drifted most of a step, so the
            // deck does not hunt back and forth around a rounding boundary.
            if (!LastCommanded.HasValue || Math.Abs(raw - LastCommanded.Value) >= step * 0.75)
            {
                double target = Math.Min(cap, range.Quantize(raw));
                if (!LastCommanded.HasValue || Math.Abs(target - LastCommanded.Value) > 1e-6)
                {
                    LastCommanded = target;
                    lastCommandAt = now;
                    resends = 0;
                    NotResponding = false;
                    return target;
                }
            }

            // The deck never got there: say it again a couple of times, then flag it.
            if (LastCommanded.HasValue && Math.Abs(actualInclinePercent - LastCommanded.Value) > step * 0.6)
            {
                if (now - lastCommandAt > ResendAfterSeconds)
                {
                    if (resends >= MaxResends)
                    {
                        NotResponding = true;
                        return null;
                    }
                    resends++;
                    lastCommandAt = now;
                    return LastCommanded;
                }
            }
            else
            {
                resends = 0;
                NotResponding = false;
            }
            return null;
        }

        /// <summary>The treadmill reported a new target incline (status 0x06).</summary>
        public void OnTreadmillTargetChanged(double percent)
        {
            if (!Enabled || !LastCommanded.HasValue) return;
            if (Math.Abs(percent - LastCommanded.Value) > 0.25) PausedByOverride = true;
        }

        /// <summary>Control was lost or the link dropped: start from a clean slate next time.</summary>
        public void Forget()
        {
            LastCommanded = null;
            resends = 0;
            NotResponding = false;
        }

        public void Resume()
        {
            PausedByOverride = false;
            Forget();
        }
    }
}
