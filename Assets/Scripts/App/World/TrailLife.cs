using System.Collections.Generic;
using UnityEngine;

namespace Treadmill.App.World
{
    /// <summary>
    /// What moves on the trail besides you: other hikers (coming toward you,
    /// overtaking you, and slower ones you catch up with) who say hi as they
    /// pass, animals that cross the path or bolt as you approach, small birds
    /// between the trees, a flock high up now and then, and a hawk circling.
    /// </summary>
    public sealed class TrailLife
    {
        enum HikerKind
        {
            Oncoming,
            Slower,
            Overtaking,
        }

        sealed class Hiker
        {
            public Figures.HikerModel Model;
            public HikerKind Kind;
            public float D, Speed, Offset, Phase, Greeting;
            public bool Greeted;
        }

        sealed class Animal
        {
            public Figures.AnimalModel Model;
            public Figures.AnimalKind Kind;
            public Vector3 From, To;
            public float Travel, Speed, Phase, Hop, Wait;
            public bool Grazing;
            public float GrazeD;
        }

        sealed class Bird
        {
            public Figures.BirdModel Model;
            public Vector3 From, To;
            public float Travel, Speed, Phase, FlapRate, Wobble;
        }

        static readonly string[] Greetings = { "HI!", "HI!", "HI!", "HI!", "HELLO!", "HI THERE!", "MORNING!", "HOWDY!", "NICE DAY!" };

        const int MaxHikers = 3;

        readonly RouteGeometry geo;
        readonly Transform root;
        readonly Material lit;
        readonly System.Random rng = new System.Random();
        readonly List<Hiker> hikers = new List<Hiker>();
        readonly List<Animal> animals = new List<Animal>();
        readonly List<Bird> birds = new List<Bird>();

        Figures.BirdModel hawk;
        Vector3 hawkCentre;
        float hawkAngle;
        bool hawkPlaced;

        float nextHiker, nextAnimal, nextBirds, nextFlock;

        /// <summary>Set when a hiker has just said hi; the sound side may chirp. Cleared by whoever reads it.</summary>
        public bool JustGreeted;

        public TrailLife(RouteGeometry geo, Transform parent, Material lit)
        {
            this.geo = geo;
            this.lit = lit;
            root = new GameObject("Trail life").transform;
            root.SetParent(parent, false);
            // Over the mountain a hawk circles; over the sea cliffs it is a white tropicbird.
            hawk = geo.Coast
                ? Figures.Bird(root, lit, 1.1f, new Color32(246, 246, 240, 255), new Color32(232, 234, 230, 255))
                : Figures.Bird(root, lit, 1.5f, new Color32(96, 70, 50, 255), new Color32(120, 92, 66, 255));
            hawk.Root.name = "Hawk";
            Reset();
        }

        /// <summary>Clears the trail for a new hike.</summary>
        public void Reset()
        {
            foreach (Hiker h in hikers) Object.Destroy(h.Model.Root.gameObject);
            foreach (Animal a in animals) Object.Destroy(a.Model.Root.gameObject);
            foreach (Bird b in birds) Object.Destroy(b.Model.Root.gameObject);
            hikers.Clear();
            animals.Clear();
            birds.Clear();
            // Something to see within the first minute, then at an easy rhythm.
            nextBirds = 12f;
            nextAnimal = 25f;
            nextHiker = 45f;
            nextFlock = 100f;
        }

        float Range(float a, float b)
        {
            return a + (float)rng.NextDouble() * (b - a);
        }

        /// <param name="userD">How far along the route you are.</param>
        /// <param name="userSpeed">Your speed in metres a second.</param>
        /// <param name="dt">Real seconds since the last frame. Everyone else on the trail moves in real time, even when the simulator fast-forwards you.</param>
        /// <param name="spawning">False off the trail (menu, summary): nothing new appears.</param>
        public void Update(float userD, float userSpeed, float dt, bool spawning, Vector3 eye)
        {
            float routeEnd = (float)geo.Route.LengthM;
            if (spawning && userSpeed > 0.25f)
            {
                nextHiker -= dt;
                nextAnimal -= dt;
                nextBirds -= dt;
                nextFlock -= dt;
                if (nextHiker <= 0)
                {
                    nextHiker = hikers.Count < MaxHikers && SpawnHiker(userD, userSpeed, routeEnd) ? Range(55f, 150f) : 15f;
                }
                if (nextAnimal <= 0)
                {
                    SpawnAnimal(userD, routeEnd);
                    nextAnimal = Range(45f, 120f);
                }
                if (nextBirds <= 0)
                {
                    SpawnSmallBirds(userD);
                    nextBirds = Range(35f, 90f);
                }
                if (nextFlock <= 0)
                {
                    SpawnFlock(userD);
                    nextFlock = Range(150f, 300f);
                }
            }

            UpdateHikers(userD, userSpeed, dt, eye);
            UpdateAnimals(userD, dt);
            UpdateBirds(dt);
            UpdateHawk(userD, dt);
        }

