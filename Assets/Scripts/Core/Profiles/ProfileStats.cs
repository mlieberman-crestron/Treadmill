using System;
using System.Collections.Generic;

namespace Treadmill.Core.Profiles
{
    /// <summary>Totals over a set of hikes.</summary>
    public struct HikeTotals
    {
        public int Hikes;
        public int Finished;
        public double DistanceM;
        public double ClimbedM;
        public double MovingTimeS;
        public double EnergyKcal;
    }

    /// <summary>Per-hiker statistics worked out from their saved hikes.</summary>
    public static class ProfileStats
    {
        public static HikeTotals Totals(IEnumerable<HikeRecord> hikes)
        {
            return TotalsWhere(hikes, h => true);
        }

        /// <summary>Totals for the hikes on or after a local calendar day.</summary>
        public static HikeTotals Since(IEnumerable<HikeRecord> hikes, DateTime firstDay)
        {
            DateTime from = firstDay.Date;
            return TotalsWhere(hikes, h => h.Day.HasValue && h.Day.Value >= from);
        }

        /// <summary>Monday of the week that holds the given day.</summary>
        public static DateTime WeekStart(DateTime today)
        {
            int back = ((int)today.DayOfWeek + 6) % 7;
            return today.Date.AddDays(-back);
        }

        /// <summary>
        /// Days in a row with at least one hike, counting back from today. A streak
        /// stays alive through today until the day is over, so a hike yesterday counts.
        /// </summary>
        public static int DayStreak(IEnumerable<HikeRecord> hikes, DateTime today)
        {
            var days = new HashSet<DateTime>();
            foreach (HikeRecord h in hikes) if (h.Day.HasValue) days.Add(h.Day.Value.Date);
            DateTime d = today.Date;
            if (!days.Contains(d)) d = d.AddDays(-1);
            int streak = 0;
            while (days.Contains(d))
            {
                streak++;
                d = d.AddDays(-1);
            }
            return streak;
        }

        /// <summary>The fastest finished hike of a route (least moving time), or null.</summary>
        public static HikeRecord BestOnRoute(IEnumerable<HikeRecord> hikes, string routeId)
        {
            HikeRecord best = null;
            foreach (HikeRecord h in hikes)
            {
                if (!h.Finished || h.RouteId != routeId || h.MovingTimeS <= 0) continue;
                if (best == null || h.MovingTimeS < best.MovingTimeS) best = h;
            }
            return best;
        }

        public static int TimesOnRoute(IEnumerable<HikeRecord> hikes, string routeId)
        {
            int n = 0;
            foreach (HikeRecord h in hikes) if (h.RouteId == routeId) n++;
            return n;
        }

        /// <summary>True if a finished hike beat every earlier finish of the same route (the first finish counts too).</summary>
        public static bool IsNewBest(IEnumerable<HikeRecord> earlier, HikeRecord hike)
        {
            if (hike == null || !hike.Finished) return false;
            HikeRecord best = BestOnRoute(earlier, hike.RouteId);
            return best == null || hike.MovingTimeS < best.MovingTimeS;
        }

        /// <summary>The latest hikes first, at most <paramref name="count"/>.</summary>
        public static List<HikeRecord> Recent(IList<HikeRecord> hikes, int count)
        {
            var list = new List<HikeRecord>();
            for (int i = hikes.Count - 1; i >= 0 && list.Count < count; i--) list.Add(hikes[i]);
            return list;
        }

        static HikeTotals TotalsWhere(IEnumerable<HikeRecord> hikes, Func<HikeRecord, bool> keep)
        {
            var t = new HikeTotals();
            foreach (HikeRecord h in hikes)
            {
                if (!keep(h)) continue;
                t.Hikes++;
                if (h.Finished) t.Finished++;
                t.DistanceM += h.DistanceM;
                t.ClimbedM += h.ClimbedM;
                t.MovingTimeS += h.MovingTimeS;
                t.EnergyKcal += h.EnergyKcal;
            }
            return t;
        }
    }
}
