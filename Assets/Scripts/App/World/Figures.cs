using UnityEngine;

namespace Treadmill.App.World
{
    /// <summary>
    /// Low-poly hikers, animals and birds, each built from a few boxes on
    /// separate joints so that legs, arms, heads, tails and wings can move.
    /// Every figure faces its own +z and stands with its feet at its origin.
    /// </summary>
    public static class Figures
    {
        public delegate void Shape(MeshBuilder m);

        /// <summary>One movable piece: a joint at "pivot" (in the parent's space) carrying a small mesh.</summary>
        public static Transform Part(Transform parent, string name, Vector3 pivot, Material material, Shape shape)
        {
            var m = new MeshBuilder();
            shape(m);
            GameObject go = m.ToGameObject(name, parent, material);
            go.transform.localPosition = pivot;
            return go.transform;
        }

        static Color32 C(int r, int g, int b)
        {
            return new Color32((byte)r, (byte)g, (byte)b, 255);
        }

        // ---------- hikers ----------

        public sealed class HikerModel
        {
            public Transform Root, Body, LegL, LegR, ArmL, ArmR, Head;
            public GameObject Bubble;
        }

        static readonly Color32[] Jackets =
        {
            C(214, 72, 60), C(52, 120, 200), C(240, 176, 48), C(66, 160, 110), C(150, 92, 190), C(232, 122, 44), C(46, 150, 160), C(220, 90, 140),
        };
        static readonly Color32[] Trousers = { C(60, 66, 80), C(88, 80, 66), C(52, 74, 62), C(110, 100, 84) };
        static readonly Color32[] Skins = { C(236, 196, 164), C(206, 160, 122), C(160, 112, 78), C(110, 76, 54), C(244, 212, 184) };
        static readonly Color32[] Packs = { C(70, 78, 90), C(150, 60, 50), C(60, 100, 70), C(48, 60, 110), C(186, 150, 60) };

        public static HikerModel Hiker(Transform parent, Material material, System.Random rng, string greeting)
        {
            var h = new HikerModel();
            h.Root = new GameObject("Hiker").transform;
            h.Root.SetParent(parent, false);
            float scale = 0.94f + (float)rng.NextDouble() * 0.14f;
            h.Root.localScale = Vector3.one * scale;

            Color32 jacket = Jackets[rng.Next(Jackets.Length)];
            Color32 trousers = Trousers[rng.Next(Trousers.Length)];
            Color32 skin = Skins[rng.Next(Skins.Length)];
            Color32 pack = Packs[rng.Next(Packs.Length)];
            Color32 hat = Jackets[rng.Next(Jackets.Length)];
            Color32 boots = C(58, 46, 40);
            bool hasHat = rng.NextDouble() < 0.7;
            bool hasPack = rng.NextDouble() < 0.85;

            h.Body = Part(h.Root, "Body", new Vector3(0, 0.88f, 0), material, m =>
            {
                m.Box(new Vector3(0, 0.33f, 0), new Vector3(0.44f, 0.62f, 0.25f), jacket);
                m.Box(new Vector3(0, 0.02f, 0), new Vector3(0.4f, 0.1f, 0.24f), trousers);
                if (hasPack)
                {
                    m.Box(new Vector3(0, 0.36f, -0.22f), new Vector3(0.34f, 0.5f, 0.2f), pack);
                    m.Box(new Vector3(0, 0.66f, -0.2f), new Vector3(0.3f, 0.12f, 0.16f), MeshBuilder.Shade(pack, 1.15f));
                }
            });
            for (int side = -1; side <= 1; side += 2)
            {
                Transform leg = Part(h.Root, side < 0 ? "Left leg" : "Right leg", new Vector3(side * 0.11f, 0.88f, 0), material, m =>
                {
                    m.Box(new Vector3(0, -0.4f, 0), new Vector3(0.16f, 0.8f, 0.18f), trousers);
                    m.Box(new Vector3(0, -0.83f, 0.04f), new Vector3(0.17f, 0.1f, 0.28f), boots);
                });
                Transform arm = Part(h.Body, side < 0 ? "Left arm" : "Right arm", new Vector3(side * 0.28f, 0.58f, 0), material, m =>
                {
                    m.Box(new Vector3(0, -0.27f, 0), new Vector3(0.11f, 0.56f, 0.13f), jacket);
                    m.Box(new Vector3(0, -0.6f, 0), new Vector3(0.1f, 0.11f, 0.11f), skin);
                });
                if (side < 0)
                {
                    h.LegL = leg;
                    h.ArmL = arm;
                }
                else
                {
                    h.LegR = leg;
                    h.ArmR = arm;
                }
            }
            h.Head = Part(h.Body, "Head", new Vector3(0, 0.66f, 0), material, m =>
            {
                m.Box(new Vector3(0, 0.03f, 0), new Vector3(0.11f, 0.08f, 0.11f), skin);
                m.Box(new Vector3(0, 0.18f, 0.005f), new Vector3(0.21f, 0.23f, 0.22f), skin);
                // Eyes, so you can tell which way a hiker is looking.
                m.Box(new Vector3(-0.05f, 0.21f, 0.115f), new Vector3(0.035f, 0.035f, 0.01f), C(40, 36, 36));
                m.Box(new Vector3(0.05f, 0.21f, 0.115f), new Vector3(0.035f, 0.035f, 0.01f), C(40, 36, 36));
                if (hasHat)
                {
                    m.Box(new Vector3(0, 0.325f, 0), new Vector3(0.24f, 0.08f, 0.25f), hat);
                    m.Box(new Vector3(0, 0.295f, 0.15f), new Vector3(0.22f, 0.025f, 0.14f), MeshBuilder.Shade(hat, 0.85f));
                }
                else
                {
                    m.Box(new Vector3(0, 0.31f, -0.02f), new Vector3(0.225f, 0.06f, 0.24f), C(70, 52, 38));
                }
            });

            h.Bubble = SpeechBubble(h.Root, material, greeting);
            h.Bubble.transform.localPosition = new Vector3(0, 2.35f, 0);
            h.Bubble.SetActive(false);
            return h;
        }

