using System;
using System.Collections.Generic;
using NUnit.Framework;
using Treadmill.Core.Profiles;
using Treadmill.Core.Routes;
using Treadmill.Core.Workout;

namespace Treadmill.Core.Tests
{
    public class ProfileTests
    {
        static HikeRecord Hike(string day, string route, bool finished, double movingS, double distanceM = 1000, double climbedM = 50)
        {
            return new HikeRecord { LocalDay = day, RouteId = route, Finished = finished, MovingTimeS = movingS, DistanceM = distanceM, ClimbedM = climbedM };
        }

        [Test]
        public void Create_MakesTwoHikersWithOwnIdsAndColours()
        {
            ProfileBook book = ProfileBook.Create("Mitch", "Hiker 2");
            Assert.That(book.Profiles.Count, Is.EqualTo(2));
            Assert.That(book.Active.Name, Is.EqualTo("Mitch"));
            Assert.That(book.Profiles[0].Id, Is.Not.EqualTo(book.Profiles[1].Id));
            Assert.That(book.Profiles[0].Color, Is.Not.EqualTo(book.Profiles[1].Color));
            Assert.That(book.Select(book.Profiles[1].Id), Is.True);
            Assert.That(book.Active.Name, Is.EqualTo("Hiker 2"));
            Assert.That(book.Select("nobody"), Is.False);
            Assert.That(book.Active.Name, Is.EqualTo("Hiker 2"));
        }

        [Test]
        public void Add_StopsAtTheLimit()
        {
            ProfileBook book = ProfileBook.Create("A");
            for (int i = 0; i < 10; i++) book.Add("X");
            Assert.That(book.Profiles.Count, Is.EqualTo(ProfileBook.MaxProfiles));
            Assert.That(book.CanAdd, Is.False);
        }

        [Test]
        public void CleanName_TrimsAndFallsBack()
        {
            Assert.That(UserProfile.CleanName("  Ann  ", "x"), Is.EqualTo("Ann"));
            Assert.That(UserProfile.CleanName("   ", "Hiker 2"), Is.EqualTo("Hiker 2"));
            Assert.That(UserProfile.CleanName(new string('a', 40), "x").Length, Is.EqualTo(UserProfile.MaxNameLength));
        }

        [Test]
        public void Sanitize_RepairsABrokenFile()
        {
            var book = new ProfileBook { ActiveId = "gone" };
            book.Profiles.Add(new UserProfile { Id = "", Name = "", PaceLevel = 40, MaxHeartRate = 20, InclineStrength = 3, Hikes = null });
            book.Profiles.Add(new UserProfile { Id = "", Name = "B", Color = -1 });
            book.Sanitize("Mitch");
            Assert.That(book.Profiles[0].Id, Is.Not.EqualTo(book.Profiles[1].Id));
            Assert.That(book.Active, Is.SameAs(book.Profiles[0]));
            UserProfile p = book.Profiles[0];
            Assert.That(p.PaceLevel, Is.EqualTo(PaceLevels.Max));
            Assert.That(p.MaxHeartRate, Is.EqualTo(120));
            Assert.That(p.InclineStrength, Is.EqualTo(1.0));
            Assert.That(p.Hikes, Is.Not.Null);
            Assert.That(book.Profiles[1].Color, Is.InRange(0, ProfileBook.ColorCount - 1));

            var empty = new ProfileBook { Profiles = null };
            empty.Sanitize("Mitch");
            Assert.That(empty.Active.Name, Is.EqualTo("Mitch"));
        }