        // ---------- hikers ----------

        bool SpawnHiker(float userD, float userSpeed, float routeEnd)
        {
            double pick = rng.NextDouble();
            var h = new Hiker();
            if (pick < 0.5)
            {
                h.Kind = HikerKind.Oncoming;
                h.D = userD + Range(130f, 170f);
                h.Speed = -Range(0.75f, 1.0f); // an easy downhill amble: with your own speed added it already closes quickly
                h.Offset = -0.75f; // they keep to their right, which is your left
                if (h.D > routeEnd - 5f) return false;
            }
            else if (pick < 0.8)
            {
                h.Kind = HikerKind.Slower;
                h.D = userD + Range(55f, 80f);
                h.Speed = Mathf.Max(0.4f, userSpeed * Range(0.5f, 0.68f));
                h.Offset = 0.8f;
                if (h.D > routeEnd - 40f) return false;
            }
            else
            {
                h.Kind = HikerKind.Overtaking;
                // Only a little quicker than you (about half a mile an hour), so they draw
                // level, say hi, and pull ahead slowly like a real walker would.
                h.D = userD - Range(9f, 13f);
                h.Speed = userSpeed + Range(0.2f, 0.32f);
                h.Offset = -0.8f;
                if (h.D < geo.MinDistance + 5f || userD > routeEnd - 120f || userSpeed > 2.3f) return false;
            }
            foreach (Hiker other in hikers)
            {
                if (Mathf.Abs(other.D - h.D) < 12f) return false;
            }
            h.Model = Figures.Hiker(root, lit, rng, Greetings[rng.Next(Greetings.Length)]);
            h.Phase = Range(0f, 6f);
            hikers.Add(h);
            Place(h, 0, Vector3.zero);
            return true;
        }

        void UpdateHikers(float userD, float userSpeed, float dt, Vector3 eye)
        {
            float routeEnd = (float)geo.Route.LengthM;
            for (int i = hikers.Count - 1; i >= 0; i--)
            {
                Hiker h = hikers[i];
                h.D += h.Speed * dt;
                float ahead = h.D - userD;

                // Say hi once, at the moment of passing.
                if (!h.Greeted)
                {
                    bool now = h.Kind == HikerKind.Oncoming ? ahead < 11f
                        : h.Kind == HikerKind.Slower ? ahead < 6.5f
                        : ahead > 2.2f;
                    if (now)
                    {
                        h.Greeted = true;
                        h.Greeting = 3.2f;
                        JustGreeted = true;
                    }
                }
                if (h.Greeting > 0) h.Greeting -= dt;

                // Someone overtaking keeps pace with you: if you speed up or slow down, so do they.
                if (h.Kind == HikerKind.Overtaking) h.Speed = Mathf.MoveTowards(h.Speed, Mathf.Max(0.6f, userSpeed + (ahead > 25f ? 0.7f : 0.26f)), dt * 0.3f);
                bool gone = ahead < -45f || ahead > 240f || h.D > routeEnd + 4f || h.D < geo.MinDistance + 2f;
                if (gone)
                {
                    Object.Destroy(h.Model.Root.gameObject);
                    hikers.RemoveAt(i);
                    continue;
                }
                Place(h, dt, eye);
            }
        }

