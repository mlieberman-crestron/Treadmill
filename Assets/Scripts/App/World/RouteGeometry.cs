using Treadmill.Core.Routes;
using UnityEngine;

namespace Treadmill.App.World
{
    /// <summary>
    /// Lays the route's distance/elevation profile out in 3D: a gently winding
    /// centre line, plus the height of the ground at any point beside it.
    /// </summary>
    public sealed class RouteGeometry
    {
        public const float LeadInM = 80f;
        public const float RunOutM = 140f;
        public const float PathHalfWidth = 1.3f;
        const float Step = 2f;

        readonly RouteProfile route;
        readonly Vector3[] points;
        readonly float[] headings;

        public RouteGeometry(RouteProfile route)
        {
            this.route = route;
            int n = Mathf.CeilToInt((LeadInM + (float)route.LengthM + RunOutM) / Step) + 2;
            points = new Vector3[n];
            headings = new float[n];
            Vector2 xz = Vector2.zero;
            for (int i = 0; i < n; i++)
            {
                float d = -LeadInM + i * Step;
                float h = HeadingAt(d);
                headings[i] = h;
                points[i] = new Vector3(xz.x, (float)route.ElevationGainAt(d), xz.y);
                xz += new Vector2(Mathf.Sin(h), Mathf.Cos(h)) * Step;
            }
        }

        public RouteProfile Route { get { return route; } }
        public float MinDistance { get { return -LeadInM; } }
        public float MaxDistance { get { return (float)route.LengthM + RunOutM; } }

        static float HeadingAt(float d)
        {
            // Gentle S-bends: the tightest radius stays near 90 m, wider than the terrain strip.
            return 0.85f * Mathf.Sin(d / 190f) + 0.45f * Mathf.Sin(d / 83f + 1.3f);
        }

        /// <summary>Centre of the path at a distance along the route (metres from the trailhead).</summary>
        public Vector3 PointAt(float d)
        {
            float f = Mathf.Clamp((d + LeadInM) / Step, 0, points.Length - 1.001f);
            int i = (int)f;
            return Vector3.Lerp(points[i], points[i + 1], f - i);
        }

        public Vector3 ForwardAt(float d)
        {
            float f = Mathf.Clamp((d + LeadInM) / Step, 0, points.Length - 1.001f);
            int i = (int)f;
            float h = Mathf.Lerp(headings[i], headings[i + 1], f - i);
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
            Vector3 p = PointAt(d) + RightAt(d) * offset;
            float a = Mathf.Abs(offset);
            if (a <= PathHalfWidth) return p;

            float t = a - PathHalfWidth;
            // The trail is cut into a hillside: one side rises, the other falls away,
            // and which side is which drifts along the route.
            float tilt = 0.16f + 0.2f * Mathf.Sin(d / 230f);
            float side = -Mathf.Sign(offset) * t * tilt;
            float bowl = t * t * 0.0035f;
            float amp = Mathf.Min(t * 0.3f, 9f);
            float noise = (Mathf.PerlinNoise(p.x * 0.028f + 500f, p.z * 0.028f + 500f) - 0.5f) * 2f * amp
                + (Mathf.PerlinNoise(p.x * 0.11f + 90f, p.z * 0.11f + 90f) - 0.5f) * Mathf.Min(t * 0.25f, 1.6f);
            p.y += side + bowl + noise;
            return p;
        }
    }
}