        /// <summary>A white bubble with dark lettering. It is read from its own -z side, so point its +z away from the reader.</summary>
        public static GameObject SpeechBubble(Transform parent, Material material, string text)
        {
            const float Pixel = 0.05f;
            float w = PixelFont.Width(text, Pixel) + 0.3f, hgt = 7 * Pixel + 0.26f;
            var m = new MeshBuilder();
            Color32 white = C(250, 250, 246);
            Color32 edge = C(60, 66, 76);
            Vector3 right = Vector3.right, up = Vector3.up, facing = Vector3.back;
            m.Quad(new Vector3(-w / 2 - 0.03f, -hgt / 2 - 0.03f, 0.012f), new Vector3(w / 2 + 0.03f, -hgt / 2 - 0.03f, 0.012f),
                new Vector3(w / 2 + 0.03f, hgt / 2 + 0.03f, 0.012f), new Vector3(-w / 2 - 0.03f, hgt / 2 + 0.03f, 0.012f), edge, facing);
            m.Quad(new Vector3(-w / 2, -hgt / 2, 0), new Vector3(w / 2, -hgt / 2, 0), new Vector3(w / 2, hgt / 2, 0), new Vector3(-w / 2, hgt / 2, 0), white, facing);
            // The little tail pointing down at the speaker.
            m.Tri(new Vector3(-0.1f, -hgt / 2 + 0.01f, 0), new Vector3(0.1f, -hgt / 2 + 0.01f, 0), new Vector3(0, -hgt / 2 - 0.2f, 0), white, facing);
            PixelFont.Draw(m, text, new Vector3(0, 0, -0.012f), right, up, facing, Pixel, C(36, 44, 56));
            return m.ToGameObject("Speech bubble", parent, material);
        }

        // ---------- four-legged animals ----------

        public enum AnimalKind
        {
            Deer,
            Fox,
            Rabbit,
            Squirrel,
            Goat,
            Chicken,
        }

        public sealed class AnimalModel
        {
            public Transform Root, Body, Neck, Tail;
            public Transform[] Legs; // front left, front right, back left, back right
            public float LegLength;
        }