        [Test]
        public void Record_CopiesTheSession()
        {
            RouteProfile route = RouteLibrary.EagleRidge();
            var s = new WorkoutSession(route);
            for (int i = 0; i < 3000 && !s.Finished; i++) s.Update(1, 5.0, 3, -1, 130, 180);
            Assert.That(s.Finished, Is.True);
            Assert.That(HikeRecord.WorthKeeping(s), Is.True);
            HikeRecord r = HikeRecord.From(s, new DateTime(2026, 12, 16, 7, 30, 0, DateTimeKind.Local), 4, 0.8);
            Assert.That(r.RouteId, Is.EqualTo(route.Id));
            Assert.That(r.Finished, Is.True);
            Assert.That(r.LocalDay, Is.EqualTo("2026-12-16"));
            Assert.That(r.Day, Is.EqualTo(new DateTime(2026, 12, 16)));
            Assert.That(r.DistanceM, Is.EqualTo(route.LengthM).Within(1e-6));
            Assert.That(r.ClimbedM, Is.EqualTo(s.ClimbedM));
            Assert.That(r.AverageHeartRate, Is.EqualTo(130));
            Assert.That(r.PaceLevel, Is.EqualTo(4));
            Assert.That(r.ZoneSeconds, Is.Not.SameAs(s.ZoneSeconds));

            var shortOne = new WorkoutSession(route);
            shortOne.Update(30, 5.0, 0, -1);
            Assert.That(HikeRecord.WorthKeeping(shortOne), Is.False);
        }

        [Test]
        public void Totals_WeekAndStreak()
        {
            var hikes = new List<HikeRecord>
            {
                Hike("2026-12-01", "eagle-ridge", true, 2400),
                Hike("2026-12-14", "kalalau", false, 900),
                Hike("2026-12-15", "eagle-ridge", true, 2300),
                Hike("2026-12-16", "eagle-ridge", false, 600),
            };
            HikeTotals all = ProfileStats.Totals(hikes);
            Assert.That(all.Hikes, Is.EqualTo(4));
            Assert.That(all.Finished, Is.EqualTo(2));
            Assert.That(all.DistanceM, Is.EqualTo(4000));

            DateTime wed = new DateTime(2026, 12, 16);
            Assert.That(ProfileStats.WeekStart(wed), Is.EqualTo(new DateTime(2026, 12, 14)));
            Assert.That(ProfileStats.WeekStart(new DateTime(2026, 12, 20)), Is.EqualTo(new DateTime(2026, 12, 14)));
            Assert.That(ProfileStats.Since(hikes, ProfileStats.WeekStart(wed)).Hikes, Is.EqualTo(3));

            Assert.That(ProfileStats.DayStreak(hikes, wed), Is.EqualTo(3));
            // No hike yet today: yesterday's streak still stands.
            Assert.That(ProfileStats.DayStreak(hikes.GetRange(0, 3), wed), Is.EqualTo(2));
            Assert.That(ProfileStats.DayStreak(hikes, new DateTime(2026, 12, 19)), Is.EqualTo(0));
        }

        [Test]
        public void BestOnRoute_IgnoresUnfinishedAndOtherTrails()
        {
            var hikes = new List<HikeRecord>
            {
                Hike("2026-12-01", "eagle-ridge", true, 2400),
                Hike("2026-12-02", "eagle-ridge", false, 600),
                Hike("2026-12-03", "kalalau", true, 1500),
                Hike("2026-12-04", "eagle-ridge", true, 2300),
            };
            Assert.That(ProfileStats.BestOnRoute(hikes, "eagle-ridge").MovingTimeS, Is.EqualTo(2300));
            Assert.That(ProfileStats.TimesOnRoute(hikes, "eagle-ridge"), Is.EqualTo(3));
            Assert.That(ProfileStats.BestOnRoute(hikes, "nowhere"), Is.Null);

            Assert.That(ProfileStats.IsNewBest(hikes, Hike("2026-12-05", "eagle-ridge", true, 2200)), Is.True);
            Assert.That(ProfileStats.IsNewBest(hikes, Hike("2026-12-05", "eagle-ridge", true, 2350)), Is.False);
            Assert.That(ProfileStats.IsNewBest(hikes, Hike("2026-12-05", "eagle-ridge", false, 100)), Is.False);
            Assert.That(ProfileStats.IsNewBest(hikes, Hike("2026-12-05", "new-trail", true, 9000)), Is.True);

            List<HikeRecord> recent = ProfileStats.Recent(hikes, 2);
            Assert.That(recent[0].LocalDay, Is.EqualTo("2026-12-04"));
            Assert.That(recent.Count, Is.EqualTo(2));
        }
    }
}