        void Place(Hiker h, float dt, Vector3 eye)
        {
            Figures.HikerModel m = h.Model;
            float dir = h.Speed >= 0 ? 1f : -1f;
            Vector3 fwd = geo.ForwardAt(h.D) * dir;
            Vector3 pos = geo.PointAt(h.D) + geo.RightAt(h.D) * h.Offset;
            // Two steps for every 1.45 m walked.
            h.Phase += Mathf.Abs(h.Speed) * dt * (2f * Mathf.PI / 1.45f);
            float swing = Mathf.Sin(h.Phase);
            pos.y += Mathf.Abs(Mathf.Cos(h.Phase)) * 0.03f;
            m.Root.position = pos;
            m.Root.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            m.LegL.localRotation = Quaternion.Euler(swing * 30f, 0, 0);
            m.LegR.localRotation = Quaternion.Euler(-swing * 30f, 0, 0);
            m.ArmL.localRotation = Quaternion.Euler(-swing * 24f, 0, 0);

            bool greeting = h.Greeting > 0;
            if (greeting)
            {
                // Right arm up with a little wave, head turned to you.
                float wave = Mathf.Sin(Time.time * 9f) * 16f;
                m.ArmR.localRotation = Quaternion.Euler(-158f, 0, wave);
                Vector3 toEye = eye - (pos + Vector3.up * 1.6f);
                toEye.y = 0;
                if (toEye.sqrMagnitude > 0.01f)
                {
                    float yaw = Mathf.Clamp(Vector3.SignedAngle(fwd, toEye, Vector3.up), -75f, 75f);
                    m.Head.localRotation = Quaternion.Slerp(m.Head.localRotation, Quaternion.Euler(0, yaw, 0), 0.2f);
                }
            }
            else
            {
                m.ArmR.localRotation = Quaternion.Euler(swing * 24f, 0, 0);
                m.Head.localRotation = Quaternion.Slerp(m.Head.localRotation, Quaternion.identity, 0.1f);
            }

            if (m.Bubble.activeSelf != greeting) m.Bubble.SetActive(greeting);
            if (greeting)
            {
                // Always turned to face you, and popping up rather than just appearing.
                Vector3 away = m.Bubble.transform.position - eye;
                if (away.sqrMagnitude > 0.01f) m.Bubble.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
                float pop = Mathf.Clamp01((3.2f - h.Greeting) / 0.18f) * Mathf.Clamp01(h.Greeting / 0.25f);
                m.Bubble.transform.localScale = Vector3.one * Mathf.Max(0.01f, pop);
            }
        }

        // ---------- animals ----------

        void SpawnAnimal(float userD, float routeEnd)
        {
            float alt = geo.Altitude(userD);
            // Squirrels and deer keep to the forest; above the treeline it is mostly rabbits and foxes.
            double pick = rng.NextDouble();
            Figures.AnimalKind kind = alt > 0.7f
                ? (pick < 0.55 ? Figures.AnimalKind.Rabbit : pick < 0.85 ? Figures.AnimalKind.Fox : Figures.AnimalKind.Deer)
                : (pick < 0.32 ? Figures.AnimalKind.Deer : pick < 0.55 ? Figures.AnimalKind.Squirrel : pick < 0.8 ? Figures.AnimalKind.Rabbit : Figures.AnimalKind.Fox);
            // On the Hawaiian coast: wild chickens underfoot and goats on the cliffs.
            if (geo.Coast) kind = pick < 0.6 ? Figures.AnimalKind.Chicken : Figures.AnimalKind.Goat;

            float lead, reach, speed, hop;
            switch (kind)
            {
                case Figures.AnimalKind.Deer: lead = Range(28f, 45f); reach = 28f; speed = 7.5f; hop = 0.35f; break;
                case Figures.AnimalKind.Fox: lead = Range(18f, 30f); reach = 22f; speed = 5.2f; hop = 0.08f; break;
                case Figures.AnimalKind.Goat: lead = Range(24f, 38f); reach = 20f; speed = 5.5f; hop = 0.25f; break;
                case Figures.AnimalKind.Chicken: lead = Range(7f, 12f); reach = 8f; speed = 2.6f; hop = 0.05f; break;
                case Figures.AnimalKind.Rabbit: lead = Range(9f, 16f); reach = 14f; speed = 4.2f; hop = 0.22f; break;
                default: lead = Range(6f, 11f); reach = 10f; speed = 3.2f; hop = 0.07f; break;
            }
            float d = userD + lead;
            if (d > routeEnd - 3f || geo.OnBridge(d)) return;

            var a = new Animal { Kind = kind, Speed = speed, Hop = hop };
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            Vector3 centre = geo.PointAt(d), right = geo.RightAt(d), fwd = geo.ForwardAt(d);

            if ((kind == Figures.AnimalKind.Deer || kind == Figures.AnimalKind.Goat) && rng.NextDouble() < 0.5)
            {
                // A deer grazing beside the trail: it looks up as you come near, then bounds away.
                a.Grazing = true;
                a.GrazeD = userD + Range(50f, 65f);
                if (a.GrazeD > routeEnd - 3f) return;
                centre = geo.PointAt(a.GrazeD);
                right = geo.RightAt(a.GrazeD);
                fwd = geo.ForwardAt(a.GrazeD);
                a.From = centre + right * (side * Range(7f, 11f));
                a.To = centre + right * (side * 42f) + fwd * Range(10f, 25f);
            }
            else
            {
                a.From = centre + right * (side * reach) + fwd * Range(-4f, 4f);
                a.To = centre - right * (side * reach) + fwd * Range(2f, 9f);
            }
            a.Model = Figures.Animal(root, lit, kind, rng);
            animals.Add(a);
            PlaceAnimal(a, 0);
        }

