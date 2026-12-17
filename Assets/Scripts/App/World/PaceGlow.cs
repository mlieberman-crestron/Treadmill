using System.Collections.Generic;
using Treadmill.Core.Routes;
using Treadmill.Core.Workout;
using UnityEngine;

namespace Treadmill.App.World
{
    /// <summary>
    /// The pace cue painted on the trail. For the last stretch before the pace
    /// changes, the path lights up in the colour of the pace that is coming:
    /// glowing edges, bars across the path, and a solid line where it changes.
    /// </summary>
    public sealed class PaceGlow
    {
        /// <summary>Same colours as the pace bands on screen: Stroll, Steady, Brisk, Push.</summary>
        public static readonly Color[] BandColors =
        {
            new Color(0.5f, 0.72f, 0.95f), new Color(0.4f, 0.84f, 0.55f), new Color(0.98f, 0.76f, 0.26f), new Color(0.97f, 0.48f, 0.3f),
        };

        const float AfterM = 22f;
        const float Lift = 0.09f;

        sealed class Stretch
        {
            public float ChangeM, LeadM;
            public GameObject Go;
            public Material Material;
        }

        readonly List<Stretch> stretches = new List<Stretch>();

        public PaceGlow(RouteGeometry geo, Transform root, Shader shader)
        {
            PacePlan plan = geo.Route.Pace;
            var stretches2 = plan.Stretches;
            for (int i = 0; i + 1 < stretches2.Count; i++)
            {
                if (stretches2[i + 1].Band == stretches2[i].Band) continue;
                float change = (float)stretches2[i].EndM;
                float lead = (float)plan.HeadsUpBeforeEndOf(i);
                // Stronger than the on-screen colour, so it still reads as that colour over brown dirt in daylight.
                Color.RGBToHSV(BandColors[(int)stretches2[i + 1].Band], out float hue, out float sat, out float val);
                Color color = Color.HSVToRGB(hue, Mathf.Min(1f, sat * 1.5f + 0.15f), 1f);
                var material = new Material(shader);
                material.SetFloat("_Intensity", 0f);
                GameObject go = Build(geo, change, lead, color).ToGameObject("Pace glow " + Mathf.RoundToInt(change), root, material, false);
                go.SetActive(false);
                stretches.Add(new Stretch { ChangeM = change, LeadM = lead, Go = go, Material = material });
            }
        }

        static MeshBuilder Build(RouteGeometry geo, float change, float lead, Color color)
        {
            var m = new MeshBuilder();
            float from = change - lead;
            float to = change + Mathf.Min(AfterM, lead * 0.5f);
            const float Step = 1f;
            const float Half = RouteGeometry.PathHalfWidth;
            for (float d = from; d < to; d += Step)
            {
                float d1 = d + Step;
                // Brighter the nearer the change, then a short tail in the new pace's colour.
                float k0 = Strength(d, from, change, to), k1 = Strength(d1, from, change, to);
                // A soft wash over the whole width, and a bright strip along each edge.
                Strip(m, geo, d, d1, -Half, Half, change, color, 0.34f * k0, 0.34f * k1);
                Strip(m, geo, d, d1, -Half, -Half + 0.28f, change, color, 1f * k0, 1f * k1);
                Strip(m, geo, d, d1, Half - 0.28f, Half, change, color, 1f * k0, 1f * k1);
            }
            // Bars across the path every 6 m, like the lights set into a crossing.
            for (float d = from + 6f; d < change - 1f; d += 6f)
            {
                float k = Strength(d, from, change, to);
                Strip(m, geo, d, d + 0.5f, -Half + 0.28f, Half - 0.28f, change, color, 0.85f * k, 0.85f * k);
            }
            // The change line itself.
            Strip(m, geo, change - 0.6f, change + 0.6f, -Half, Half, change, color, 1f, 1f);
            return m;
        }

        static float Strength(float d, float from, float change, float to)
        {
            if (d <= change) return Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(from, change, d));
            return Mathf.Lerp(0.8f, 0f, Mathf.InverseLerp(change, to, d));
        }

        static void Strip(MeshBuilder m, RouteGeometry geo, float d0, float d1, float off0, float off1, float change, Color color, float a0, float a1)
        {
            Vector3 p0 = geo.PointAt(d0) + Vector3.up * Lift, p1 = geo.PointAt(d1) + Vector3.up * Lift;
            Vector3 r0 = geo.RightAt(d0), r1 = geo.RightAt(d1);
            Color32 c0 = new Color(color.r, color.g, color.b, a0), c1 = new Color(color.r, color.g, color.b, a1);
            Vector2 u0 = new Vector2(change - d0, 0), u1 = new Vector2(change - d1, 0);
            m.QuadUv(p0 + r0 * off0, p1 + r1 * off0, p1 + r1 * off1, p0 + r0 * off1, u0, u1, u1, u0, c0, c1, c1, c0);
        }

        /// <summary>Lights the stretch that is coming up and fades it in and out with distance.</summary>
        public void Update(float distanceM, bool hiking)
        {
            for (int i = 0; i < stretches.Count; i++)
            {
                Stretch s = stretches[i];
                float before = s.ChangeM - distanceM;
                // Fully lit from the heads-up distance; visible a little earlier as it comes into view.
                float lead = s.LeadM, early = Mathf.Min(50f, lead), after = Mathf.Min(AfterM, lead * 0.5f);
                float intensity = 0;
                if (hiking && before < lead + early && before > -after)
                {
                    intensity = before > lead ? Mathf.InverseLerp(lead + early, lead, before)
                        : before >= 0 ? 1f
                        : Mathf.InverseLerp(-after, -after * 0.4f, before);
                }
                bool on = intensity > 0.001f;
                if (s.Go.activeSelf != on) s.Go.SetActive(on);
                if (on) s.Material.SetFloat("_Intensity", intensity);
            }
        }
    }
}
