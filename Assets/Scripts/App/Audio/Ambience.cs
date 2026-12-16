using Treadmill.App.World;
using UnityEngine;

namespace Treadmill.App.Audio
{
    /// <summary>
    /// The sounds of the trail: a light wind, running water when a stream or the
    /// lake is near, and birdsong in the forest. Every sound is made from maths
    /// at start-up, so the app carries no sound files. It can be switched off.
    /// </summary>
    public sealed class Ambience
    {
        const int Rate = 22050;
        const float Master = 0.55f;

        readonly RouteGeometry geo;
        readonly AudioSource wind, water, birdsLeft, birdsRight;
        readonly AudioClip[] chirps;
        readonly System.Random rng = new System.Random();
        readonly GameObject holder;
        float nextChirp = 6f;
        int callsLeft;
        AudioSource burstSide;
        float burstPan;
        float level;

        public bool Enabled { get; private set; }

        public Ambience(RouteGeometry geo, Transform parent)
        {
            this.geo = geo;
            var go = new GameObject("Ambience");
            holder = go;
            go.transform.SetParent(parent, false);
            wind = Source(go, WindLoop(), true, 0);
            water = Source(go, WaterLoop(), true, 0);
            birdsLeft = Source(go, null, false, -0.6f);
            birdsRight = Source(go, null, false, 0.6f);
            chirps = new[] { Tweets(3, 3600, 4300, 0.07f, 0.05f), Sweep(2600, 4800, 0.16f), Trill(4000, 4700, 12, 0.03f), TwoTone(4300, 3400), Tweets(5, 5200, 5000, 0.04f, 0.03f), Sweep(5200, 3300, 0.2f), Warble() };
            Enabled = PlayerPrefs.GetInt("sound", 1) != 0;
        }

        /// <summary>Stops and removes the sounds, ready for another route's.</summary>
        public void Dispose()
        {
            Object.Destroy(holder);
        }

        public void SetEnabled(bool on)
        {
            Enabled = on;
            PlayerPrefs.SetInt("sound", on ? 1 : 0);
        }

        static AudioSource Source(GameObject go, AudioClip clip, bool loop, float pan)
        {
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = loop;
            s.playOnAwake = false;
            s.spatialBlend = 0;
            s.panStereo = pan;
            s.volume = 0;
            return s;
        }

        /// <param name="userD">How far along the route you are.</param>
        /// <param name="onTrail">True during a hike; off the trail the sounds fade right down.</param>
        public void Update(float userD, bool onTrail, float dt)
        {
            float want = !Enabled ? 0f : onTrail ? 1f : 0.35f;
            level = Mathf.MoveTowards(level, want, dt * 0.8f);
            if (level <= 0.001f)
            {
                if (wind.isPlaying) wind.Pause();
                if (water.isPlaying) water.Pause();
                return;
            }
            if (!wind.isPlaying) wind.Play();
            if (!water.isPlaying) water.Play();

            float alt = geo.Altitude(userD);
            // More wind the higher you climb; more birds the lower you are.
            wind.volume = Master * level * Mathf.Lerp(0.22f, 0.6f, alt);
            if (geo.Coast)
            {
                // By the sea the hush comes and goes: surf rolling in every eight or nine seconds.
                float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * 0.72f);
                wind.volume = Master * level * (0.22f + 0.42f * wave * wave);
            }
            water.volume = Master * level * WaterNearness(userD) * 0.85f;

            // Birds call now and then: a short burst of one to three calls, then a long quiet
            // gap (about 15 to 60 seconds, shorter in the forest), never a constant chorus.
            nextChirp -= dt;
            if (nextChirp <= 0)
            {
                float forest = Mathf.Clamp01(1.15f - alt * 1.3f);
                if (callsLeft <= 0)
                {
                    callsLeft = rng.NextDouble() < 0.25 + forest * 0.6 ? 1 + rng.Next(3) : 0;
                    burstSide = rng.NextDouble() < 0.5 ? birdsLeft : birdsRight;
                    burstPan = (burstSide == birdsLeft ? -1f : 1f) * (0.25f + (float)rng.NextDouble() * 0.6f);
                }
                if (callsLeft > 0)
                {
                    callsLeft--;
                    AudioSource s = burstSide;
                    s.pitch = 0.88f + (float)rng.NextDouble() * 0.3f;
                    s.panStereo = burstPan;
                    s.volume = 1f;
                    s.PlayOneShot(chirps[rng.Next(chirps.Length)], Master * level * (0.15f + (float)rng.NextDouble() * 0.25f));
                }
                nextChirp = callsLeft > 0
                    ? 0.7f + (float)rng.NextDouble() * 1.0f
                    : Mathf.Lerp(40f, 15f, forest) * (0.75f + 0.75f * (float)rng.NextDouble());
            }
        }

        /// <summary>0 far from water, 1 standing on a footbridge.</summary>
        float WaterNearness(float userD)
        {
            float best = 0;
            foreach (var stream in geo.Terrain.Streams)
            {
                foreach (var crossing in stream.Crossings)
                {
                    float k = Mathf.Clamp01(1f - Mathf.Abs(userD - (float)crossing.RouteM) / 60f);
                    best = Mathf.Max(best, k * k);
                }
            }
            if (geo.Terrain.Lake != null)
            {
                float k = Mathf.Clamp01(1f - Mathf.Abs(userD - (float)geo.Terrain.Lake.NearRouteM) / 70f);
                best = Mathf.Max(best, k * 0.35f);
            }
            return best;
        }

