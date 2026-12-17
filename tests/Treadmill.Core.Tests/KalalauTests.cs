using System;
using NUnit.Framework;
using Treadmill.Core.Routes;
using Treadmill.Core.Workout;

namespace Treadmill.Core.Tests
{
    public class KalalauTests
    {
        static readonly RouteProfile Route = RouteLibrary.Kalalau();
        static readonly TrailLayout Layout = new TrailLayout(Route);
        static readonly TrailTerrain Terrain = new TrailTerrain(Layout);

        [Test]
        public void Route_MatchesTheRealTrail()
        {
            // Two miles from the Ke'e trailhead to the stream, plus the boardwalk in and the walk onto the beach.
            Assert.That(Route.LengthM, Is.InRange(3800, 4000));
            double trailhead = Data.TrailheadM();
            Assert.That(Route.LengthM - trailhead, Is.InRange(3219, 3400));
            // Up to roughly 500 ft above the sea, and back down to the beach.
            Assert.That(Route.StartElevationM + Route.MaxGainM, Is.InRange(140, 185));
            Assert.That(Route.StartElevationM + Route.ElevationGainAt(Route.LengthM), Is.InRange(1, 4));
            Assert.That(Route.TotalAscentM, Is.InRange(170, 240));
            Assert.That(Route.Segments[Route.Segments.Count - 1].LengthM, Is.GreaterThan(40));
        }

        static class Data
        {
            public static double TrailheadM() { return Treadmill.Core.Routes.Data.KalalauData.TrailheadM; }
        }

        [Test]
        public void Boardwalk_IsFlat_AndDescentsAreNegative()
        {
            Assert.That(Math.Abs(Route.GradePercentAt(200)), Is.LessThan(0.5));
            Assert.That(Route.GradePercentAt(3000), Is.LessThan(-3));
        }

        [Test]
        public void Path_FollowsTheMapLine_OneMetrePerMetre()
        {
            Assert.That(Layout.Zones.Count, Is.EqualTo(0));
            double worst = 0;
            for (int i = 1; i < Layout.SampleCount; i++)
            {
                double dx = Layout.SampleX(i) - Layout.SampleX(i - 1), dz = Layout.SampleZ(i) - Layout.SampleZ(i - 1);
                double step = Math.Sqrt(dx * dx + dz * dz);
                worst = Math.Max(worst, Math.Abs(step - 1));
                Assert.That(Math.Abs(Layout.SampleHeading(i) - Layout.SampleHeading(i - 1)), Is.LessThan(0.35), "turn at " + Layout.DistanceOfSample(i));
            }
            Assert.That(worst, Is.LessThan(0.03));
            double x, z;
            Layout.PointAt(1000, out x, out z);
            Assert.That(x, Is.EqualTo(Treadmill.Core.Routes.Data.KalalauData.X[200]).Within(3));
            Assert.That(z, Is.EqualTo(Treadmill.Core.Routes.Data.KalalauData.Z[200]).Within(3));
        }

        [Test]
        public void Land_IsLevelOnThePath_CliffAboveAndSeaBelow()
        {
            Assert.That(Terrain.HasSea, Is.True);
            foreach (double d in new[] { 300.0, 1000, 1800, 2200, 2900, 3500 })
            {
                double x, z;
                Layout.PointAt(d, out x, out z);
                Assert.That(Terrain.HeightAt(x, z), Is.EqualTo(Terrain.PathHeight(d)).Within(0.35), "on the path at " + d);
            }
            // On the sea cliffs: the land climbs on the left and has fallen into the sea 85 m to the right.
            foreach (double d in new[] { 2100.0, 2200, 2300, 2400 })
            {
                double x, z;
                Layout.PointAt(d, out x, out z);
                double h = Layout.HeadingAt(d);
                double rx = Math.Cos(h), rz = -Math.Sin(h);
                Assert.That(Terrain.HeightAt(x - rx * 40, z - rz * 40), Is.GreaterThan(Terrain.PathHeight(d) + 10), "uphill at " + d);
                Assert.That(Terrain.HeightAt(x + rx * 88, z + rz * 88), Is.LessThan(Terrain.SeaLevel + 2), "sea at " + d);
            }
        }

        [Test]
        public void Beach_RunsIntoTheSea()
        {
            double end = Route.LengthM;
            Assert.That(Terrain.PathHeight(end), Is.GreaterThan(Terrain.SeaLevel + 1));
            Assert.That(Terrain.PathHeight(end + 40), Is.LessThan(Terrain.SeaLevel));
        }

        [Test]
        public void HanakapiaiStream_CrossesThePath()
        {
            Assert.That(Terrain.Streams.Count, Is.EqualTo(3));
            TrailStream stream = Terrain.Streams[2];
            Assert.That(stream.Crossings.Count, Is.GreaterThanOrEqualTo(1));
            bool near = false;
            foreach (StreamCrossing c in stream.Crossings) near |= Math.Abs(c.RouteM - Treadmill.Core.Routes.Data.KalalauData.StreamM) < 6;
            Assert.That(near, Is.True);
        }

        [Test]
        public void Incline_NeverGoesBelowZero_OnTheWayDown()
        {
            var incline = new InclineController();
            var range = new Treadmill.Core.Ftms.FtmsRange(0, 15, 0.5);
            Assert.That(incline.TargetFor(Route.GradePercentAt(3000), range), Is.EqualTo(0));
            Assert.That(incline.TargetFor(Route.GradePercentAt(1000), range), Is.GreaterThan(5));
        }

        [Test]
        public void EveryRouteInTheLibrary_Loads()
        {
            foreach (string id in RouteLibrary.Ids) Assert.That(RouteLibrary.ById(id).Id, Is.EqualTo(id));
        }
    }
}
