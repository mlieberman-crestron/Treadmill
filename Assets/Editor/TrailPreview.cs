using System.IO;
using Treadmill.App.World;
using Treadmill.Core.Routes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Treadmill.EditorTools
{
    /// <summary>
    /// Renders still pictures of the trail without anyone having to walk it:
    /// run "Treadmill/Render trail preview" from the menu, or the "Trail preview"
    /// workflow. The pictures land in the "preview" folder next to Assets.
    /// </summary>
    public static class TrailPreview
    {
        const int Width = 960, Height = 720;

        /// <summary>Pictures of the Kalalau coast trail.</summary>
        [MenuItem("Treadmill/Render Kalalau preview")]
        public static void RenderKalalau()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            RouteProfile route = RouteLibrary.Kalalau();
            var world = new TrailWorld(route);
            Debug.Log("[preview] Kalalau world built in " + watch.ElapsedMilliseconds + " ms");
            long vertices = 0;
            foreach (MeshFilter f in Resources.FindObjectsOfTypeAll<MeshFilter>())
            {
                if (f.sharedMesh != null) vertices += f.sharedMesh.vertexCount;
            }
            Debug.Log("[preview] Kalalau " + (vertices / 3) + " triangles");

            RouteGeometry geo = world.Geometry;
            var rig = new CameraRig(geo);
            Directory.CreateDirectory("preview");
            // The boardwalk, the first climb, the gulches, the high point, the cliffs, the valley, the stream, the beach.
            float[] stops = { 5, 300, 450, 640, 708, 760, 900, 1150, 1400, 1435, 1700, 1800, 1960, 2200, 2400, 2700, 3000, 3400, 3700, 3745, 3800, 3880, 3905 };
            for (int i = 0; i < stops.Length; i++)
            {
                rig.Snap();
                rig.Update(stops[i], 0, 0);
                world.FollowCamera(rig.Position);
                world.Tick(stops[i], true, true);
                Shoot(rig.Camera, "kalalau_" + i.ToString("00") + "_at_" + Mathf.RoundToInt(stops[i]) + "m");
            }
            // Looking out to sea and back up at the cliffs from the traverse.
            foreach (float d in new[] { 1150f, 2300f })
            {
                rig.Snap();
                rig.Update(d, 0, 0);
                Transform t = rig.Camera.transform;
                Vector3 right = geo.RightAt(d), fwd = geo.ForwardAt(d);
                t.rotation = Quaternion.LookRotation((right + fwd * 0.6f).normalized + Vector3.down * 0.25f, Vector3.up);
                world.FollowCamera(t.position);
                Shoot(rig.Camera, "kalalau_sea_view_at_" + Mathf.RoundToInt(d) + "m");
                t.rotation = Quaternion.LookRotation((-right + fwd * 0.6f).normalized + Vector3.up * 0.2f, Vector3.up);
                Shoot(rig.Camera, "kalalau_cliff_view_at_" + Mathf.RoundToInt(d) + "m");
            }
            // Animals of the coast, posed beside the path.
            const float At = 1000;
            rig.Snap();
            rig.Update(At, 0, 0);
            world.FollowCamera(rig.Position);
            var rng = new System.Random(3);
            Figures.AnimalKind[] kinds = { Figures.AnimalKind.Goat, Figures.AnimalKind.Chicken, Figures.AnimalKind.Chicken, Figures.AnimalKind.Goat };
            float[] ahead = { 9f, 4.5f, 5.5f, 13f };
            float[] aside = { -2.6f, 1.0f, -0.9f, 2.4f };
            for (int k = 0; k < kinds.Length; k++)
            {
                Figures.AnimalModel a = Figures.Animal(world.Root, world.Lit, kinds[k], rng);
                a.Root.position = geo.GroundAt(At + ahead[k], aside[k]);
                a.Root.rotation = Quaternion.LookRotation(-geo.RightAt(At + ahead[k]) * Mathf.Sign(aside[k]), Vector3.up);
            }
            Shoot(rig.Camera, "kalalau_goats_and_chickens");

            Aerial(world, rig, geo, 1150, 260, "kalalau_air_first_climb");
            Aerial(world, rig, geo, 2300, 300, "kalalau_air_sea_cliffs");
            Aerial(world, rig, geo, 3800, 170, "kalalau_air_beach");
            Aerial(world, rig, geo, 300, 150, "kalalau_air_taro_fields");
            Debug.Log("[preview] Kalalau done");
        }

        /// <summary>Kalalau first (the new trail), then the mountain.</summary>
        public static void RenderAll()
        {
            RenderKalalau();
            Render();
        }

        [MenuItem("Treadmill/Render trail preview")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            RouteProfile route = RouteLibrary.EagleRidge();
            var world = new TrailWorld(route);
            Debug.Log("[preview] world built in " + watch.ElapsedMilliseconds + " ms");
            long vertices = 0;
            int meshes = 0;
            foreach (MeshFilter f in Resources.FindObjectsOfTypeAll<MeshFilter>())
            {
                if (f.sharedMesh == null) continue;
                vertices += f.sharedMesh.vertexCount;
                meshes++;
            }
            Debug.Log("[preview] " + meshes + " meshes, " + vertices + " vertices, " + (vertices / 3) + " triangles");

            RouteGeometry geo = world.Geometry;
            var rig = new CameraRig(geo);
            Directory.CreateDirectory("preview");

            // Views along the walk: the start, a trail post, the creek bridge, the pace glow,
            // the switchbacks, the stream through the rock staircase, the lake, the high country, the summit.
            float[] stops = { 5, 388, 240, 960, 1108, 1126, 1175, 1236, 1330, 1344, 1400, 1470, 2050, 2120, 2200, 2430, 2470, 2700, 2920, 3180, 3292 };
            for (int i = 0; i < stops.Length; i++)
            {
                rig.Snap();
                rig.Update(stops[i], 0, 0);
                world.FollowCamera(rig.Position);
                world.Tick(stops[i], true, true);
                Shoot(rig.Camera, "walk_" + i.ToString("00") + "_at_" + Mathf.RoundToInt(stops[i]) + "m");
            }

            // Company on the trail, posed so that everything is in one picture.
            const float At = 700;
            rig.Snap();
            rig.Update(At, 0, 0);
            world.FollowCamera(rig.Position);
            world.Tick(At, true, true);
            var rng = new System.Random(4);
            Figures.HikerModel coming = Figures.Hiker(world.Root, world.Lit, rng, "HI!");
            Stand(coming.Root, geo, At + 6f, -0.75f, true);
            coming.ArmR.localRotation = Quaternion.Euler(-158f, 0, 12f);
            coming.LegL.localRotation = Quaternion.Euler(24f, 0, 0);
            coming.LegR.localRotation = Quaternion.Euler(-24f, 0, 0);
            coming.Bubble.SetActive(true);
            coming.Bubble.transform.rotation = Quaternion.LookRotation(coming.Bubble.transform.position - rig.Position, Vector3.up);
            Figures.HikerModel slower = Figures.Hiker(world.Root, world.Lit, rng, "HELLO!");
            Stand(slower.Root, geo, At + 11f, 0.8f, false);
            slower.LegL.localRotation = Quaternion.Euler(-22f, 0, 0);
            slower.LegR.localRotation = Quaternion.Euler(22f, 0, 0);
            Figures.AnimalKind[] kinds = { Figures.AnimalKind.Deer, Figures.AnimalKind.Fox, Figures.AnimalKind.Rabbit, Figures.AnimalKind.Squirrel };
            float[] ahead = { 16f, 9f, 5.5f, 4.2f };
            float[] aside = { 4.5f, -3.4f, 2.2f, -1.6f };
            for (int k = 0; k < kinds.Length; k++)
            {
                Figures.AnimalModel a = Figures.Animal(world.Root, world.Lit, kinds[k], rng);
                Vector3 p = geo.GroundAt(At + ahead[k], aside[k]);
                a.Root.position = p;
                a.Root.rotation = Quaternion.LookRotation(-geo.RightAt(At + ahead[k]) * Mathf.Sign(aside[k]), Vector3.up);
            }
            for (int k = 0; k < 3; k++)
            {
                Figures.BirdModel b = Figures.Bird(world.Root, world.Lit, 0.5f, new Color32(70, 110, 190, 255), new Color32(50, 78, 130, 255));
                b.Root.position = geo.PointAt(At + 8f + k * 1.5f) + Vector3.up * (2.6f + k * 0.4f) + geo.RightAt(At) * (k - 1) * 1.4f;
                b.Root.rotation = Quaternion.LookRotation(geo.RightAt(At), Vector3.up);
                Figures.Flap(b, 35f - k * 30f);
            }
            Figures.BirdModel hawk = Figures.Bird(world.Root, world.Lit, 1.5f, new Color32(96, 70, 50, 255), new Color32(120, 92, 66, 255));
            hawk.Root.position = geo.PointAt(At + 22f) + Vector3.up * 8f;
            hawk.Root.rotation = Quaternion.LookRotation(geo.RightAt(At), Vector3.up) * Quaternion.Euler(0, 0, 18f);
            Shoot(rig.Camera, "life_on_the_trail");

            // From the air: the first set of switchbacks, and the stream down the rock staircase.
            Aerial(world, rig, geo, 1475, 150, "air_switchbacks");
            Aerial(world, rig, geo, 2170, 130, "air_rock_staircase");
            Aerial(world, rig, geo, 2470, 90, "air_lake");
            Debug.Log("[preview] done");
        }

        static void Stand(Transform figure, RouteGeometry geo, float d, float offset, bool facingBack)
        {
            figure.position = geo.PointAt(d) + geo.RightAt(d) * offset;
            figure.rotation = Quaternion.LookRotation(geo.ForwardAt(d) * (facingBack ? -1f : 1f), Vector3.up);
        }

        static void Aerial(TrailWorld world, CameraRig rig, RouteGeometry geo, float d, float height, string name)
        {
            Vector3 target = geo.PointAt(d);
            Transform t = rig.Camera.transform;
            t.position = target + new Vector3(0, height, -height * 0.8f);
            t.rotation = Quaternion.LookRotation(target - t.position, Vector3.up);
            world.FollowCamera(t.position);
            world.Tick(-1000, false, true);
            Shoot(rig.Camera, name);
        }

        static void Shoot(Camera camera, string name)
        {
            var target = new RenderTexture(Width, Height, 24) { antiAliasing = 4 };
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            File.WriteAllBytes(Path.Combine("preview", name + ".jpg"), picture.EncodeToJPG(62));
            Object.DestroyImmediate(picture);
            target.Release();
            Object.DestroyImmediate(target);
            Debug.Log("[preview] wrote " + name);
        }
    }
}
