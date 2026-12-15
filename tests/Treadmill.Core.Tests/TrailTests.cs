using System;
using NUnit.Framework;
using Treadmill.Core.Routes;

namespace Treadmill.Core.Tests
{
    public class TrailTests
    {
        static readonly RouteProfile Route = RouteLibrary.EagleRidge();
        static readonly TrailLayout Layout = new TrailLayout(Route);
        static readonly TrailTerrain Terrain = new TrailTerrain(Layout);

        [Test]
        public void SteepStretches_AreClimbedInSwitchbacks()
        {
            // Switchbacks, Rock staircase, and Ridge push + Summit scramble together.
            Assert.That(Layout.Zones.Count, Is.EqualTo(3));
            foreach (TrailLayout.Zone zone in Layout.Zones)
            {
                Assert.That(zone.Turns.Length, Is.GreaterThanOrEqualTo(2));
                foreach (double turn in zone.Turns)
                {
                    // Across a hairpin the walker ends up facing the other way along the hillside.
                    double before = Layout.HeadingAt(turn - TrailLayout.TurnLengthM);
                    double after = Layout.HeadingAt(turn + TrailLayout.TurnLengthM);
                    Assert.That(Math.Sign(before), Is.Not.EqualTo(Math.Sign(after)), "at " + turn);
                    Assert.That(Math.Abs(before - after), Is.GreaterThan(2.0), "at " + turn);
                }
            }
            Assert.That(Layout.InSwitchbacks(1500), Is.True);
            Assert.That(Layout.InSwitchbacks(700), Is.False);
        }

        [Test]
        public void Path_KeepsItsLengthAndNeverTurnsBackOnItself()
        {
            for (int i = 1; i < Layout.SampleCount; i++)
            {
                double dx = Layout.SampleX(i) - Layout.SampleX(i - 1), dz = Layout.SampleZ(i) - Layout.SampleZ(i - 1);
                // One metre walked is one metre on the map, so distance and incline are unchanged by the bends.
                Assert.That(Math.Sqrt(dx * dx + dz * dz), Is.EqualTo(TrailLayout.StepM).Within(1e-6));
                // The mountain is to the north and the path never heads south, so it cannot cross itself.
                Assert.That(dz, Is.GreaterThan(0), "at " + Layout.DistanceOfSample(i));
            }
        }

        [Test]
        public void Path_PartsFarApartAlongTheRoute_StayApartOnTheMap()
        {
            double closest = double.MaxValue;
            for (int i = 0; i < Layout.SampleCount; i += 2)
            {
                for (int j = i + 40; j < Layout.SampleCount; j += 2)
                {
                    double dx = Layout.SampleX(i) - Layout.SampleX(j), dz = Layout.SampleZ(i) - Layout.SampleZ(j);
                    closest = Math.Min(closest, Math.Sqrt(dx * dx + dz * dz));
                }
            }
            // Room for both legs of a hairpin, each with its level bench.
            Assert.That(closest, Is.GreaterThan(2 * TrailTerrain.BlendM));
        }

        [Test]
        public void Land_MeetsThePathAndIsLevelAcrossIt()
        {
            for (int i = 0; i < Layout.SampleCount; i += 3)
            {
                double d = Layout.DistanceOfSample(i);
                if (d > Route.LengthM) break;
                TerrainPoint centre = Terrain.Sample(Layout.SampleX(i), Layout.SampleZ(i));
                if (centre.StreamDistance < 8) continue; // footbridges span the stream beds
                Assert.That(centre.Height, Is.EqualTo(Terrain.PathHeight(d)).Within(0.04), "centre at " + d);
                double h = Layout.SampleHeading(i);
                foreach (double off in new[] { -1.3, 1.3 })
                {
                    TerrainPoint edge = Terrain.Sample(Layout.SampleX(i) + Math.Cos(h) * off, Layout.SampleZ(i) - Math.Sin(h) * off);
                    if (edge.StreamDistance < 8) continue;
                    // The dirt is drawn 5 cm above the land, so the land must not poke through it.
                    Assert.That(edge.Height - Terrain.PathHeight(d), Is.LessThan(0.045), "edge at " + d);
                    Assert.That(edge.Height - Terrain.PathHeight(d), Is.GreaterThan(-0.15), "edge at " + d);
                }
            }
        }

        [Test]
        public void Land_BetweenSwitchbackLegs_ClimbsFromTheLowerLegToTheUpper()
        {
            TrailLayout.Zone zone = Layout.Zones[0];
            // Half-way along two neighbouring legs.
            double lowerD = (zone.Turns[0] + zone.Turns[1]) / 2, upperD = (zone.Turns[1] + zone.Turns[2]) / 2;
            double x0, z0, x1, z1;
            Layout.PointAt(lowerD, out x0, out z0);
            Layout.PointAt(upperD, out x1, out z1);
            double low = Terrain.PathHeight(lowerD), high = Terrain.PathHeight(upperD);
            Assert.That(high, Is.GreaterThan(low + 3));
            double mid = Terrain.HeightAt((x0 + x1) / 2, (z0 + z1) / 2);
            Assert.That(mid, Is.InRange(low - 1.5, high + 1.5));
        }

        [Test]
        public void Streams_RunDownhillAndAreBridgedWhereverTheyMeetThePath()
        {
            Assert.That(Terrain.Streams.Count, Is.EqualTo(2));
            // The stream through the rock staircase is crossed on several legs.
            Assert.That(Terrain.Streams[0].Crossings.Count, Is.GreaterThanOrEqualTo(1));
            Assert.That(Terrain.Streams[1].Crossings.Count, Is.GreaterThanOrEqualTo(3));
            foreach (TrailStream stream in Terrain.Streams)
            {
                for (double t = -TrailStream.ReachM; t < TrailStream.ReachM; t += 1)
                {
                    Assert.That(stream.BedAt(t + 1), Is.GreaterThanOrEqualTo(stream.BedAt(t) - 1e-9));
                }
                foreach (StreamCrossing crossing in stream.Crossings)
                {
                    double x, z;
                    Layout.PointAt(crossing.RouteM, out x, out z);
                    TerrainPoint p = Terrain.Sample(x, z);
                    // Water under the bridge, with air between the two.
                    Assert.That(p.Wet, Is.True, "at " + crossing.RouteM);
                    Assert.That(Terrain.PathHeight(crossing.RouteM) - p.Height, Is.InRange(0.6, 3.0), "at " + crossing.RouteM);
                    Assert.That(crossing.LengthM, Is.InRange(5, 14));
                }
            }
        }

        [Test]
        public void Lake_LiesBesideAndBelowThePath()
        {
            TrailLake lake = Terrain.Lake;
            Assert.That(lake, Is.Not.Null);
            TerrainPoint middle = Terrain.Sample(lake.X, lake.Z);
            Assert.That(middle.Wet, Is.True);
            Assert.That(middle.Height, Is.LessThan(lake.Level - 1));
            Assert.That(middle.PathDistance, Is.GreaterThan(lake.Radius * 0.8));
            Assert.That(lake.Level, Is.LessThan(Layout.ElevationAt(lake.NearRouteM) - 1));
        }

        [Test]
        public void Land_IsTheSameEveryTime()
        {
            var again = new TrailTerrain(new TrailLayout(RouteLibrary.EagleRidge()));
            foreach (double x in new[] { -120.0, 0.0, 75.5 })
            {
                foreach (double z in new[] { 30.0, 900.0, 1500.0 })
                {
                    Assert.That(again.HeightAt(x, z), Is.EqualTo(Terrain.HeightAt(x, z)));
                }
            }
        }
    }
}
