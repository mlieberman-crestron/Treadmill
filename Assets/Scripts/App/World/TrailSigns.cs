using Treadmill.Core.Routes;
using Treadmill.Core.Workout;
using UnityEngine;

namespace Treadmill.App.World
{
    /// <summary>
    /// Wooden posts beside the trail, one every quarter mile (or half kilometre),
    /// showing the altitude there and how far is left to the summit.
    /// </summary>
    public sealed class TrailSigns
    {
        static readonly Color32 Post = new Color32(104, 78, 52, 255);
        static readonly Color32 Board = new Color32(72, 54, 38, 255);
        static readonly Color32 Rim = new Color32(118, 90, 60, 255);
        static readonly Color32 Lettering = new Color32(246, 238, 214, 255);
        static readonly Color32 Small = new Color32(232, 196, 110, 255);

        readonly RouteGeometry geo;
        readonly Transform root;
        readonly Material lit;
        GameObject current;
        bool builtImperial;

        public TrailSigns(RouteGeometry geo, Transform root, Material lit)
        {
            this.geo = geo;
            this.root = root;
            this.lit = lit;
        }

        /// <summary>Builds the posts, or rebuilds them when the units setting has changed.</summary>
        public void Show(bool imperial)
        {
            if (current != null && builtImperial == imperial) return;
            if (current != null) Object.Destroy(current);
            builtImperial = imperial;

            var m = new MeshBuilder();
            RouteProfile route = geo.Route;
            double spacing = imperial ? Units.KmPerMile * 250.0 : 500.0;
            for (double mark = spacing; mark < route.LengthM - 60; mark += spacing)
            {
                // Step clear of hairpins and footbridges; the sign shows the figures for where it really stands.
                float d = (float)mark;
                for (int tries = 0; tries < 12 && geo.DistanceToFeature(d) < 14f; tries++) d += 6f;
                double left = route.LengthM - d;
                string altitude = Grouped(route.StartElevationM + route.ElevationGainAt(d), imperial) + " " + Units.HeightUnit(imperial);
                string remaining = (imperial ? (left / 1000.0 / Units.KmPerMile).ToString("0.00") : (left / 1000.0).ToString("0.0"))
                    + " " + Units.DistanceUnit(imperial) + " TO GO";
                AddSign(m, d, altitude, remaining);
            }
            current = m.ToGameObject("Trail posts", root, lit);
        }

        static string Grouped(double metres, bool imperial)
        {
            double v = System.Math.Round(imperial ? metres * Units.FeetPerMetre : metres);
            return v.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
        }

        void AddSign(MeshBuilder m, float d, string top, string bottom)
        {
            const float BoardW = 2.0f, BoardH = 1.0f, Bottom = 1.15f;
            // On the right of the path, turned a little to face a walker coming up the trail.
            Vector3 fwd = geo.ForwardAt(d), right = geo.RightAt(d);
            Vector3 centre = geo.PointAt(d) + right * (RouteGeometry.PathHalfWidth + 1.25f);
            Vector3 facing = (-fwd - right * 0.3f).normalized;
            Vector3 across = Vector3.Cross(facing, Vector3.up).normalized; // the reader's left-to-right

            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 foot = centre + across * (s * (BoardW * 0.5f - 0.14f)) - facing * 0.08f;
                float ground = geo.HeightAt(foot.x, foot.z);
                float topY = centre.y + Bottom + BoardH + 0.12f;
                m.Box(new Vector3(foot.x, (ground - 0.3f + topY) * 0.5f, foot.z), across * 0.06f, Vector3.up * ((topY - ground + 0.3f) * 0.5f), facing * 0.06f, Post);
            }
            Vector3 board = centre + Vector3.up * (Bottom + BoardH * 0.5f);
            m.Box(board, across * (BoardW * 0.5f), Vector3.up * (BoardH * 0.5f), facing * 0.035f, Board);
            m.Box(board + Vector3.up * (BoardH * 0.5f + 0.03f), across * (BoardW * 0.5f + 0.05f), Vector3.up * 0.03f, facing * 0.06f, Rim);

            Vector3 face = board + facing * 0.04f;
            float bigPixel = Mathf.Min(0.05f, (BoardW - 0.24f) / (top.Length * 6f - 1f));
            float smallPixel = Mathf.Min(0.03f, (BoardW - 0.24f) / (bottom.Length * 6f - 1f));
            PixelFont.Draw(m, top, face + Vector3.up * 0.2f, across, Vector3.up, facing, bigPixel, Lettering);
            PixelFont.Draw(m, bottom, face - Vector3.up * 0.27f, across, Vector3.up, facing, smallPixel, Small);
        }
    }
}