        void UpdateAnimals(float userD, float dt)
        {
            for (int i = animals.Count - 1; i >= 0; i--)
            {
                Animal a = animals[i];
                if (a.Grazing)
                {
                    float before = a.GrazeD - userD;
                    if (before < 17f)
                    {
                        // Head up, a beat to look at you, then off.
                        a.Wait += dt;
                        a.Model.Neck.localRotation = Quaternion.Slerp(a.Model.Neck.localRotation, Quaternion.Euler(-12f, 0, 0), 0.2f);
                        if (a.Wait > 0.9f || before < 8f) a.Grazing = false;
                    }
                    else
                    {
                        float nibble = Mathf.Sin(Time.time * 2.2f) * 6f;
                        a.Model.Neck.localRotation = Quaternion.Euler(78f + nibble, 0, 0);
                        if (before > 200f || before < -30f)
                        {
                            Object.Destroy(a.Model.Root.gameObject);
                            animals.RemoveAt(i);
                        }
                    }
                    continue;
                }

                float length = Vector3.Distance(new Vector3(a.From.x, 0, a.From.z), new Vector3(a.To.x, 0, a.To.z));
                a.Travel += a.Speed * dt;
                if (a.Travel >= length)
                {
                    Object.Destroy(a.Model.Root.gameObject);
                    animals.RemoveAt(i);
                    continue;
                }
                PlaceAnimal(a, dt);
            }
        }

        void PlaceAnimal(Animal a, float dt)
        {
            Vector3 flatFrom = new Vector3(a.From.x, 0, a.From.z), flatTo = new Vector3(a.To.x, 0, a.To.z);
            float length = Mathf.Max(0.01f, Vector3.Distance(flatFrom, flatTo));
            Vector3 dir = (flatTo - flatFrom) / length;
            Vector3 p = flatFrom + dir * a.Travel;
            float ground = geo.HeightAt(p.x, p.z);
            Vector3 ahead = p + dir * 0.8f;
            float groundAhead = geo.HeightAt(ahead.x, ahead.z);

            Figures.AnimalModel m = a.Model;
            bool moving = !a.Grazing && dt > 0;
            // One bound per stride; small animals take quick short ones.
            float stride = Mathf.Max(0.5f, m.LegLength * 3.2f);
            if (moving) a.Phase += a.Speed * dt / stride * Mathf.PI;
            float lift = moving ? Mathf.Abs(Mathf.Sin(a.Phase)) * a.Hop : 0;
            p.y = ground + lift;
            Vector3 look = new Vector3(dir.x, (groundAhead - ground) / 0.8f, dir.z);
            m.Root.position = p;
            m.Root.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);

            float swing = moving ? Mathf.Sin(a.Phase * 2f) * 38f : 0;
            m.Legs[0].localRotation = Quaternion.Euler(-swing, 0, 0);
            m.Legs[1].localRotation = Quaternion.Euler(-swing, 0, 0);
            m.Legs[2].localRotation = Quaternion.Euler(swing, 0, 0);
            m.Legs[3].localRotation = Quaternion.Euler(swing, 0, 0);
            if (moving) m.Neck.localRotation = Quaternion.Slerp(m.Neck.localRotation, Quaternion.Euler(10f, 0, 0), 0.2f);
        }

        // ---------- birds ----------

        static readonly Color32[] BirdBodies =
        {
            new Color32(70, 110, 190, 255), new Color32(200, 80, 60, 255), new Color32(90, 80, 70, 255), new Color32(220, 190, 60, 255), new Color32(40, 44, 52, 255),
        };

        void SpawnSmallBirds(float userD)
        {
            if (birds.Count > 14) return;
            float d = userD + Range(12f, 32f);
            Vector3 centre = geo.PointAt(d), right = geo.RightAt(d), fwd = geo.ForwardAt(d);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            int count = 1 + rng.Next(3);
            Color32 body = BirdBodies[rng.Next(BirdBodies.Length)];
            Vector3 from = centre + right * (side * Range(16f, 24f)) + fwd * Range(-6f, 6f) + Vector3.up * Range(3f, 7f);
            Vector3 to = centre - right * (side * Range(16f, 26f)) + fwd * Range(-4f, 12f) + Vector3.up * Range(3f, 8f);
            for (int i = 0; i < count; i++)
            {
                Vector3 jitter = new Vector3(Range(-1.6f, 1.6f), Range(-0.8f, 0.8f), Range(-1.6f, 1.6f));
                var b = new Bird
                {
                    Model = Figures.Bird(root, lit, 0.5f, body, MeshBuilder.Shade(body, 0.7f)),
                    From = from + jitter, To = to + jitter,
                    Speed = Range(8f, 10.5f), FlapRate = Range(11f, 14f), Wobble = 0.5f,
                    Travel = -i * Range(1.2f, 2.4f),
                    Phase = Range(0f, 6f),
                };
                birds.Add(b);
                PlaceBird(b, 0);
            }
        }