        public static AnimalModel Animal(Transform parent, Material material, AnimalKind kind, System.Random rng)
        {
            float len, tall, wide, leg, neck, head, ear, tail, tailLift;
            Color32 coat, belly, tailTip;
            bool antlers = false;
            switch (kind)
            {
                case AnimalKind.Deer:
                    len = 1.25f; tall = 0.5f; wide = 0.4f; leg = 0.82f; neck = 0.55f; head = 0.3f; ear = 0.16f; tail = 0.16f; tailLift = 30f;
                    coat = C(156, 114, 74); belly = C(206, 184, 150); tailTip = C(244, 240, 232);
                    antlers = rng.NextDouble() < 0.5;
                    break;
                case AnimalKind.Fox:
                    len = 0.7f; tall = 0.25f; wide = 0.22f; leg = 0.3f; neck = 0.2f; head = 0.2f; ear = 0.1f; tail = 0.55f; tailLift = -10f;
                    coat = C(210, 106, 44); belly = C(240, 226, 206); tailTip = C(246, 242, 236);
                    break;
                case AnimalKind.Rabbit:
                    len = 0.4f; tall = 0.24f; wide = 0.22f; leg = 0.13f; neck = 0.08f; head = 0.17f; ear = 0.2f; tail = 0.08f; tailLift = 50f;
                    coat = C(150, 132, 112); belly = C(206, 196, 180); tailTip = C(248, 246, 240);
                    break;
                case AnimalKind.Goat:
                {
                    // The wild goats of the sea cliffs: white, brown or black, no two alike.
                    len = 0.85f; tall = 0.4f; wide = 0.32f; leg = 0.5f; neck = 0.3f; head = 0.24f; ear = 0.1f; tail = 0.1f; tailLift = 60f;
                    double pick = rng.NextDouble();
                    coat = pick < 0.4 ? C(232, 228, 218) : pick < 0.75 ? C(124, 86, 58) : C(52, 48, 46);
                    belly = MeshBuilder.Shade(coat, 1.12f); tailTip = coat;
                    break;
                }
                case AnimalKind.Chicken:
                    // Kaua'i's wild chickens are everywhere, the trail included.
                    len = 0.3f; tall = 0.2f; wide = 0.17f; leg = 0.15f; neck = 0.13f; head = 0.08f; ear = 0.05f; tail = 0.22f; tailLift = 62f;
                    coat = rng.NextDouble() < 0.5 ? C(176, 84, 36) : C(92, 60, 40); belly = C(58, 48, 42); tailTip = C(28, 52, 46);
                    break;
                default:
                    len = 0.26f; tall = 0.13f; wide = 0.12f; leg = 0.07f; neck = 0.05f; head = 0.11f; ear = 0.05f; tail = 0.3f; tailLift = 70f;
                    coat = C(160, 84, 44); belly = C(226, 200, 170); tailTip = C(190, 110, 60);
                    break;
            }

            var a = new AnimalModel { LegLength = leg };
            a.Root = new GameObject(kind.ToString()).transform;
            a.Root.SetParent(parent, false);
            a.Body = Part(a.Root, "Body", new Vector3(0, leg + tall * 0.5f, 0), material, m =>
            {
                m.Box(Vector3.zero, new Vector3(wide, tall, len), coat);
                m.Box(new Vector3(0, -tall * 0.42f, 0), new Vector3(wide * 0.9f, tall * 0.2f, len * 0.9f), belly);
            });
            a.Neck = Part(a.Body, "Neck", new Vector3(0, tall * 0.3f, len * 0.45f), material, m =>
            {
                // Neck leans forward and up; the head sits on top of it.
                Vector3 up = new Vector3(0, 0.82f, 0.57f);
                Vector3 fwd = new Vector3(0, -0.57f, 0.82f);
                m.Box(up * (neck * 0.5f), Vector3.right * (wide * 0.3f), up * (neck * 0.55f), fwd * (wide * 0.32f), coat);
                Vector3 hc = up * neck + new Vector3(0, head * 0.2f, head * 0.25f);
                m.Box(hc, new Vector3(wide * 0.62f, head * 0.6f, head), coat);
                m.Box(hc + new Vector3(0, -head * 0.08f, head * 0.6f), new Vector3(wide * 0.4f, head * 0.36f, head * 0.5f), MeshBuilder.Shade(coat, 0.8f));
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Box(hc + new Vector3(s * wide * 0.26f, head * 0.3f + ear * 0.5f, -head * 0.3f), new Vector3(ear * 0.35f, ear, ear * 0.22f), MeshBuilder.Shade(coat, 0.9f));
                    if (antlers)
                    {
                        Color32 bone = C(214, 200, 170);
                        Vector3 b0 = hc + new Vector3(s * wide * 0.16f, head * 0.3f, -head * 0.1f);
                        Vector3 b1 = b0 + new Vector3(s * 0.16f, 0.3f, -0.05f);
                        WaterBuilder.BoxBetween(m, b0, b1, 0.016f, 0.016f, bone);
                        WaterBuilder.BoxBetween(m, b1, b1 + new Vector3(s * 0.1f, 0.18f, 0.08f), 0.013f, 0.013f, bone);
                        WaterBuilder.BoxBetween(m, (b0 + b1) * 0.5f, (b0 + b1) * 0.5f + new Vector3(0, 0.14f, 0.12f), 0.013f, 0.013f, bone);
                    }
                }
            });
            a.Tail = Part(a.Body, "Tail", new Vector3(0, tall * 0.3f, -len * 0.5f), material, m =>
            {
                float thick = kind == AnimalKind.Fox || kind == AnimalKind.Squirrel ? wide * 0.5f : wide * 0.3f;
                m.Box(new Vector3(0, 0, -tail * 0.35f), new Vector3(thick, thick, tail * 0.7f), coat);
                m.Box(new Vector3(0, 0, -tail * 0.85f), new Vector3(thick * 0.85f, thick * 0.85f, tail * 0.3f), tailTip);
            });
            a.Tail.localRotation = Quaternion.Euler(tailLift, 0, 0);

