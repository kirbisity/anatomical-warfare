using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The pictures on the armies' own flags (the content pack's tables/armyflags.json has whose each is and what it rests on), drawn as <see cref="StandardCloths"/> draws the page's: flat convex pieces laid on
    /// the cloth, its ground left the flag's own colour. Simple shapes, to be read at a few metres: not heraldic drawing.
    /// Places are the cloth's fractions, x from the staff out to the fly, y down.
    /// </summary>
    public static class ArmyFlagCloths
    {
        private static readonly HashSet<string> Painted = new HashSet<string>
        {
            "stGeorge", "royalEngland", "lilies", "ermine", "burgundy", "castile", "cortes", "union", "order", "baucent", "voc", "threeStars", "doubleCross", "hollyhock", "ishida", "takeda", "eiraku", "tomoe",
            "risingSun", "swiss", "tricolore", "plain",
        };

        private static Hacs.Content.ArmyFlags _flags;

        /// <summary>The armies' flags, read once.</summary>
        public static Hacs.Content.ArmyFlags Flags => _flags ??= Hacs.Content.ArmyFlags.Load();

        /// <summary>The flag whose cloth is this colour, or null.</summary>
        public static Hacs.Content.ArmyFlag Of(Color32 cloth) => Flags.Of("#" + cloth.r.ToString("x2") + cloth.g.ToString("x2") + cloth.b.ToString("x2"));

        /// <summary>Whether a flag of this name has a picture here ("plain": the bare cloth).</summary>
        public static bool Paints(string flag) => Painted.Contains(flag);

        private static Color32 C(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 0);
        private static readonly Color32 White = C(0xf2eee4), Red = C(0xb3161b), Gold = C(0xd9a93a), Black = C(0x17161a), Blue = C(0x24398a), Purple = C(0x5d2a5e), Orange = C(0xd06a1a), Sea = C(0x26468c);

        public static List<StandardCloths.Shape> ShapesOf(string flag, StandardCloths.Canvas c, bool turned)
        {
            var shapes = new List<StandardCloths.Shape>();
            int layer = 0;
            // (a square cloth's fractions are the same length each way; `k`: how much wider a fraction down is than one across)
            float k = c.H / c.W;
            void Poly(Color32 colour, params float[] xy)
            {
                var ring = new List<Vector2>();
                for (int i = 0; i + 1 < xy.Length; i += 2) ring.Add(new Vector2(xy[i], xy[i + 1]));
                ring = Clipped(ring);
                if (ring.Count < 3) return;
                for (int i = 0; i < ring.Count; i++) ring[i] = c.At(ring[i].x, ring[i].y);
                shapes.Add(new StandardCloths.Shape(ring, colour, layer));
            }
            void Rect(Color32 colour, float x0, float y0, float x1, float y1) => Poly(colour, x0, y0, x1, y0, x1, y1, x0, y1);
            // a round of radius r (fractions of the width)
            void Disc(Color32 colour, float x, float y, float r, int sides = 20)
            {
                var ring = new float[sides * 2];
                for (int i = 0; i < sides; i++) { double a = 2 * Math.PI * i / sides; ring[i * 2] = x + r * (float)Math.Cos(a); ring[i * 2 + 1] = y + r * (float)Math.Sin(a) / k; }
                Poly(colour, ring);
            }
            // a bar from one point to another, w wide (fractions of the width)
            void Bar(Color32 colour, float x0, float y0, float x1, float y1, float w, float w1 = -1)
            {
                if (w1 < 0) w1 = w;
                var a = new Vector2(x0, y0 * k); var b = new Vector2(x1, y1 * k);
                Vector2 along = (b - a).normalized, side = new Vector2(-along.y, along.x) / 2;
                Vector2 p = a + side * w, q = b + side * w1, r = b - side * w1, s = a - side * w;
                Poly(colour, p.x, p.y / k, q.x, q.y / k, r.x, r.y / k, s.x, s.y / k);
            }
            // a stroke of writing in a box of height h whose middle is at (x, y): the right way round on either face
            void Ink(Color32 colour, float x, float y, float h, float w, params float[] strokes)
            {
                for (int i = 0; i + 3 < strokes.Length; i += 4)
                {
                    float ax = (strokes[i] - 0.5f) * h, bx = (strokes[i + 2] - 0.5f) * h;
                    if (turned) { ax = -ax; bx = -bx; }
                    float mx = turned ? 1 - x : x;
                    Bar(colour, mx + ax, y + (strokes[i + 1] - 0.5f) * h / k, mx + bx, y + (strokes[i + 3] - 0.5f) * h / k, w * h);
                }
            }
            void Cross(Color32 colour, float half, float reach = 0.5f)
            {
                Rect(colour, 0.5f - half, 0.5f - reach, 0.5f + half, 0.5f + reach);
                Rect(colour, 0.5f - reach, 0.5f - half, 0.5f + reach, 0.5f + half);
            }
            switch (flag)
            {
                case "stGeorge": Cross(Red, 0.09f); break;
                case "order": Cross(White, 0.1f); break;
                case "swiss": Cross(White, 0.09f, 0.32f); break;
                case "baucent": Rect(Black, 0, 0, 1, 0.42f); break;
                case "tricolore": Rect(Blue, 0, 0, 1 / 3f, 1); Rect(Red, 2 / 3f, 0, 1, 1); break;
                case "doubleCross":
                    Rect(White, 0.45f, 0.12f, 0.55f, 0.9f); Rect(White, 0.32f, 0.26f, 0.68f, 0.35f); Rect(White, 0.24f, 0.46f, 0.76f, 0.56f);
                    break;
                case "lilies":
                    foreach (var (x, y) in new[] { (0.27f, 0.28f), (0.73f, 0.28f), (0.5f, 0.72f) }) Lily(x, y, 0.4f);
                    break;
                case "royalEngland":
                    // (France strewn with lilies first and last, the edge cutting them; the lions of England, walking and looking out, in the other two)
                    Rect(Blue, 0, 0, 0.5f, 0.5f); Rect(Blue, 0.5f, 0.5f, 1, 1);
                    layer = 1;
                    foreach (float o in new[] { 0f, 0.5f })
                        foreach (var (x, y) in new[] { (0.13f, 0.12f), (0.37f, 0.12f), (0.25f, 0.25f), (0.13f, 0.38f), (0.37f, 0.38f) }) Lily(o + x, o + y, 0.17f);
                    foreach (var (ox, oy) in new[] { (0.5f, 0f), (0f, 0.5f) })
                        for (int n = 0; n < 3; n++) Leopard(ox + 0.25f, oy + 0.1f + n * 0.152f, 0.36f);
                    break;
                case "ermine":
                    for (int row = 0; row < 4; row++)
                        for (int at = 0; at < (row % 2 == 0 ? 3 : 2); at++)
                        {
                            float x = (row % 2 == 0 ? 0.2f : 0.35f) + at * 0.3f, y = 0.15f + row * 0.235f;
                            Poly(Black, x, y - 0.045f, x + 0.05f, y + 0.09f, x, y + 0.07f, x - 0.05f, y + 0.09f);
                            Disc(Black, x, y - 0.075f, 0.018f, 8); Disc(Black, x - 0.04f, y - 0.04f, 0.018f, 8); Disc(Black, x + 0.04f, y - 0.04f, 0.018f, 8);
                        }
                    break;
                case "burgundy":
                    foreach (int way in new[] { 1, -1 })
                    {
                        float y0 = way > 0 ? 0.05f : 0.95f, y1 = 1 - y0;
                        Bar(Red, 0.05f, y0, 0.95f, y1, 0.075f);
                        // (the lopped branches: stubs on either side by turns, leaning outward)
                        for (int n = 0; n < 8; n++)
                        {
                            float t = 0.1f + n * 0.115f, x = 0.05f + 0.9f * t, y = y0 + (y1 - y0) * t, hand = n % 2 == 0 ? 1 : -1;
                            Bar(Red, x, y, x + 0.075f * hand + 0.02f, y - (0.075f * hand - 0.02f) * way, 0.05f);
                        }
                    }
                    break;
                case "castile":
                    Rect(White, 0.5f, 0, 1, 0.5f); Rect(White, 0, 0.5f, 0.5f, 1);
                    layer = 1;
                    foreach (var (x, y) in new[] { (0.25f, 0.25f), (0.75f, 0.75f) })
                    {
                        Rect(Gold, x - 0.14f, y, x + 0.14f, y + 0.16f);
                        Rect(Gold, x - 0.14f, y - 0.09f, x - 0.075f, y); Rect(Gold, x + 0.075f, y - 0.09f, x + 0.14f, y); Rect(Gold, x - 0.04f, y - 0.15f, x + 0.04f, y);
                    }
                    foreach (var (x, y) in new[] { (0.75f, 0.25f), (0.25f, 0.75f) })
                    {
                        // a lion reared up: body, head, four limbs, tail
                        Bar(Purple, x + 0.05f, y + 0.08f, x - 0.04f, y - 0.07f, 0.09f); Disc(Purple, x - 0.055f, y - 0.11f, 0.045f, 12);
                        Bar(Purple, x - 0.04f, y - 0.05f, x - 0.14f, y - 0.09f, 0.03f); Bar(Purple, x - 0.01f, y, x - 0.13f, y + 0.02f, 0.03f);
                        Bar(Purple, x + 0.04f, y + 0.07f, x - 0.06f, y + 0.15f, 0.035f); Bar(Purple, x + 0.06f, y + 0.08f, x + 0.07f, y + 0.18f, 0.035f);
                        Bar(Purple, x + 0.08f, y + 0.08f, x + 0.14f, y - 0.01f, 0.022f); Bar(Purple, x + 0.14f, y - 0.01f, x + 0.1f, y - 0.12f, 0.022f);
                    }
                    layer = 2;
                    foreach (var (x, y) in new[] { (0.25f, 0.25f), (0.75f, 0.75f) }) Rect(Blue, x - 0.03f, y + 0.07f, x + 0.03f, y + 0.16f);
                    break;
                case "cortes":
                    for (int row = 0; row < 4; row++)
                        for (int at = 0; at < 6; at++)
                        {
                            float x = (at + (row % 2) * 0.5f) / 6f, y = (row + 1) / 4f;
                            Poly(Sea, x + 0.015f, y, x + 0.06f, y - 0.22f, x + 0.1f, y);
                        }
                    layer = 1;
                    Cross(Red, 0.07f, 0.36f);
                    break;
                case "union":
                    Bar(White, 0, 0, 1, 1, 0.24f); Bar(White, 0, 1, 1, 0, 0.24f);
                    layer = 1;
                    // (St Patrick's: each arm off the middle of its white, the four turned round the centre)
                    for (int n = 0; n < 4; n++)
                    {
                        double a = Math.PI / 4 + n * Math.PI / 2;
                        float ux = (float)Math.Cos(a), uy = (float)Math.Sin(a), ox = -uy * 0.04f, oy = ux * 0.04f;
                        Bar(Red, 0.5f + ox, 0.5f + oy, 0.5f + ox + ux * 0.75f, 0.5f + oy + uy * 0.75f, 0.08f);
                    }
                    layer = 2; Cross(White, 0.165f);
                    layer = 3; Cross(Red, 0.1f);
                    break;
                case "voc":
                    Rect(Orange, 0, 0, 1, 1 / 3f); Rect(Sea, 0, 2 / 3f, 1, 1);
                    layer = 1;
                    Ink(Black, 0.5f, 0.5f, 0.44f, 0.09f, 0.18f, 0.1f, 0.5f, 0.9f, 0.5f, 0.9f, 0.82f, 0.1f);
                    Ink(Black, 0.38f, 0.5f, 0.2f, 0.13f, 0.3f, 0f, 0.7f, 0f, 0.7f, 0f, 1f, 0.5f, 1f, 0.5f, 0.7f, 1f, 0.7f, 1f, 0.3f, 1f, 0.3f, 1f, 0f, 0.5f, 0f, 0.5f, 0.3f, 0f);
                    Ink(Black, 0.64f, 0.5f, 0.2f, 0.13f, 0.9f, 0.1f, 0.5f, 0f, 0.5f, 0f, 0.05f, 0.5f, 0.05f, 0.5f, 0.5f, 1f, 0.5f, 1f, 0.9f, 0.9f);
                    break;
                case "threeStars":
                    foreach (var (x, y) in new[] { (0.15f, 0.42f), (0.15f, 0.76f), (0.45f, 0.72f) }) Star(x, y, 0.085f);
                    break;
                case "risingSun":
                    for (int n = 0; n < 16; n++)
                    {
                        double a = 2 * Math.PI * n / 16, h = Math.PI / 16;
                        Poly(Red, 0.5f, 0.5f, 0.5f + 0.9f * (float)Math.Cos(a - h / 2), 0.5f + 0.9f * (float)Math.Sin(a - h / 2), 0.5f + 0.9f * (float)Math.Cos(a + h / 2), 0.5f + 0.9f * (float)Math.Sin(a + h / 2));
                    }
                    Disc(Red, 0.5f, 0.5f, 0.2f, 28);
                    break;
                case "hollyhock":
                    foreach (float y in new[] { 0.16f, 0.5f, 0.84f })
                    {
                        layer = 0; Disc(Black, 0.5f, y, 0.42f, 28);
                        layer = 1; Disc(White, 0.5f, y, 0.37f, 28);
                        layer = 2;
                        for (int n = 0; n < 3; n++)
                        {
                            // a heart-shaped leaf, its point to the middle
                            double a = -Math.PI / 2 + n * 2 * Math.PI / 3;
                            float ux = (float)Math.Cos(a), uy = (float)Math.Sin(a);
                            float X(float along, float aside) => 0.5f + ux * along - uy * aside;
                            float Y(float along, float aside) => y + (uy * along + ux * aside) / k;
                            Disc(Black, X(0.23f, 0.075f), Y(0.23f, 0.075f), 0.09f, 14); Disc(Black, X(0.23f, -0.075f), Y(0.23f, -0.075f), 0.09f, 14);
                            Poly(Black, X(0.03f, 0), Y(0.03f, 0), X(0.19f, 0.155f), Y(0.19f, 0.155f), X(0.27f, 0), Y(0.27f, 0), X(0.19f, -0.155f), Y(0.19f, -0.155f));
                        }
                    }
                    break;
                case "takeda":
                    foreach (float y in new[] { 0.16f, 0.5f, 0.84f })
                        foreach (var (ax, ay) in new[] { (0f, -1f), (0f, 1f), (-1f, 0f), (1f, 0f) })
                        {
                            float x = 0.5f + ax * 0.2f, yy = y + ay * 0.2f * 0.75f / k;
                            Poly(White, x, yy - 0.13f / k, x + 0.175f, yy, x, yy + 0.13f / k, x - 0.175f, yy);
                        }
                    break;
                case "eiraku":
                {
                    Color32 ground = C(0xd6b02c);
                    foreach (float y in new[] { 0.16f, 0.5f, 0.84f })
                    {
                        layer = 0; Disc(Black, 0.5f, y, 0.42f, 28);
                        layer = 1; Disc(ground, 0.5f, y, 0.36f, 28);
                        layer = 2; Rect(Black, 0.36f, y - 0.14f / k, 0.64f, y + 0.14f / k);
                        // (the coin's four characters, as marks round its hole)
                        Rect(Black, 0.44f, y - 0.31f / k, 0.56f, y - 0.19f / k); Rect(Black, 0.44f, y + 0.19f / k, 0.56f, y + 0.31f / k);
                        Rect(Black, 0.19f, y - 0.06f / k, 0.31f, y + 0.06f / k); Rect(Black, 0.69f, y - 0.06f / k, 0.81f, y + 0.06f / k);
                        layer = 3; Rect(ground, 0.41f, y - 0.09f / k, 0.59f, y + 0.09f / k);
                    }
                    break;
                }
                case "tomoe":
                    foreach (float y in new[] { 0.16f, 0.5f, 0.84f })
                        for (int n = 0; n < 3; n++)
                        {
                            double a = -Math.PI / 2 + n * 2 * Math.PI / 3;
                            float hand = turned ? -1 : 1;
                            Disc(Black, 0.5f + 0.19f * (float)Math.Cos(a), y + 0.19f * (float)Math.Sin(a) / k, 0.12f, 16);
                            // its tail, thinning round the ring
                            for (int s = 0; s < 6; s++)
                            {
                                double a0 = a + hand * s * 0.26, a1 = a0 + hand * 0.28;
                                float r0 = 0.22f + s * 0.022f, r1 = r0 + 0.022f;
                                Bar(Black, 0.5f + r0 * (float)Math.Cos(a0), y + r0 * (float)Math.Sin(a0) / k, 0.5f + r1 * (float)Math.Cos(a1), y + r1 * (float)Math.Sin(a1) / k, 0.17f - s * 0.026f, 0.144f - s * 0.026f);
                            }
                        }
                    break;
                case "ishida":
                {
                    float[] great = { 0.08f, 0.36f, 0.92f, 0.36f, 0.5f, 0.05f, 0.47f, 0.45f, 0.47f, 0.45f, 0.1f, 0.95f, 0.5f, 0.42f, 0.9f, 0.95f }, one = { 0.08f, 0.5f, 0.92f, 0.5f };
                    float[] tenThousand = { 0.08f, 0.15f, 0.92f, 0.15f, 0.42f, 0.15f, 0.36f, 0.55f, 0.36f, 0.55f, 0.1f, 0.95f, 0.38f, 0.45f, 0.82f, 0.45f, 0.82f, 0.45f, 0.74f, 0.92f, 0.74f, 0.92f, 0.6f, 0.86f };
                    float[] luck = { 0.08f, 0.2f, 0.92f, 0.2f, 0.5f, 0.02f, 0.5f, 0.45f, 0.2f, 0.45f, 0.8f, 0.45f, 0.24f, 0.62f, 0.76f, 0.62f, 0.24f, 0.62f, 0.24f, 0.95f, 0.76f, 0.62f, 0.76f, 0.95f, 0.24f, 0.95f, 0.76f, 0.95f };
                    float[][] words = { great, one, great, tenThousand, great, luck };
                    for (int n = 0; n < words.Length; n++) Ink(Black, 0.5f, 0.09f + n * 0.164f, 0.5f, 0.11f, words[n]);
                    break;
                }
            }
            return shapes;

            // a lion walking, its head toward the staff and turned to us, `s` long: body, head, legs (one forepaw lifted), the tail over its back
            void Leopard(float x, float y, float s)
            {
                Bar(Gold, x - 0.24f * s, y, x + 0.28f * s, y + 0.01f * s, 0.15f * s, 0.12f * s);
                Disc(Gold, x - 0.32f * s, y - 0.07f * s, 0.095f * s, 12);
                Bar(Gold, x - 0.24f * s, y + 0.02f * s, x - 0.42f * s, y + 0.09f * s, 0.05f * s); Bar(Gold, x - 0.15f * s, y + 0.03f * s, x - 0.17f * s, y + 0.2f * s, 0.055f * s);
                Bar(Gold, x + 0.17f * s, y + 0.03f * s, x + 0.12f * s, y + 0.2f * s, 0.055f * s); Bar(Gold, x + 0.26f * s, y + 0.03f * s, x + 0.29f * s, y + 0.2f * s, 0.055f * s);
                Bar(Gold, x + 0.28f * s, y - 0.01f * s, x + 0.4f * s, y - 0.09f * s, 0.035f * s); Bar(Gold, x + 0.4f * s, y - 0.09f * s, x + 0.24f * s, y - 0.17f * s, 0.035f * s);
                Disc(Gold, x + 0.23f * s, y - 0.17f * s, 0.032f * s, 8);
            }

            // a fleur-de-lis, `s` high
            void Lily(float x, float y, float s)
            {
                Poly(Gold, x, y - 0.5f * s, x + 0.13f * s, y - 0.15f * s, x, y + 0.12f * s, x - 0.13f * s, y - 0.15f * s);
                foreach (int h in new[] { 1, -1 })
                {
                    Poly(Gold, x + h * 0.08f * s, y + 0.08f * s, x + h * 0.17f * s, y - 0.18f * s, x + h * 0.3f * s, y - 0.06f * s, x + h * 0.2f * s, y + 0.08f * s);
                    Poly(Gold, x + h * 0.17f * s, y - 0.18f * s, x + h * 0.32f * s, y - 0.26f * s, x + h * 0.42f * s, y - 0.14f * s, x + h * 0.4f * s, y, x + h * 0.3f * s, y - 0.06f * s);
                    Poly(Gold, x + h * 0.03f * s, y + 0.18f * s, x + h * 0.12f * s, y + 0.18f * s, x + h * 0.27f * s, y + 0.34f * s, x + h * 0.14f * s, y + 0.34f * s);
                }
                Rect(Gold, x - 0.22f * s, y + 0.1f * s, x + 0.22f * s, y + 0.17f * s);
                Poly(Gold, x, y + 0.15f * s, x + 0.08f * s, y + 0.3f * s, x, y + 0.45f * s, x - 0.08f * s, y + 0.3f * s);
            }

            void Star(float x, float y, float r)
            {
                for (int n = 0; n < 5; n++)
                {
                    // (each point with its share of the middle: a kite)
                    double a = -Math.PI / 2 + n * 2 * Math.PI / 5, h = Math.PI / 5;
                    Poly(White, x, y, x + 0.4f * r * (float)Math.Cos(a - h), y + 0.4f * r * (float)Math.Sin(a - h) / k, x + r * (float)Math.Cos(a), y + r * (float)Math.Sin(a) / k,
                        x + 0.4f * r * (float)Math.Cos(a + h), y + 0.4f * r * (float)Math.Sin(a + h) / k);
                }
            }
        }

        /// <summary>A convex ring cut to the cloth (a hair inside its edges, where a decal still lands on it).</summary>
        private static List<Vector2> Clipped(List<Vector2> ring)
        {
            const float In = 0.006f;
            for (int edge = 0; edge < 4; edge++)
            {
                float Inside(Vector2 p) => edge == 0 ? p.x - In : edge == 1 ? 1 - In - p.x : edge == 2 ? p.y - In : 1 - In - p.y;
                var kept = new List<Vector2>();
                for (int i = 0; i < ring.Count; i++)
                {
                    Vector2 a = ring[i], b = ring[(i + 1) % ring.Count];
                    float da = Inside(a), db = Inside(b);
                    if (da >= 0) kept.Add(a);
                    if (da >= 0 != db >= 0) kept.Add(Vector2.Lerp(a, b, da / (da - db)));
                }
                ring = kept;
                if (ring.Count < 3) break;
            }
            return ring;
        }
    }
}
