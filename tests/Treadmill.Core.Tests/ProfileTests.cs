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