            a.Legs = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                float sx = (i % 2 == 0 ? -1 : 1) * wide * 0.32f;
                float sz = kind == AnimalKind.Chicken ? 0 : (i < 2 ? 1 : -1) * len * 0.38f;
                float thick = Mathf.Max(0.03f, wide * 0.2f);
                a.Legs[i] = Part(a.Root, "Leg " + i, new Vector3(sx, leg, sz), material, m =>
                {
                    m.Box(new Vector3(0, -leg * 0.5f, 0), new Vector3(thick, leg, thick), MeshBuilder.Shade(coat, 0.86f));
                });
            }
            if (kind == AnimalKind.Chicken)
            {
                // Two legs, not four, and a red comb.
                a.Legs[2].localScale = Vector3.zero;
                a.Legs[3].localScale = Vector3.zero;
                Part(a.Neck, "Comb", new Vector3(0, neck + head * 0.75f, head * 0.45f), material, m =>
                {
                    m.Box(Vector3.zero, new Vector3(0.015f, 0.05f, 0.07f), C(214, 40, 40));
                });
            }
            return a;
        }

        // ---------- birds ----------

        public sealed class BirdModel
        {
            public Transform Root, WingL, WingR;
        }

        /// <param name="span">Wing tip to wing tip, metres.</param>
        public static BirdModel Bird(Transform parent, Material material, float span, Color32 body, Color32 wing)
        {
            var b = new BirdModel();
            b.Root = new GameObject("Bird").transform;
            b.Root.SetParent(parent, false);
            float len = span * 0.42f, thick = span * 0.09f;
            Part(b.Root, "Body", Vector3.zero, material, m =>
            {
                m.Box(Vector3.zero, new Vector3(thick, thick, len), body);
                m.Box(new Vector3(0, thick * 0.2f, len * 0.56f), new Vector3(thick * 0.8f, thick * 0.8f, thick * 1.1f), MeshBuilder.Shade(body, 0.85f));
                // Tail fan.
                m.Tri(new Vector3(0, 0, -len * 0.45f), new Vector3(-thick * 1.3f, 0, -len * 0.95f), new Vector3(thick * 1.3f, 0, -len * 0.95f), wing, Vector3.up);
            });
            for (int side = -1; side <= 1; side += 2)
            {
                int s = side;
                Transform w = Part(b.Root, s < 0 ? "Left wing" : "Right wing", new Vector3(s * thick * 0.4f, thick * 0.3f, 0), material, m =>
                {
                    float half = span * 0.5f;
                    Vector3 root0 = new Vector3(0, 0, len * 0.3f), root1 = new Vector3(0, 0, -len * 0.25f);
                    Vector3 mid0 = new Vector3(s * half * 0.55f, 0, len * 0.34f), mid1 = new Vector3(s * half * 0.6f, 0, -len * 0.2f);
                    Vector3 tip = new Vector3(s * half, 0, -len * 0.05f);
                    m.Quad(root0, mid0, mid1, root1, wing, Vector3.up);
                    m.Tri(mid0, tip, mid1, MeshBuilder.Shade(wing, 0.8f), Vector3.up);
                });
                if (s < 0) b.WingL = w;
                else b.WingR = w;
            }
            return b;
        }

        /// <summary>Wings up (positive) or down (negative), in degrees.</summary>
        public static void Flap(BirdModel b, float degrees)
        {
            b.WingL.localRotation = Quaternion.Euler(0, 0, -degrees);
            b.WingR.localRotation = Quaternion.Euler(0, 0, degrees);
        }
    }
}