        void SpawnFlock(float userD)
        {
            if (birds.Count > 14) return;
            float d = userD + Range(40f, 90f);
            Vector3 centre = geo.PointAt(d) + Vector3.up * Range(45f, 70f);
            float heading = Range(0f, Mathf.PI * 2f);
            Vector3 dir = new Vector3(Mathf.Cos(heading), 0, Mathf.Sin(heading));
            Vector3 across = new Vector3(dir.z, 0, -dir.x);
            Color32 body = new Color32(60, 62, 70, 255);
            int count = 5 + rng.Next(4);
            for (int i = 0; i < count; i++)
            {
                // A loose V.
                int rank = (i + 1) / 2;
                float sideways = (i % 2 == 0 ? 1f : -1f) * rank * 2.4f;
                Vector3 offset = across * sideways - dir * (rank * 2.8f);
                var b = new Bird
                {
                    Model = Figures.Bird(root, lit, 1.1f, body, MeshBuilder.Shade(body, 1.3f)),
                    From = centre - dir * 190f + offset, To = centre + dir * 190f + offset,
                    Speed = 13f, FlapRate = 3.4f, Wobble = 0.15f,
                    Phase = Range(0f, 6f),
                };
                birds.Add(b);
                PlaceBird(b, 0);
            }
        }

        void UpdateBirds(float dt)
        {
            for (int i = birds.Count - 1; i >= 0; i--)
            {
                Bird b = birds[i];
                b.Travel += b.Speed * dt;
                if (b.Travel >= Vector3.Distance(b.From, b.To))
                {
                    Object.Destroy(b.Model.Root.gameObject);
                    birds.RemoveAt(i);
                    continue;
                }
                PlaceBird(b, dt);
            }
        }

        void PlaceBird(Bird b, float dt)
        {
            float length = Mathf.Max(0.01f, Vector3.Distance(b.From, b.To));
            Vector3 dir = (b.To - b.From) / length;
            b.Phase += dt * b.FlapRate;
            float travel = Mathf.Max(0, b.Travel);
            // Small birds bounce along: a burst of flapping, then a short glide with wings folded.
            Vector3 p = b.From + dir * travel + Vector3.up * (Mathf.Sin(travel * 0.45f + b.Phase * 0.05f) * b.Wobble);
            b.Model.Root.position = p;
            b.Model.Root.rotation = Quaternion.LookRotation(dir, Vector3.up);
            b.Model.Root.gameObject.SetActive(b.Travel >= 0);
            bool glide = b.Wobble > 0.3f && Mathf.Sin(travel * 0.45f + b.Phase * 0.05f + 1.2f) < -0.55f;
            Figures.Flap(b.Model, glide ? -50f : Mathf.Sin(b.Phase * Mathf.PI * 2f) * 48f);
        }

        void UpdateHawk(float userD, float dt)
        {
            Vector3 want = geo.PointAt(userD + 70f) + Vector3.up * 42f;
            if (!hawkPlaced)
            {
                hawkCentre = want;
                hawkPlaced = true;
            }
            hawkCentre = Vector3.Lerp(hawkCentre, want, 1f - Mathf.Exp(-0.25f * dt));
            hawkAngle += dt * 0.2f;
            const float Radius = 34f;
            Vector3 p = hawkCentre + new Vector3(Mathf.Cos(hawkAngle), 0, Mathf.Sin(hawkAngle)) * Radius
                + Vector3.up * (Mathf.Sin(hawkAngle * 0.7f) * 4f);
            Vector3 tangent = new Vector3(-Mathf.Sin(hawkAngle), 0, Mathf.Cos(hawkAngle));
            hawk.Root.position = p;
            // Banked into the turn, wings held out with only a slow rock.
            hawk.Root.rotation = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0, 0, 18f);
            Figures.Flap(hawk, 8f + Mathf.Sin(Time.time * 0.9f) * 5f);
        }
    }
}
