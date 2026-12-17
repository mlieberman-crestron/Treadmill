using System.Linq;
using Treadmill.Core.Routes;
using Treadmill.Core.Workout;
using NUnit.Framework;

namespace Treadmill.Core.Tests
{
    public class PacePlanTests
    {
        [Test]
        public void Plan_covers_the_route_without_gaps()
        {
            foreach (string id in RouteLibrary.Ids)
            {
                RouteProfile route = RouteLibrary.ById(id);
                var s = route.Pace.Stretches;
                Assert.That(s[0].StartM, Is.EqualTo(0).Within(1e-6));
                Assert.That(s[s.Count - 1].EndM, Is.EqualTo(route.LengthM).Within(1e-6));
                for (int i = 1; i < s.Count; i++) Assert.That(s[i].StartM, Is.EqualTo(s[i - 1].EndM).Within(1e-6));
                foreach (PaceStretch x in s) Assert.That(x.LengthM, Is.GreaterThanOrEqualTo(40), id + " " + x.Name);
            }
        }

        [Test]
        public void A_route_that_only_climbs_keeps_its_segment_paces()
        {
            RouteProfile route = RouteLibrary.EagleRidge();
            Assert.That(route.Pace.PushCount, Is.EqualTo(0));
            Assert.That(route.Pace.Stretches.Count, Is.EqualTo(route.Segments.Count));
            for (int i = 0; i < route.Segments.Count; i++) Assert.That(route.Pace.Stretches[i].Band, Is.EqualTo(route.Segments[i].Band));
        }

        [Test]
        public void Kalalau_downhills_are_push_and_recover_intervals()
        {
            RouteProfile route = RouteLibrary.Kalalau();
            PacePlan plan = route.Pace;
            Assert.That(plan.PushCount, Is.InRange(6, 12));
            var s = plan.Stretches;
            for (int i = 0; i < s.Count; i++)
            {
                if (!s[i].Interval) continue;
                if (!s[i].Recovery)
                {
                    // Every push is followed by its recovery, and lasts about a minute or two.
                    Assert.That(s[i].Band, Is.EqualTo(PaceBand.Push));
                    Assert.IsTrue(s[i + 1].Recovery);
                    Assert.That(s[i].LengthM, Is.InRange(70, 170));
                }
                else
                {
                    Assert.That(s[i].Band, Is.EqualTo(PaceBand.Steady));
                    Assert.That(s[i].LengthM, Is.InRange(45, 130));
                }
            }
            // The long drop to Hanakapi'ai is all intervals, and it really is downhill there.
            Assert.IsTrue(plan.At(2900).Interval);
            Assert.IsTrue(route.GradePercentAt(2900) < -3);
        }

        [Test]
        public void No_push_on_a_climb_or_in_the_cool_down()
        {
            RouteProfile route = RouteLibrary.Kalalau();
            foreach (PaceStretch x in route.Pace.Stretches.Where(x => x.Interval && !x.Recovery))
            {
                double drop = route.ElevationGainAt(x.StartM) - route.ElevationGainAt(x.EndM);
                Assert.IsTrue(drop > 0, x.Name + " at " + x.StartM + " climbs");
                Assert.IsTrue(x.EndM <= route.LengthM - 150 + 1e-6);
            }
            Assert.IsFalse(route.Pace.At(700).Interval);
            Assert.IsFalse(route.Pace.At(route.LengthM - 10).Interval && !route.Pace.At(route.LengthM - 10).Recovery);
        }

        [Test]
        public void Coach_announces_a_push_and_names_it()
        {
            RouteProfile route = RouteLibrary.Kalalau();
            PacePlan plan = route.Pace;
            int i = Enumerable.Range(0, plan.Stretches.Count).First(k => plan.Stretches[k].Interval);
            PaceStretch push = plan.Stretches[i];
            double kmh = PaceLevels.MinKmh(3, push.Band) + 0.1;

            PaceCue before = PaceCoach.CueFor(route, push.StartM - 20, kmh, 3);
            Assert.That(before.Kind, Is.EqualTo(PaceCueKind.Upcoming));
            Assert.That(before.Band, Is.EqualTo(PaceBand.Push));
            Assert.That(before.SegmentName, Does.StartWith("Downhill push"));

            PaceCue during = PaceCoach.CueFor(route, push.StartM + 10, kmh, 3);
            Assert.That(during.Kind, Is.EqualTo(PaceCueKind.OnPace));
            Assert.IsTrue(during.Interval);
            Assert.IsFalse(during.Recovery);

            // Half way through a short recovery there is still no warning of the next push.
            PaceStretch rest = plan.Stretches[i + 1];
            PaceCue resting = PaceCoach.CueFor(route, rest.StartM + rest.LengthM * 0.3, PaceLevels.MinKmh(3, rest.Band) + 0.1, 3);
            Assert.That(resting.Kind, Is.EqualTo(PaceCueKind.OnPace));
            Assert.IsTrue(resting.Recovery);
        }
    
        [Test]
        public void Stage_jumps_visit_every_stage_and_come_back()
        {
            RouteProfile route = RouteLibrary.Kalalau();
            var session = new WorkoutSession(route);
            var stretches = route.Pace.Stretches;
            // Forward: one press per stage after the first, each landing 25 m before the stage starts.
            for (int i = 1; i < stretches.Count; i++)
            {
                session.JumpTo(session.StageJumpTarget(1));
                Assert.That(session.DistanceM, Is.EqualTo(stretches[i].StartM - 25).Within(1e-6));
                Assert.That(PaceCoach.CueFor(route, session.DistanceM, 4, 3).SegmentName, Is.Not.Empty);
            }
            // One more goes to the last steps, and never ends the hike.
            session.JumpTo(session.StageJumpTarget(1));
            Assert.That(session.DistanceM, Is.EqualTo(route.LengthM - 25).Within(1e-6));
            session.JumpTo(session.StageJumpTarget(1));
            Assert.IsFalse(session.Finished);
            Assert.IsTrue(session.Jumped);
            // Back: each press moves back, down to the start.
            int presses = 0;
            while (session.DistanceM > 0 && presses++ < 100)
            {
                double before = session.DistanceM;
                session.JumpTo(session.StageJumpTarget(-1));
                Assert.That(session.DistanceM, Is.LessThan(before));
            }
            Assert.That(session.DistanceM, Is.EqualTo(0));
            Assert.That(presses, Is.InRange(stretches.Count - 1, stretches.Count + 1));
        }
    }
}
