using UnityEngine;

namespace Treadmill.App.World
{
    /// <summary>First-person camera that walks the path at the distance the treadmill has covered.</summary>
    public sealed class CameraRig
    {
        const float EyeHeight = 1.65f;
        readonly Camera camera;
        RouteGeometry geo;
        float stride;
        bool placed;

        public CameraRig(RouteGeometry geo)
        {
            this.geo = geo;
            var go = new GameObject("Hiker Camera");
            camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = TrailWorld.HorizonColor;
            camera.fieldOfView = 62f;
            camera.nearClipPlane = 0.2f;
            camera.farClipPlane = 6000f;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            go.tag = "MainCamera";
            go.AddComponent<AudioListener>();
        }

        /// <summary>Moves the walker to another route's trail.</summary>
        public void Retarget(RouteGeometry geometry)
        {
            geo = geometry;
            placed = false;
        }

        public Vector3 Position { get { return camera.transform.position; } }
        public Camera Camera { get { return camera; } }

        /// <summary>Makes the next update jump straight to its view instead of easing into it.</summary>
        public void Snap()
        {
            placed = false;
        }

        public void Update(float distanceM, float speedKmh, float dt)
        {
            // Footstep bob: about two steps per 1.5 m walked, fading out when standing.
            stride += speedKmh / 3.6f * dt;
            float bobAmount = Mathf.Clamp01(speedKmh / 4f) * 0.035f;
            float bob = Mathf.Sin(stride / 0.75f * Mathf.PI) * bobAmount;

            Vector3 eye = geo.PointAt(distanceM) + Vector3.up * (EyeHeight + bob);
            Vector3 lookAt = geo.PointAt(distanceM + 14f) + Vector3.up * (EyeHeight - 0.35f);
            Quaternion want = Quaternion.LookRotation(lookAt - eye, Vector3.up);
            Transform t = camera.transform;
            t.position = eye;
            t.rotation = placed ? Quaternion.Slerp(t.rotation, want, 1f - Mathf.Exp(-4f * dt)) : want;
            placed = true;
        }
    }
}
