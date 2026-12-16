using Treadmill.Core.Routes;
using UnityEngine;

namespace Treadmill.App.World
{
    /// <summary>
    /// The route in 3D: where the path is for each metre walked, and the height
    /// of the land anywhere around it. The map layout and the land itself come
    /// from the engine-free <see cref="TrailLayout"/> and <see cref="TrailTerrain"/>.
    /// </summary>
    public sealed class RouteGeometry
    {
        public const float PathHalfWidth = 1.3f;

        readonly RouteProfile route;
        readonly TrailLayout layout;
        readonly TrailTerrain terrain;

        public RouteGeometry(RouteProfile route)
        {
            this.route = route;
            layout = new TrailLayout(route);
            terrain = new TrailTerrain(layout);
        }

        public RouteProfile Route { get { return route; } }
        public TrailLayout Layout { get { return layout; } }
        public TrailTerrain Terrain { get { return terrain; } }
        /// <summary>True on a tropical sea-cliff route: different plants, colours, animals and sky.</summary>
        public bool Coast { get { return route.Theme == RouteTheme.TropicalCoast; } }

        /// <summary>Height of the sea's surface in the world (only meaningful where the terrain has a sea).</summary>
        public float SeaLevel { get { return (float)terrain.SeaLevel; } }

        /// <summary>True where the path is a wooden boardwalk rather than dirt.</summary>
        public bool OnBoardwalk(float d)
        {
            return route.Map != null && d < route.Map.BoardwalkEndM;
        }

        public float MinDistance { get { return (float)layout.MinDistance; } }
        public float MaxDistance { get { return (float)layout.MaxDistance; } }

        /// <summary>Centre of the path at a distance along the route (metres from the trailhead).</summary>
        public Vector3 PointAt(float d)
        {
            double x, z;
            layout.PointAt(d, out x, out z);
            return new Vector3((float)x, (float)terrain.PathHeight(d), (float)z);
        }

        public Vector3 ForwardAt(float d)
        {
            float h = (float)layout.HeadingAt(d);
            return new Vector3(Mathf.Sin(h), 0, Mathf.Cos(h));
        }

        public Vector3 RightAt(float d)
        {
            Vector3 fwd = ForwardAt(d);
            return new Vector3(fwd.z, 0, -fwd.x);
        }

        /// <summary>Ground position at a distance along the route and an offset to the right of the path.</summary>
        public Vector3 GroundAt(float d, float offset)
        {
            Vector3 p = PointAt(d);
            if (Mathf.Abs(offset) <= PathHalfWidth) return p + RightAt(d) * offset;
            p += RightAt(d) * offset;
            p.y = (float)terrain.HeightAt(p.x, p.z);
            return p;
        }

        /// <summary>The land's height at a map position.</summary>
        public float HeightAt(float x, float z)
        {
            return (float)terrain.HeightAt(x, z);
        }

        /// <summary>0 at the trailhead, 1 at the summit: drives treeline and snow.</summary>
        public float Altitude(float d)
        {
            // A coast trail never leaves the warm low country, however high the cliff.
            if (Coast) return Mathf.Clamp01(((float)terrain.PathHeight(d) - SeaLevel) / 450f);
            return Mathf.Clamp01(d / (float)route.LengthM);
        }

        /// <summary>True where a footbridge carries the path at this distance.</summary>
        public bool OnBridge(float d)
        {
            return BridgeAt(d) != null;
        }

        public StreamCrossing BridgeAt(float d)
        {
            var streams = terrain.Streams;
            for (int s = 0; s < streams.Count; s++)
            {
                var crossings = streams[s].Crossings;
                for (int c = 0; c < crossings.Count; c++)
                {
                    if (Mathf.Abs(d - (float)crossings[c].RouteM) <= (float)crossings[c].LengthM * 0.5f) return crossings[c];
                }
            }
            return null;
        }

        /// <summary>Route distance to the nearest hairpin, footbridge or other spot where nothing should be planted.</summary>
        public float DistanceToFeature(float d)
        {
            float best = 1e9f;
            foreach (var zone in layout.Zones)
            {
                foreach (double turn in zone.Turns) best = Mathf.Min(best, Mathf.Abs(d - (float)turn));
            }
            foreach (var stream in terrain.Streams)
            {
                foreach (var c in stream.Crossings) best = Mathf.Min(best, Mathf.Abs(d - (float)c.RouteM) - (float)c.LengthM * 0.5f);
            }
            return best;
        }
    }
}