namespace Treadmill.Core.Tests
{
    public class HistoryTests
    {
        [Test]
        public void ZonesFromMax_MatchThePercentages()
        {
            HeartZoneSet z = HeartZoneSet.FromMax(180);
            Assert.That(z.Starts, Is.EqualTo(new[] { 90, 108, 126, 144, 162 }));
            for (int bpm = 60; bpm < 200; bpm++) Assert.That(z.ZoneFor(bpm), Is.EqualTo(HeartRateZones.ZoneFor(bpm, 180)), "bpm " + bpm);
            Assert.That(z.RangeText(2), Is.EqualTo("108–125"));
            Assert.That(z.RangeText(5), Is.EqualTo("162+"));
        }

        [Test]
        public void AdjustZone_StaysBetweenNeighbours()
        {
            int[] s = HeartZoneSet.FromMax(180).Starts;
            int[] up = HeartZoneSet.Adjust(s, 2, 100);
            Assert.That(up[1], Is.EqualTo(125));
            int[] down = HeartZoneSet.Adjust(s, 1, -100);
            Assert.That(down[0], Is.EqualTo(HeartZoneSet.LowestBpm));
            Assert.That(HeartZoneSet.Valid(up) && HeartZoneSet.Valid(down), Is.True);
        }

        [Test]
        public void CustomZones_DriveTheSession()
        {
            var p = new UserProfile { MaxHeartRate = 180, CustomZones = true, ZoneStartBpm = new[] { 100, 120, 135, 150, 165 } };
            p.Sanitize();
            Assert.That(p.CustomZones, Is.True);
            Assert.That(p.Zones.ZoneFor(130), Is.EqualTo(2));

            var s = new WorkoutSession(RouteLibrary.EagleRidge()) { Zones = p.Zones };
            s.Update(60, 5, 0, -1, 130, 180);
            Assert.That(s.ZoneSeconds[2], Is.EqualTo(60).Within(1e-9));

            var broken = new UserProfile { CustomZones = true, ZoneStartBpm = new[] { 150, 120 } };
            broken.Sanitize();
            Assert.That(broken.CustomZones, Is.False);
            Assert.That(HeartZoneSet.Valid(broken.ZoneStartBpm), Is.True);
        }

        [Test]
        public void Trace_AveragesStepsAndHalvesOnLongHikes()
        {
            var s = new WorkoutSession(RouteLibrary.EagleRidge());
            for (int i = 0; i < 10; i++) s.Update(1, 4, 5, -1, 120);
            for (int i = 0; i < 10; i++) s.Update(1, 6, 5, -1, 0);
            Assert.That(s.TraceSpeedKmh.Count, Is.EqualTo(2));
            Assert.That(s.TraceSpeedKmh[0], Is.EqualTo(4).Within(1e-4));
            Assert.That(s.TraceHeartRate[0], Is.EqualTo(120).Within(1e-4));
            Assert.That(s.TraceHeartRate[1], Is.EqualTo(0));
            Assert.That(s.TraceClimbedM[1], Is.EqualTo((float)s.ClimbedM).Within(1e-3));

            var slow = new WorkoutSession(RouteLibrary.EagleRidge());
            for (int i = 0; i < 4 * 3600; i++) slow.Update(1, 0.5, 0, -1, 100);
            Assert.That(slow.TraceSpeedKmh.Count, Is.LessThanOrEqualTo(WorkoutSession.MaxTraceSamples));
            Assert.That(slow.TraceStepS, Is.EqualTo(20));
            Assert.That(slow.TraceSpeedKmh.Count * slow.TraceStepS, Is.EqualTo(4 * 3600).Within(slow.TraceStepS));
            Assert.That(slow.TraceSpeedKmh[5], Is.EqualTo(0.5).Within(1e-4));

            HikeRecord r = HikeRecord.From(slow, DateTime.Now, 3, 1);
            Assert.That(r.HasTrace, Is.True);
            Assert.That(r.TraceClimbedM.Length, Is.EqualTo(r.TraceSpeedKmh.Length));
        }
    }
}