        // ---------- making the sounds ----------

        static AudioClip Clip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Blends the tail of a loop into its head so it repeats without a click.</summary>
        static float[] Seamless(float[] raw, int overlap)
        {
            int n = raw.Length - overlap;
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = raw[i];
            for (int i = 0; i < overlap; i++)
            {
                float t = i / (float)overlap;
                data[i] = raw[i] * t + raw[n + i] * (1 - t);
            }
            return data;
        }

        static void Normalise(float[] data, float peak)
        {
            float max = 0.0001f;
            for (int i = 0; i < data.Length; i++) max = Mathf.Max(max, Mathf.Abs(data[i]));
            float k = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= k;
        }

        static AudioClip WindLoop()
        {
            var rng = new System.Random(11);
            int overlap = Rate, n = Rate * 9 + overlap;
            var raw = new float[n];
            float a = 0, b = 0;
            for (int i = 0; i < n; i++)
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                // Two gentle low-pass stages leave a soft hush.
                a += (white - a) * 0.06f;
                b += (a - b) * 0.09f;
                float t = i / (float)Rate;
                float gust = 0.62f + 0.24f * Mathf.Sin(t * 0.7f) + 0.14f * Mathf.Sin(t * 1.9f + 1f);
                raw[i] = b * gust;
            }
            float[] data = Seamless(raw, overlap);
            Normalise(data, 0.8f);
            return Clip("Wind", data);
        }

        static AudioClip WaterLoop()
        {
            var rng = new System.Random(23);
            int overlap = Rate / 2, n = Rate * 6 + overlap;
            var raw = new float[n];
            float low = 0, lower = 0, burble = 0, burbleTarget = 0.5f, rumble = 0;
            for (int i = 0; i < n; i++)
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                // Keep the band between roughly 700 Hz and 4 kHz: the hiss and splash of a brook.
                low += (white - low) * 0.55f;
                lower += (low - lower) * 0.16f;
                float band = low - lower;
                // The level wanders quickly and unevenly, which is what makes water sound like water.
                if (i % 900 == 0) burbleTarget = 0.35f + (float)rng.NextDouble() * 0.65f;
                burble += (burbleTarget - burble) * 0.002f;
                rumble += (white - rumble) * 0.01f;
                raw[i] = band * burble + rumble * 0.5f;
            }
            float[] data = Seamless(raw, overlap);
            Normalise(data, 0.8f);
            return Clip("Water", data);
        }

        /// <summary>One whistled note sliding from one pitch to another, added into a buffer.</summary>
        static void Note(float[] data, float start, float length, float f0, float f1, float volume)
        {
            int i0 = (int)(start * Rate), count = (int)(length * Rate);
            double phase = 0;
            for (int i = 0; i < count && i0 + i < data.Length; i++)
            {
                float t = i / (float)count;
                float f = Mathf.Lerp(f0, f1, t);
                phase += 2.0 * System.Math.PI * f / Rate;
                float envelope = Mathf.Sin(t * Mathf.PI);
                envelope *= envelope;
                data[i0 + i] += (float)System.Math.Sin(phase) * envelope * volume
                    + (float)System.Math.Sin(phase * 2) * envelope * volume * 0.18f;
            }
        }

        static AudioClip Tweets(int count, float f0, float f1, float note, float gap)
        {
            var data = new float[(int)((count * (note + gap) + 0.05f) * Rate)];
            for (int i = 0; i < count; i++) Note(data, i * (note + gap), note, f0, f1, 0.7f);
            return Clip("Tweets", data);
        }

        static AudioClip Sweep(float f0, float f1, float length)
        {
            var data = new float[(int)((length * 2 + 0.2f) * Rate)];
            Note(data, 0, length, f0, f1, 0.7f);
            Note(data, length + 0.08f, length * 0.8f, f0 * 1.05f, f1 * 1.05f, 0.6f);
            return Clip("Sweep", data);
        }

        static AudioClip Trill(float fa, float fb, int count, float note)
        {
            var data = new float[(int)((count * note * 1.15f + 0.05f) * Rate)];
            for (int i = 0; i < count; i++) Note(data, i * note * 1.15f, note, i % 2 == 0 ? fa : fb, i % 2 == 0 ? fa * 1.03f : fb * 0.98f, 0.6f);
            return Clip("Trill", data);
        }

        static AudioClip TwoTone(float high, float low)
        {
            var data = new float[(int)(0.75f * Rate)];
            Note(data, 0, 0.26f, high, high * 0.99f, 0.65f);
            Note(data, 0.33f, 0.34f, low, low * 0.98f, 0.65f);
            return Clip("Two-tone", data);
        }

        static AudioClip Warble()
        {
            var data = new float[(int)(0.9f * Rate)];
            float[] steps = { 3200, 4100, 3600, 4700, 3900, 4400 };
            for (int i = 0; i < steps.Length; i++) Note(data, i * 0.13f, 0.12f, steps[i], steps[(i + 1) % steps.Length], 0.6f);
            return Clip("Warble", data);
        }
    }
}
