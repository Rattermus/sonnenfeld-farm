// Sonnenfeld Farm – prozedurale Grafik (Port von grafik.py).
// Alles wird per Code gezeichnet, es gibt keine Bilddateien. Sprites werden mehrfach so groß gezeichnet
// (Supersampling) und dann weich verkleinert. Q = Grafik-Qualität (1 oder 2, je nach Bildschirmgröße).
using System;
using System.Collections.Generic;
using UnityEngine;
using static Sonnenfeld.FD;

namespace Sonnenfeld
{
    public static class Art
    {
        const int SS = 3;
        public static int Q = 1;

        static readonly Color32 G1 = C(64, 140, 58), G2 = C(92, 176, 70), G3 = C(134, 206, 92), UNRIPE = C(132, 182, 74);
        static readonly Color32 BRASS = C(214, 166, 78), COPPER = C(196, 112, 64);
        public const int SPRINKLER_W = 60, SPRINKLER_H = 64, HEAD_FRAMES = 32;
        public static readonly Dictionary<int, int> SPRINKLER_HUB = new Dictionary<int, int> { { 1, 26 }, { 2, 20 } };

        static Vector2 V(float x, float y) => new Vector2(x, y);
        static float Rad(float deg) => deg * Mathf.Deg2Rad;

        // ================================================================ fertige Grafiken
        public static Texture2D[,] plant;              // [Sorte, Stufe]
        static Color32[][,] plantPx;                   // Pixel für das Einfärben (Golden/Gefroren)
        public static Texture2D dead, burnt;
        public static Texture2D[] soilDry, soilWet, grass;
        public static Texture2D hills, meadow, vignette;
        public static Texture2D[] cloudLight, cloudDark;
        public static readonly int[] CLOUD_W = { 150, 110, 190, 130, 170, 120, 200, 140, 160, 115 };
        public static Texture2D lamp, net, sail, softRect;
        /// <summary>Zaun-Laternen (nur Deko, leuchten nachts).</summary>
        public static Texture2D lantern, lanternGlass;
        public const int LANTERN_W = 16, LANTERN_H = 26;
        public static Dictionary<int, Texture2D> sprinklerBase = new Dictionary<int, Texture2D>();
        public static Dictionary<int, Texture2D[]> sprinklerHead = new Dictionary<int, Texture2D[]>();
        public static Texture2D[] droplets, pump;
        public static Texture2D white, circle, glow, ring, leafFill, leafEdge, streak;        static readonly Dictionary<(int, int, string), Texture2D> tintCache = new Dictionary<(int, int, string), Texture2D>();
        static readonly Dictionary<(string, int), Texture2D> iconCache = new Dictionary<(string, int), Texture2D>();
        static readonly Dictionary<(int, bool), Texture2D[]> millCache = new Dictionary<(int, bool), Texture2D[]>();
        static readonly Dictionary<(uint, uint), Texture2D> gradCache = new Dictionary<(uint, uint), Texture2D>();

        /// <summary>Alle Grafiken einmal vorab erzeugen.</summary>
        public static void Build(int quality)
        {
            Q = Mathf.Clamp(quality, 1, 3);
            white = Solid(Color.white);
            circle = MakeCircle(128);
            glow = MakeGlow(128);
            softRect = MakeSoftRect(128, 0.22f);
            ring = MakeRing();
            leafFill = MakeDiamond(0.72f);
            leafEdge = MakeDiamond(1f);
            streak = MakeStreak();

            plant = new Texture2D[PLANTS.Length, 5];
            plantPx = new Color32[PLANTS.Length * 5][,];
            for (int i = 0; i < PLANTS.Length; i++)
                for (int st = 0; st < 5; st++)
                    plant[i, st] = BuildPlant(i, st);
            dead = BuildDead(false);
            burnt = BuildDead(true);
            soilDry = new Texture2D[4];
            soilWet = new Texture2D[4];
            grass = new Texture2D[4];
            for (int i = 0; i < 4; i++)
            {
                soilDry[i] = SoilTexture(TILE - 4, false, 100 + i);
                soilWet[i] = SoilTexture(TILE - 4, true, 100 + i);
                grass[i] = GrassTexture(TILE - 4, 200 + i);
            }
            hills = BuildHills(W, 70);
            meadow = BuildMeadow();
            cloudLight = new Texture2D[CLOUD_W.Length];
            cloudDark = new Texture2D[CLOUD_W.Length];
            for (int i = 0; i < CLOUD_W.Length; i++)
            {
                cloudLight[i] = BuildCloud(CLOUD_W[i], 300 + i, false);
                cloudDark[i] = BuildCloud(CLOUD_W[i], 300 + i, true);
            }
            vignette = BuildVignette();
            lamp = BuildLamp();
            lantern = BuildLantern(false);
            lanternGlass = BuildLantern(true);
            luckyStar = BuildLuckyStar();
            net = BuildNet(TILE - 4);
            sail = BuildSail(TILE - 4);
            foreach (int lv in new[] { 1, 2 })
            {
                sprinklerBase[lv] = BuildSprinklerBase(lv);
                var frames = new Texture2D[HEAD_FRAMES];
                for (int i = 0; i < HEAD_FRAMES; i++) frames[i] = BuildSprinklerHead(lv, i * Mathf.PI * 2 / HEAD_FRAMES);
                sprinklerHead[lv] = frames;
            }
            droplets = BuildDroplets();
            pump = new Texture2D[8];
            for (int i = 0; i < 8; i++) pump[i] = BuildPump(-0.35f + i * 0.1f, 72, 100);
        }

        // ================================================================ einfache Bausteine
        static Texture2D NewTex(int w, int h, bool mips = false)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, mips)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave, anisoLevel = mips ? 2 : 1,
            };
        }

        static Texture2D Solid(Color c)
        {
            var t = NewTex(4, 4);
            var px = new Color[16];
            for (int i = 0; i < 16; i++) px[i] = c;
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        static Texture2D MakeCircle(int n)
        {
            var cv = new Canvas(n * 4, n * 4);
            cv.FillCircle(n * 2, n * 2, n * 2 - 2, new Color32(255, 255, 255, 255));
            return cv.ToTexture(n, n);
        }

        static Texture2D MakeGlow(int n)
        {
            var t = NewTex(n, n);
            var px = new Color32[n * n];
            float R = n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - R) * (x + 0.5f - R) + (y + 0.5f - R) * (y + 0.5f - R)) / R;
                    float v = Mathf.Pow(Mathf.Clamp01(1 - d), 1.8f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * v));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        /// <summary>Rechteckige Maske: innen voll, zum Rand weich auslaufend (edge = Anteil des Randbereichs).</summary>
        static Texture2D MakeSoftRect(int n, float edge)
        {
            var t = NewTex(n, n);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float dx = Mathf.Min(u, 1 - u) / edge, dy = Mathf.Min(v, 1 - v) / edge;
                    float a = Mathf.SmoothStep(0, 1, Mathf.Clamp01(dx)) * Mathf.SmoothStep(0, 1, Mathf.Clamp01(dy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * a));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        static Texture2D MakeRing()
        {
            var cv = new Canvas(256, 128);
            cv.EllipseRing(4, 4, 248, 120, 12, new Color32(255, 255, 255, 255));
            return cv.ToTexture(64, 32);
        }

        static Texture2D MakeDiamond(float k)
        {
            var cv = new Canvas(128, 56);
            float cx = 64, cy = 28, L = 62 * k, w = 26 * k;
            cv.FillPoly(new[] { V(cx + L, cy), V(cx, cy + w), V(cx - L, cy), V(cx, cy - w) }, new Color32(255, 255, 255, 255));
            return cv.ToTexture(32, 14);
        }

        static Texture2D MakeStreak()
        {
            var cv = new Canvas(5 * 6, 16 * 6);
            cv.ThickLine(V(3.5f * 6, 0.5f * 6), V(0.5f * 6, 15.5f * 6), 6, new Color32(255, 255, 255, 255));
            return cv.ToTexture(5 * 2, 16 * 2);
        }

        /// <summary>Senkrechter Farbverlauf (1 x 64), wird gestreckt gezeichnet.</summary>
        public static Texture2D Gradient(Color32 top, Color32 bot)
        {
            var key = (Pack(top), Pack(bot));
            if (gradCache.TryGetValue(key, out var t) && t != null) return t;
            if (gradCache.Count > 300) { foreach (var x in gradCache.Values) UnityEngine.Object.Destroy(x); gradCache.Clear(); }
            t = NewTex(1, 64);
            var px = new Color32[64];
            for (int y = 0; y < 64; y++)
            {
                var c = Mix(bot, top, y / 63f);   // Zeile 0 = unten
                c.a = 255;
                px[y] = c;
            }
            t.SetPixels32(px);
            t.Apply();
            gradCache[key] = t;
            return t;
        }

        static uint Pack(Color32 c) => (uint)(c.r << 24 | c.g << 16 | c.b << 8 | c.a);

        static void MaskRounded(Canvas s, float rad)
        {
            var mask = new Canvas(s.W, s.H);
            mask.RoundRect(0, 0, s.W, s.H, rad, new Color32(255, 255, 255, 255));
            for (int i = 0; i < s.px.Length; i++)
                if (mask.px[i].a == 0) s.px[i] = new Color32(0, 0, 0, 0);
        }

        static IList<Vector2> StarPts(float cx, float cy, float r1, float r2, int n = 5, float rot = -Mathf.PI / 2)
        {
            var pts = new List<Vector2>();
            for (int i = 0; i < n * 2; i++)
            {
                float r = i % 2 == 0 ? r1 : r2;
                float a = rot + i * Mathf.PI / n;
                pts.Add(V(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r));
            }
            return pts;
        }

        static float U(System.Random r, float a, float b) => (float)(a + r.NextDouble() * (b - a));
        static int RI(System.Random r, int a, int b) => r.Next(a, b + 1);   // wie random.randint (inklusive b)

        // ================================================================ Pflanzen
        static Color32 Crop(Color32 color, float f) => Mix(UNRIPE, color, f);

        static void Weizen(Pen P, float f, Color32 color)
        {
            var straw = Mix(C(120, 170, 70), C(214, 178, 92), f);
            var ear = Mix(C(140, 186, 82), C(238, 202, 100), f);
            P.Leaf(V(-2, 0), V(-17, -22), 4, G2, bend: -3);
            P.Leaf(V(2, 0), V(17, -20), 4, G1, bend: 3);
            foreach (float dx in new float[] { -12, 12, -6, 6, 0 })
            {
                var top = V(dx * 1.15f, -36 - (6 - Mathf.Abs(dx) * 0.4f));
                P.Line(V(dx * 0.35f, 0), top, 1.5f, straw, 0.7f);
                float ex = top.x, ey = top.y;
                P.Ellipse(ex, ey - 7, 6.5f, 16, ear, 0.9f);
                for (int k = 0; k < 3; k++)
                    P.Line(ex - 2.4f, ey - 11 + k * 4, ex + 2.4f, ey - 9 + k * 4, 0.5f, Shade(ear, 0.72f), 0);
                P.Line(ex, ey - 14, ex - 2, ey - 21, 0.45f, Shade(ear, 1.2f), 0);
                P.Line(ex + 1, ey - 14, ex + 3, ey - 20, 0.45f, Shade(ear, 1.2f), 0);
            }
        }

        static void Mais(Pen P, float f, Color32 color)
        {
            P.Line(0, 0, 0, -50, 3.4f, C(80, 160, 60));
            P.Leaf(V(0, -8), V(-22, -18), 7, G2, bend: -4);
            P.Leaf(V(0, -16), V(22, -28), 7, G1, bend: 4);
            P.Leaf(V(0, -32), V(-18, -44), 6, G3, bend: -3);
            var c = Crop(color, f);
            P.Leaf(V(3, -18), V(9, -44), 12, C(120, 185, 80), vein: false);
            P.Ellipse(7, -32, 10, 22, c);
            for (int row = 0; row < 5; row++)
                foreach (float colx in new[] { -2.2f, 1.8f })
                    P.Circle(7 + colx, -40 + row * 4, 1.3f, Shade(c, 1.12f), 0.35f, false);
            P.Leaf(V(4, -20), V(12, -38), 5, C(110, 180, 70), vein: false);
            foreach (float a in new float[] { -6, 0, 6 })
                P.Line(0, -50, a, -57, 0.8f, C(225, 205, 140), 0.4f);
        }

        static void Karotte(Pen P, float f, Color32 color)
        {
            foreach (float ang in new float[] { -62, -32, -8, 16, 40, 66 })
            {
                float a = Rad(ang);
                const float L = 28;
                var tip = V(Mathf.Sin(a) * L, -4 - Mathf.Cos(a) * L);
                P.Line(V(0, -3), tip, 1.1f, G1, 0.6f);
                foreach (float t in new[] { 0.45f, 0.7f, 0.95f })
                    P.Circle(tip.x * t, -3 + (tip.y + 3) * t, 3.2f, t < 0.9f ? G2 : G3, 0.7f, false);
            }
            var c = Crop(color, f);
            P.Poly(new[] { V(-6.5f, -5), V(6.5f, -5), V(4, 4), V(-4, 4) }, c);
            P.Ellipse(0, -5, 13, 4, Shade(c, 1.1f), 0.6f, false);
            P.Line(-3, -1, 0, -1, 0.5f, Shade(c, 0.7f), 0);
            P.Line(1, 2, 3.5f, 2, 0.5f, Shade(c, 0.7f), 0);
            P.Ellipse(0, 4, 22, 7, C(104, 70, 42), 0.8f, false);
            P.Ellipse(-4, 3, 6, 2, C(134, 96, 60), 0, false);
        }

        static void Salat(Pen P, float f, Color32 color)
        {
            var c = Crop(color, f);
            var outer = C(66, 146, 58);
            for (int ang = -84; ang <= 84; ang += 28)
            {
                float a = Rad(ang);
                P.Leaf(V(0, -6), V(Mathf.Sin(a) * 25, -6 - Mathf.Cos(a) * 16), 15, outer, bend: 2);
            }
            var inner = Mix(outer, c, 0.55f);
            foreach (float ang in new float[] { -48, -16, 16, 48 })
            {
                float a = Rad(ang);
                P.Leaf(V(0, -8), V(Mathf.Sin(a) * 16, -8 - Mathf.Cos(a) * 15), 13, inner, bend: 1.5f);
            }
            P.Circle(0, -15, 10, c);
            P.Circle(-1, -16, 6, Shade(c, 1.12f), 0.5f, false);
        }

        static void Kartoffel(Pen P, float f, Color32 color)
        {
            var c = Mix(C(150, 140, 90), color, f);
            P.Circle(-14, -15, 9, G1);
            P.Circle(13, -16, 9, G1);
            P.Circle(-6, -27, 10, G2);
            P.Circle(8, -29, 9, G2);
            P.Circle(0, -19, 10, G3);
            foreach (var d in new[] { V(-8, -36), V(10, -37), V(1, -39) })
            {
                P.Circle(d.x, d.y, 2.6f, C(250, 248, 240), 0.6f, false);
                P.Circle(d.x, d.y, 1.0f, C(250, 210, 60), 0, false);
            }
            if (f > 0)
            {
                P.Ellipse(-10, -1, 15 * (0.6f + 0.4f * f), 10 * (0.6f + 0.4f * f), c);
                P.Ellipse(8, 1, 16 * (0.6f + 0.4f * f), 10 * (0.6f + 0.4f * f), c);
                foreach (var d in new[] { V(-13, -2), V(-7, 1), V(6, 2), V(11, -1) })
                    P.Circle(d.x, d.y, 0.8f, Shade(c, 0.6f), 0, false);
            }
        }

        static void Tomate(Pen P, float f, Color32 color)
        {
            P.Line(13, 2, 13, -52, 2.2f, C(155, 112, 70));
            P.Curve(new[] { V(0, 0), V(-3, -14), V(3, -28), V(-2, -42), V(2, -50) }, 2, C(70, 150, 60));
            P.Leaf(V(0, -12), V(-16, -18), 8, G1, bend: -2);
            P.Leaf(V(1, -24), V(17, -28), 8, G2, bend: 2);
            P.Leaf(V(-1, -36), V(-15, -42), 7, G2, bend: -2);
            P.Leaf(V(1, -46), V(12, -54), 5, G3);
            var c = Crop(color, f);
            foreach (var d in new[] { V(-8, -20), V(7, -16), V(-4, -33), V(9, -37), V(-9, -45) })
            {
                P.Circle(d.x, d.y, 6, c);
                foreach (float a in new float[] { -40, 0, 40 })
                {
                    float r = Rad(a);
                    P.Leaf(V(d.x, d.y - 5), V(d.x + Mathf.Sin(r) * 4, d.y - 5 - Mathf.Cos(r) * 3), 1.8f, G2, 0.4f, false);
                }
            }
        }

        static void Erdbeere(Pen P, float f, Color32 color)
        {
            foreach (var b in new[] { V(-13, -12), V(12, -14), V(0, -22) })
            {
                P.Line(V(0, 0), V(b.x, b.y + 4), 1, G1, 0.5f);
                foreach (float a in new float[] { -42, 0, 42 })
                {
                    float r = Rad(a);
                    P.Leaf(V(b.x, b.y + 4), V(b.x + Mathf.Sin(r) * 10, b.y + 4 - Mathf.Cos(r) * 10), 8, a != 0 ? G2 : G3, 0.8f);
                }
            }
            if (f < 0.6f)
            {
                foreach (var d in new[] { V(-6, -30), V(10, -26) })
                {
                    for (int a = 0; a < 5; a++)
                    {
                        float r = a * Mathf.PI * 2 / 5;
                        P.Circle(d.x + Mathf.Cos(r) * 2.4f, d.y + Mathf.Sin(r) * 2.4f, 1.8f, C(255, 255, 250), 0.4f, false);
                    }
                    P.Circle(d.x, d.y, 1.2f, C(250, 210, 60), 0, false);
                }
            }
            var c = Crop(color, f);
            foreach (var d in new[] { V(-10, -2), V(4, 0), V(14, -6), V(-3, -11) })
            {
                float x = d.x, y = d.y;
                var pts = new[]
                {
                    V(x - 5, y - 3), V(x - 4.5f, y - 5), V(x - 2, y - 6), V(x + 2, y - 6), V(x + 4.5f, y - 5), V(x + 5, y - 3),
                    V(x + 3.5f, y + 2), V(x, y + 7), V(x - 3.5f, y + 2),
                };
                P.Poly(pts, c, 0.9f);
                P.Ellipse(x - 1.5f, y - 2, 3, 3, Shade(c, 1.35f), 0, false);
                foreach (var sd in new[] { V(-2, 0), V(2, 1), V(0, 3), V(-1, -3), V(2, -3) })
                    P.Circle(x + sd.x, y + sd.y, 0.55f, C(255, 230, 120), 0, false);
                P.Leaf(V(x, y - 6), V(x - 4, y - 9), 2.6f, G2, 0.4f, false);
                P.Leaf(V(x, y - 6), V(x + 4, y - 9), 2.6f, G2, 0.4f, false);
            }
        }

        static void Kuerbis(Pen P, float f, Color32 color)
        {
            P.Leaf(V(-4, -10), V(-27, -28), 15, G1, bend: -3);
            P.Leaf(V(4, -10), V(26, -31), 15, G2, bend: 3);
            P.Curve(new[] { V(-20, -2), V(-26, -6), V(-27, -11), V(-24, -12) }, 0.9f, G3, 0.4f);
            var c = Mix(C(150, 180, 70), color, f);
            P.Ellipse(-9, -13, 21, 26, Shade(c, 0.9f));
            P.Ellipse(9, -13, 21, 26, Shade(c, 0.9f));
            P.Ellipse(0, -13, 20, 28, c);
            P.Poly(new[] { V(-2, -26), V(2, -26), V(5, -34), V(1, -35) }, C(115, 135, 60), 0.8f);
        }

        static void Melone(Pen P, float f, Color32 color)
        {
            P.Leaf(V(-6, -8), V(-29, -18), 13, G1, bend: -2);
            P.Leaf(V(6, -8), V(27, -22), 13, G2, bend: 2);
            P.Leaf(V(0, -10), V(-6, -33), 10, G3);
            P.Curve(new[] { V(18, -3), V(24, -2), V(26, -6), V(23, -8) }, 0.9f, G3, 0.4f);
            var light = Mix(C(175, 212, 122), C(150, 208, 112), f);
            var dark = Mix(C(110, 160, 80), C(36, 116, 48), f);
            float sc = 0.7f + 0.3f * f;
            float w = 46 * sc, h = 27 * sc;
            P.Ellipse(0, -h / 2, w, h, light, float.NaN, false);
            foreach (float sx in new[] { -0.62f, -0.28f, 0.06f, 0.4f })
            {
                float x0 = sx * w / 2 + w * 0.06f;
                float hh = (h / 2 - 1.5f) * Mathf.Sqrt(Mathf.Max(0f, 1 - (x0 / (w / 2)) * (x0 / (w / 2))));
                var pts = new List<Vector2>();
                for (int i = 0; i < 7; i++)
                {
                    float t = i / 6f;
                    pts.Add(P.P(x0 + (i % 2 == 1 ? 1.6f : -1.6f) * sc, -h / 2 - hh + 2 * hh * t));
                }
                P.s.Polyline(pts, false, P.D(2.4f * sc), dark);
            }
            P.Ellipse(-w * 0.2f, -h * 0.72f, w * 0.26f, h * 0.18f, Shade(light, 1.3f), 0, false);
        }

        static void Mondblume(Pen P, float f, Color32 color)
        {
            P.Curve(new[] { V(0, 0), V(-3, -16), V(2, -32), V(0, -42) }, 1.8f, C(70, 140, 110));
            P.Leaf(V(-1, -12), V(-18, -20), 8, C(80, 160, 130), bend: -2);
            P.Leaf(V(1, -22), V(17, -30), 8, C(96, 176, 140), bend: 2);
            if (f < 1)
            {
                var bud = Mix(C(96, 160, 130), color, f * 1.4f);
                P.Ellipse(0, -47, 9 + 3 * f, 14 + 2 * f, bud);
                P.Leaf(V(0, -42), V(-4, -50), 3.5f, C(90, 160, 120), 0.5f, false);
                P.Leaf(V(0, -42), V(4, -50), 3.5f, C(90, 160, 120), 0.5f, false);
                return;
            }
            const float cy = -45;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4;
                P.Leaf(V(0, cy), V(Mathf.Cos(a) * 16, cy + Mathf.Sin(a) * 16), 8, color, 0.9f, false);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4 + Mathf.PI / 8;
                P.Leaf(V(0, cy), V(Mathf.Cos(a) * 10, cy + Mathf.Sin(a) * 10), 5.5f, Shade(color, 1.3f), 0.6f, false);
            }
            P.Circle(0, cy, 4.5f, C(255, 246, 205));
        }

        /// <summary>Drachenfrucht: Kaktus mit drei Armen, große weiße Nachtblüte, dann pinke Früchte mit grünen Schuppen.</summary>
        static void Drachenfrucht(Pen P, float f, Color32 color)
        {
            Color32 cact = C(64, 146, 92), cactL = C(98, 180, 112);
            P.Curve(new[] { V(-1, 0), V(-2, -16), V(1, -34) }, 7.5f, cact);
            P.Curve(new[] { V(-1, -12), V(-12, -17), V(-17, -30) }, 6f, cactL);
            P.Curve(new[] { V(0, -19), V(12, -24), V(16, -38) }, 6f, cact);
            // Rippen und kleine Stacheln
            P.Line(-0.6f, -3, 0.4f, -32, 0.9f, Shade(cactL, 1.25f), 0);
            P.Line(-11, -18, -15.5f, -28, 0.7f, Shade(cactL, 1.3f), 0);
            P.Line(11, -25, 14.5f, -36, 0.7f, Shade(cactL, 1.25f), 0);
            foreach (var d in new[] { V(-4, -8), V(3, -15), V(-4, -24), V(3, -29), V(-14, -24), V(-9, -16), V(14, -31), V(9, -24) })
                P.Line(d.x, d.y, d.x + (d.x < 0 ? -1.6f : 1.6f), d.y - 1.2f, 0.45f, C(246, 236, 196), 0);
            var tips = new[] { (V(1, -38), 1f), (V(-17, -34), 0.82f), (V(16, -42), 0.88f) };
            if (f < 0.3f)
            {
                // große weiße Blüte (Königin der Nacht)
                var (p0, _) = tips[0];
                for (int i = 0; i < 8; i++)
                {
                    float a = -Mathf.PI / 2 + (i - 3.5f) * 0.36f;
                    P.Leaf(V(p0.x, p0.y + 2), V(p0.x + Mathf.Cos(a) * 15, p0.y + 2 + Mathf.Sin(a) * 13), 6, i % 2 == 0 ? C(255, 252, 240) : C(246, 238, 214), 0.8f, false);
                }
                P.Circle(p0.x, p0.y - 1, 3.2f, C(255, 226, 110));
                P.Ellipse(tips[1].Item1.x, tips[1].Item1.y, 5, 8, C(150, 200, 110));
                P.Ellipse(tips[2].Item1.x, tips[2].Item1.y, 5, 8, C(150, 200, 110));
                return;
            }
            var fruit = Mix(C(170, 206, 96), color, f);
            var scale = Mix(C(126, 196, 92), C(150, 214, 96), f);
            foreach (var (p, s0) in tips)
            {
                float s = s0 * (0.65f + 0.35f * f);
                float fx = p.x, fy = p.y - 4 * s;
                P.Ellipse(fx, fy, 13 * s, 17 * s, fruit);
                // Schuppen: kleine grüne Zungen mit Spitze nach außen
                foreach (var (ox, oy, dx, dy) in new[] { (-5f, 2f, -5f, -3f), (5f, 1f, 5f, -4f), (-3f, -5f, -4f, -5f), (3f, -6f, 4f, -6f), (0f, 6f, 0f, 3f) })
                    P.Leaf(V(fx + ox * s, fy + oy * s), V(fx + (ox + dx) * s, fy + (oy + dy) * s), 3.2f * s, scale, 0.5f, false);
                P.Leaf(V(fx, fy - 7 * s), V(fx + 1, fy - 12 * s), 3 * s, scale, 0.5f, false);
            }
        }

        /// <summary>Sternorchidee: breite Blätter, ein gebogener Blütenstiel mit Orchideenblüten und goldenem Sternherz.</summary>
        static void Sternorchidee(Pen P, float f, Color32 color)
        {
            P.Leaf(V(-2, -2), V(-25, -9), 11, G1, bend: -3);
            P.Leaf(V(2, -2), V(25, -11), 11, G2, bend: 3);
            P.Leaf(V(0, -3), V(-9, -21), 9, G3, bend: -2);
            var stemC = C(96, 150, 76);
            P.Curve(new[] { V(3, -4), V(6, -22), V(2, -38), V(-8, -50), V(-15, -52) }, 1.6f, stemC);
            P.Curve(new[] { V(3, -30), V(12, -40), V(18, -44) }, 1.2f, stemC);
            var spots = new[] { (V(5, -26), 0.95f), (V(-3, -42), 1.05f), (V(16, -45), 0.85f), (V(-14, -52), 0.75f) };
            if (f < 0.5f)
            {
                var bud = Mix(C(130, 186, 100), color, f * 1.6f);
                foreach (var (p, s) in spots) P.Ellipse(p.x, p.y, 6 * s, 8 * s, bud);
                return;
            }
            var gold = C(255, 214, 80);
            float grow = Mathf.InverseLerp(0.5f, 1f, f);
            foreach (var (p, s0) in spots)
            {
                float s = s0 * (0.85f + 0.45f * grow);
                float x = p.x, y = p.y;
                var light = Mix(color, C(255, 244, 252), 0.55f);
                // drei schmale Kelchblätter
                foreach (float deg in new float[] { -90, 150, 30 })
                {
                    float a = Rad(deg);
                    P.Leaf(V(x, y), V(x + Mathf.Cos(a) * 10 * s, y + Mathf.Sin(a) * 10 * s), 5 * s, light, 0.7f, false);
                }
                // zwei breite Blütenblätter
                foreach (float deg in new float[] { -160, -20 })
                {
                    float a = Rad(deg);
                    P.Leaf(V(x, y), V(x + Mathf.Cos(a) * 10 * s, y + Mathf.Sin(a) * 10 * s), 9 * s, color, 0.7f, false);
                }
                // Lippe und goldenes Sternherz
                P.Ellipse(x, y + 4 * s, 7.5f * s, 6.5f * s, C(196, 40, 140), 0.6f);
                P.Line(x - 1.6f * s, y + 3 * s, x - 1.6f * s, y + 6 * s, 0.5f, C(255, 220, 240), 0);
                P.Line(x + 1.6f * s, y + 3 * s, x + 1.6f * s, y + 6 * s, 0.5f, C(255, 220, 240), 0);
                P.Poly(StarPts(x, y, 3.2f * s, 1.3f * s), gold, 0.4f);
            }
        }

        /// <summary>Sonnenblume: hoher Stängel, große gelbe Blüte mit brauner Kernscheibe.</summary>
        static void Sonnenblume(Pen P, float f, Color32 color)
        {
            P.Curve(new[] { V(0, 0), V(-2, -20), V(1, -38), V(0, -50) }, 2.4f, C(84, 150, 60));
            P.Leaf(V(-1, -14), V(-20, -22), 10, G1, bend: -3);
            P.Leaf(V(1, -26), V(20, -34), 10, G2, bend: 3);
            P.Leaf(V(0, -38), V(-14, -44), 7, G3, bend: -2);
            const float cx = 1, cy = -54;
            if (f < 0.5f)
            {
                P.Circle(cx, cy, 6 + 4 * f, C(120, 170, 80));
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3;
                    P.Leaf(V(cx, cy), V(cx + Mathf.Cos(a) * 9, cy + Mathf.Sin(a) * 9), 4, C(110, 168, 72), 0.5f, false);
                }
                return;
            }
            var petal = Mix(C(220, 210, 90), color, f);
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2 / 14;
                P.Leaf(V(cx, cy), V(cx + Mathf.Cos(a) * 17, cy + Mathf.Sin(a) * 17), 6.5f, i % 2 == 0 ? petal : Shade(petal, 0.9f), 0.7f, false);
            }
            P.Circle(cx, cy, 8.5f, C(110, 70, 36));
            for (int i = 0; i < 10; i++)
            {
                float a = i * 2.4f, r = 2 + (i % 4) * 1.5f;
                P.Circle(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r, 0.9f, C(70, 44, 22), 0, false);
            }
        }

        /// <summary>Blaubeere: runder Busch mit Trauben kleiner blauer Beeren.</summary>
        static void Blaubeere(Pen P, float f, Color32 color)
        {
            P.Line(0, 0, -6, -18, 2, C(110, 80, 56));
            P.Line(0, 0, 7, -20, 2, C(110, 80, 56));
            foreach (var (x, y, r, c) in new[] { (-14f, -16f, 11f, G1), (13f, -18f, 11f, G1), (0f, -26f, 13f, G2), (-8f, -32f, 9f, G3), (9f, -33f, 9f, G2) })
                P.Circle(x, y, r, c);
            foreach (var d in new[] { V(-16, -24), V(14, -28), V(-3, -38), V(5, -18) })
                P.Leaf(d, V(d.x + 6, d.y - 6), 4, G3, 0.5f, false);
            var berry = Mix(C(150, 190, 110), color, f);
            float s = 0.7f + 0.3f * f;
            foreach (var cl in new[] { V(-11, -14), V(10, -16), V(1, -26), V(-6, -30), V(12, -30) })
                foreach (var o in new[] { V(0, 0), V(3.6f, 1.5f), V(-3.4f, 1.8f), V(0.3f, 3.8f) })
                {
                    float bx = cl.x + o.x * s, by = cl.y + o.y * s;
                    P.Circle(bx, by, 2.6f * s, berry, 0.6f);
                    P.Circle(bx - 0.8f * s, by - 0.9f * s, 0.7f * s, Shade(berry, 1.6f), 0, false);
                }
        }

        /// <summary>Lavendel: viele schlanke Stiele mit violetten Blütenähren.</summary>
        static void Lavendel(Pen P, float f, Color32 color)
        {
            var stem = C(110, 150, 96);
            foreach (float a in new float[] { -26, -14, -4, 6, 16, 28 })
            {
                float r = Rad(a);
                P.Leaf(V(0, -2), V(Mathf.Sin(r) * 18, -2 - Mathf.Cos(r) * 10), 3, C(130, 170, 120), 0.4f, false);
            }
            var bloom = Mix(C(150, 180, 130), color, f);
            foreach (float a in new float[] { -22, -11, 0, 11, 22 })
            {
                float r = Rad(a), L = 46 - Mathf.Abs(a) * 0.5f;
                var top = V(Mathf.Sin(r) * L * 0.55f, -Mathf.Cos(r) * L);
                P.Line(V(0, -2), top, 1.0f, stem, 0.5f);
                for (int k = 0; k < 6; k++)
                {
                    float tt = 0.62f + k * 0.07f;
                    float x = top.x * tt, y = -2 + (top.y + 2) * tt;
                    P.Circle(x - 1.4f, y, 2.1f, Shade(bloom, k % 2 == 0 ? 1f : 0.85f), 0.4f, false);
                    P.Circle(x + 1.4f, y - 1, 2.1f, Shade(bloom, k % 2 == 0 ? 0.9f : 1.05f), 0.4f, false);
                }
            }
        }

        /// <summary>Leuchtpilz: drei Pilze mit türkisen, gepunkteten Hüten.</summary>
        static void Leuchtpilz(Pen P, float f, Color32 color)
        {
            P.Ellipse(0, -1, 34, 7, C(70, 110, 60), 0.6f, false);
            var cap = Mix(C(160, 190, 170), color, f);
            foreach (var (x, h, w) in new[] { (-11f, 18f, 18f), (10f, 14f, 15f), (0f, 30f, 24f) })
            {
                float s = 0.7f + 0.3f * f;
                P.Poly(new[] { V(x - 3 * s, 0), V(x + 3 * s, 0), V(x + 2.4f * s, -h * s), V(x - 2.4f * s, -h * s) }, C(236, 226, 200), 0.6f);
                P.Ellipse(x, -h * s, w * s, w * 0.55f * s, cap);
                P.Ellipse(x, -h * s + w * 0.1f * s, w * 0.8f * s, w * 0.18f * s, Shade(cap, 0.7f), 0, false);
                foreach (var d in new[] { V(-0.25f, -0.12f), V(0.2f, -0.18f), V(0.02f, -0.3f) })
                    P.Circle(x + d.x * w * s, -h * s + d.y * w * s, 1.4f * s, C(240, 255, 250), 0, false);
            }
        }

        /// <summary>Ananas: stachelige Blattrosette, Frucht mit Rautenmuster und Krone.</summary>
        static void Ananas(Pen P, float f, Color32 color)
        {
            foreach (float a in new float[] { -70, -45, -20, 20, 45, 70 })
            {
                float r = Rad(a);
                P.Leaf(V(0, -4), V(Mathf.Sin(r) * 27, -4 - Mathf.Cos(r) * 16), 5, a < 0 ? G1 : G2, 0.6f, false);
            }
            var fruit = Mix(C(140, 180, 80), color, f);
            float s = 0.65f + 0.35f * f;
            float cy = -14 - 10 * s;
            P.Ellipse(0, cy, 20 * s, 28 * s, fruit);
            for (int i = -2; i <= 2; i++)
            {
                P.Line(-10 * s + i * 4 * s, cy - 12 * s, 6 * s + i * 4 * s, cy + 12 * s, 0.6f, Shade(fruit, 0.7f), 0);
                P.Line(10 * s + i * 4 * s, cy - 12 * s, -6 * s + i * 4 * s, cy + 12 * s, 0.6f, Shade(fruit, 0.7f), 0);
            }
            foreach (float a in new float[] { -40, -18, 0, 18, 40 })
            {
                float r = Rad(a);
                P.Leaf(V(0, cy - 13 * s), V(Mathf.Sin(r) * 10, cy - 13 * s - Mathf.Cos(r) * 14), 3.6f, G3, 0.5f, false);
            }
        }

        /// <summary>Weintraube: Rebe an einem Pfahl, große Blätter und eine Traube.</summary>
        static void Weintraube(Pen P, float f, Color32 color)
        {
            P.Line(-14, 2, -14, -52, 2.4f, C(150, 108, 66));
            P.Curve(new[] { V(-12, 0), V(-6, -18), V(-13, -34), V(-4, -46), V(10, -48) }, 2, C(120, 86, 56));
            P.Leaf(V(-8, -24), V(-26, -30), 12, G1, bend: -3);
            P.Leaf(V(-6, -42), V(12, -56), 12, G2, bend: 3);
            P.Leaf(V(-10, -12), V(4, -14), 9, G3, bend: 2);
            var grape = Mix(C(160, 200, 110), color, f);
            float s = 0.7f + 0.3f * f;
            const float gx = 6, gy = -38;
            P.Line(gx, gy - 6, gx, gy - 10, 1, C(120, 86, 56), 0);
            int[] rows = { 4, 3, 3, 2, 1 };
            for (int rr = 0; rr < rows.Length; rr++)
                for (int k = 0; k < rows[rr]; k++)
                {
                    float x = gx + (k - (rows[rr] - 1) / 2f) * 5.2f * s, y = gy + rr * 4.6f * s;
                    P.Circle(x, y, 2.9f * s, rr % 2 == 0 ? grape : Shade(grape, 0.88f), 0.6f);
                    P.Circle(x - 0.9f * s, y - 1 * s, 0.8f * s, Shade(grape, 1.6f), 0, false);
                }
        }

        /// <summary>Kristallrose: dorniger Stiel, Blüte aus hellblauen, glänzenden Kristallblättern.</summary>
        static void Kristallrose(Pen P, float f, Color32 color)
        {
            P.Curve(new[] { V(0, 0), V(2, -16), V(-1, -32), V(0, -40) }, 1.8f, C(70, 130, 90));
            foreach (var d in new[] { V(1, -10), V(-1, -22), V(1, -30) })
                P.Line(d.x, d.y, d.x + (d.y % 2 == 0 ? 2.5f : -2.5f), d.y - 1.5f, 0.6f, C(60, 100, 70), 0);
            P.Leaf(V(1, -14), V(16, -20), 8, G2, bend: 2);
            P.Leaf(V(-1, -24), V(-15, -30), 8, G1, bend: -2);
            const float cx = 0, cy = -46;
            if (f < 0.5f)
            {
                P.Ellipse(cx, cy, 9 + 6 * f, 13 + 4 * f, Mix(C(110, 170, 130), color, f * 1.6f));
                return;
            }
            float s = 0.8f + 0.4f * Mathf.InverseLerp(0.5f, 1, f);
            var dark = Shade(color, 0.72f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3 + 0.3f;
                P.Poly(new[] { V(cx, cy), V(cx + Mathf.Cos(a - 0.35f) * 13 * s, cy + Mathf.Sin(a - 0.35f) * 11 * s),
                               V(cx + Mathf.Cos(a) * 16 * s, cy + Mathf.Sin(a) * 13 * s), V(cx + Mathf.Cos(a + 0.35f) * 13 * s, cy + Mathf.Sin(a + 0.35f) * 11 * s) },
                       i % 2 == 0 ? dark : Shade(color, 0.86f), 0.7f);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2 / 5 - Mathf.PI / 2;
                P.Poly(new[] { V(cx, cy), V(cx + Mathf.Cos(a - 0.4f) * 8 * s, cy + Mathf.Sin(a - 0.4f) * 7 * s),
                               V(cx + Mathf.Cos(a) * 11 * s, cy + Mathf.Sin(a) * 9 * s), V(cx + Mathf.Cos(a + 0.4f) * 8 * s, cy + Mathf.Sin(a + 0.4f) * 7 * s) },
                       i % 2 == 0 ? color : Shade(color, 1.15f), 0.5f);
            }
            P.Poly(StarPts(cx, cy, 5 * s, 2 * s, 4), C(245, 252, 255), 0.3f);
            P.Circle(cx - 5 * s, cy - 6 * s, 1.2f * s, WHITE_C, 0, false);
            P.Circle(cx + 6 * s, cy - 2 * s, 0.9f * s, WHITE_C, 0, false);
        }

        static readonly Color32 WHITE_C = C(255, 255, 255);

        /// <summary>Goldlotus: Seerosenblätter und eine goldene Lotusblüte.</summary>
        static void Goldlotus(Pen P, float f, Color32 color)
        {
            P.Ellipse(-10, -4, 30, 10, C(70, 150, 80));
            P.Ellipse(12, -3, 26, 9, C(86, 168, 90));
            P.Line(-10, -4, -2, -6, 0.8f, C(50, 110, 60), 0);
            P.Curve(new[] { V(0, -4), V(2, -14), V(0, -22) }, 1.8f, C(90, 150, 80));
            const float cx = 0, cy = -30;
            if (f < 0.5f)
            {
                var bud = Mix(C(140, 190, 110), color, f * 1.6f);
                P.Leaf(V(cx, cy + 6), V(cx, cy - 10 - 6 * f), 10 + 4 * f, bud, 0.8f, false);
                return;
            }
            float s = 0.8f + 0.4f * Mathf.InverseLerp(0.5f, 1, f);
            var outer = Shade(color, 0.92f);
            var inner = Mix(color, C(255, 236, 170), 0.4f);
            foreach (float a in new float[] { -80, -50, 50, 80 })
            {
                float r = Rad(a);
                P.Leaf(V(cx, cy + 4), V(cx + Mathf.Sin(r) * 18 * s, cy + 4 - Mathf.Cos(r) * 12 * s), 8 * s, outer, 0.7f, false);
            }
            foreach (float a in new float[] { -30, 0, 30 })
            {
                float r = Rad(a);
                P.Leaf(V(cx, cy + 4), V(cx + Mathf.Sin(r) * 12 * s, cy + 4 - Mathf.Cos(r) * 19 * s), 9 * s, inner, 0.7f, false);
            }
            P.Ellipse(cx, cy + 1, 8 * s, 4 * s, C(255, 220, 90));
            foreach (float dx in new float[] { -2.5f, 0, 2.5f })
                P.Circle(cx + dx * s, cy, 0.9f * s, C(200, 140, 40), 0, false);
        }

        // ================================================================ Glücksstern (Spielziel)
        public static Texture2D luckyStar;

        static Texture2D BuildLuckyStar()
        {
            const int n = 192;
            var cv = new Canvas(n * SS, n * SS);
            var P = new Pen(cv, SS, 0, 0, n / 100f, 1.6f);
            var gold = C(255, 204, 58);
            P.Poly(StarPts(50, 52, 44, 19), C(222, 150, 30));
            P.Poly(StarPts(50, 50, 44, 19), gold);
            // Facetten: jede Zacke halb hell, halb dunkel – wirkt wie geschliffen
            var pts = StarPts(50, 50, 44, 19);
            for (int i = 0; i < pts.Count; i += 2)
            {
                var tip = pts[i];
                var l = pts[(i + pts.Count - 1) % pts.Count];
                var r = pts[(i + 1) % pts.Count];
                P.Poly(new[] { V(50, 50), l, tip }, C(255, 232, 128), 0);
                P.Poly(new[] { V(50, 50), tip, r }, C(240, 176, 40), 0);
            }
            P.Poly(StarPts(50, 50, 15, 7), C(255, 246, 200), 0);
            P.Circle(36, 34, 3.4f, C(255, 255, 240), 0, false);
            P.Circle(42, 29, 1.6f, C(255, 255, 240), 0, false);
            return cv.ToTexture(n, n);
        }

        static readonly Dictionary<int, (float f, float sc)> STAGE_PARAMS = new Dictionary<int, (float, float)>
        {
            { 2, (0f, 0.62f) }, { 3, (0.5f, 0.82f) }, { 4, (1f, 1f) },
        };

        static Texture2D BuildPlant(int kind, int stage)
        {
            var pl = PLANTS[kind];
            var cv = new Canvas(TILE * SS * Q, SPRITE_H * SS * Q);
            float baseSc = TILE / 76f;
            var P = new Pen(cv, SS * Q, TILE / 2f, SPRITE_H - 12, baseSc) { shade3d = true };
            if (stage == 0)
            {
                P.Ellipse(0, -3, 22, 9, C(112, 76, 46), float.NaN, false);
                P.Ellipse(0, -6, 5, 4, C(228, 204, 146));
            }
            else if (stage == 1)
            {
                P.Ellipse(0, -2, 16, 6, C(112, 76, 46), float.NaN, false);
                var stem = pl.id == "mondblume" ? C(80, 160, 110) : G2;
                P.Line(0, -2, 0, -13, 1.6f, stem);
                P.Leaf(V(0, -12), V(-10, -17), 6, G3, vein: false);
                P.Leaf(V(0, -12), V(10, -18), 6, G2, vein: false);
            }
            else
            {
                var (f, sc) = STAGE_PARAMS[stage];
                P.sc = baseSc * sc;
                switch (pl.id)
                {
                    case "weizen": Weizen(P, f, pl.color); break;
                    case "mais": Mais(P, f, pl.color); break;
                    case "karotte": Karotte(P, f, pl.color); break;
                    case "salat": Salat(P, f, pl.color); break;
                    case "kartoffel": Kartoffel(P, f, pl.color); break;
                    case "tomate": Tomate(P, f, pl.color); break;
                    case "erdbeere": Erdbeere(P, f, pl.color); break;
                    case "kuerbis": Kuerbis(P, f, pl.color); break;
                    case "melone": Melone(P, f, pl.color); break;
                    case "drachenfrucht": Drachenfrucht(P, f, pl.color); break;
                    case "sternorchidee": Sternorchidee(P, f, pl.color); break;
                    case "sonnenblume": Sonnenblume(P, f, pl.color); break;
                    case "blaubeere": Blaubeere(P, f, pl.color); break;
                    case "lavendel": Lavendel(P, f, pl.color); break;
                    case "leuchtpilz": Leuchtpilz(P, f, pl.color); break;
                    case "ananas": Ananas(P, f, pl.color); break;
                    case "weintraube": Weintraube(P, f, pl.color); break;
                    case "kristallrose": Kristallrose(P, f, pl.color); break;
                    case "goldlotus": Goldlotus(P, f, pl.color); break;
                    default: Mondblume(P, f, pl.color); break;
                }
            }
            if (stage >= 1) cv.LightPass((SPRITE_H - 12) * SS * Q, Mathf.CeilToInt(SS * Q * 1.6f));
            int w = TILE * Q, h = SPRITE_H * Q;
            var data = cv.Downsample(w, h);
            var px = new Color32[w, h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[x, y] = data[y * w + x];
            plantPx[kind * 5 + stage] = px;
            var tex = NewTex(w, h, true);
            tex.SetPixels32(data);
            tex.Apply(true, true);
            return tex;
        }

        static Texture2D BuildDead(bool isBurnt)
        {
            var cv = new Canvas(TILE * SS * Q, SPRITE_H * SS * Q);
            var P = new Pen(cv, SS * Q, TILE / 2f, SPRITE_H - 12, TILE / 76f);
            var col = isBurnt ? C(58, 46, 40) : C(156, 124, 72);
            var leafc = isBurnt ? C(45, 38, 34) : C(176, 140, 80);
            foreach (var (bx, tip) in new[] { (-8f, V(-14, -22)), (0f, V(3, -30)), (8f, V(13, -19)) })
            {
                P.Line(V(bx, 0), tip, 1.8f, col);
                P.Leaf(tip, V(tip.x + 7, tip.y + 9), 4.5f, leafc, vein: false);
                P.Leaf(V((bx + tip.x) / 2, tip.y / 2), V((bx + tip.x) / 2 - 7, tip.y / 2 + 7), 4, leafc, vein: false);
            }
            if (isBurnt)
                foreach (var d in new[] { V(-6, -2), V(5, -4), V(0, -1) })
                    P.Circle(d.x, d.y, 1.3f, C(255, 140, 40), 0.3f, false);
            return cv.ToTexture(TILE * Q, SPRITE_H * Q);
        }

        /// <summary>Pflanzen-Sprite, bei "Golden" oder "Gefroren" eingefärbt (Farben multiplizieren, dann aufhellen).</summary>
        public static Texture2D Tinted(int kind, int stage, string mode)
        {
            if (mode == null) return plant[kind, stage];
            var key = (kind, stage, mode);
            if (tintCache.TryGetValue(key, out var t)) return t;
            Color32 mult, add;
            if (mode == "Golden") { mult = C(255, 214, 90); add = C(70, 50, 0); }
            else { mult = C(180, 222, 255); add = C(50, 64, 84); }
            var src = plantPx[kind * 5 + stage];
            int w = src.GetLength(0), h = src.GetLength(1);
            var data = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = src[x, y];
                    data[y * w + x] = new Color32(
                        (byte)Mathf.Min(255, c.r * mult.r / 255 + add.r),
                        (byte)Mathf.Min(255, c.g * mult.g / 255 + add.g),
                        (byte)Mathf.Min(255, c.b * mult.b / 255 + add.b), c.a);
                }
            t = NewTex(w, h, true);
            t.SetPixels32(data);
            t.Apply(true, true);
            tintCache[key] = t;
            return t;
        }

        // ================================================================ Windmühle
        /// <summary>Windmühle in Teilen: [0] Turm, [1] ein Flügel (nach rechts zeigend, Nabe in der Bildmitte).
        /// Die Flügel werden beim Zeichnen gedreht. px = Größe in Bildschirmpixeln.</summary>
        public static Texture2D[] Windmill(int px, bool golden)
        {
            px = Mathf.Clamp(px, 16, 1024);
            var key = (px, golden);
            if (millCache.TryGetValue(key, out var parts)) return parts;
            const int ss = 2;
            var body = golden ? C(246, 206, 92) : C(226, 216, 196);
            var roof = golden ? C(206, 128, 44) : C(172, 72, 56);
            var sailc = golden ? C(255, 238, 160) : C(250, 242, 220);
            var wood = C(150, 105, 60);
            // Turm
            var cv = new Canvas(px * ss, px * ss);
            var P = new Pen(cv, ss, 0, 0, px / 100f, 1.3f);
            P.Ellipse(50, 95, 74, 10, C(96, 156, 72), float.NaN, false);
            P.Poly(new[] { V(36, 96), V(64, 96), V(58, 52), V(42, 52) }, body);
            foreach (float y in new float[] { 62, 72, 82 })
            {
                float hw = 8 + (y - 52) / 44 * 6;
                P.Line(50 - hw + 1.5f, y, 50 + hw - 1.5f, y, 0.6f, Shade(body, 0.8f), 0);
            }
            P.Poly(new[] { V(45, 96), V(55, 96), V(55, 86), V(50, 82), V(45, 86) }, C(124, 82, 46));
            P.Circle(50, 68, 3.6f, C(120, 176, 226));
            P.Poly(new[] { V(38, 54), V(62, 54), V(50, 37) }, roof);
            var tower = cv.ToTexture(px, px);
            // ein Flügel mit Nabe, Nabe in der Mitte
            var cv2 = new Canvas(px * ss, px * ss);
            var B = new Pen(cv2, ss, 0, 0, px / 100f, 1.3f);
            var hub = V(50, 50);
            Vector2 At(float r, float o) => V(hub.x + r, hub.y + o);
            B.Poly(new[] { At(8, 1.2f), At(42, 1.2f), At(42, 9.5f), At(13, 9.5f) }, sailc, 0.9f);
            for (int k = 1; k < 4; k++)
            {
                float r = 12 + k * 8;
                B.Line(At(r, 1.2f), At(r, 9.5f), 0.5f, Shade(sailc, 0.72f), 0);
            }
            B.Line(hub, At(44, 0), 1.5f, wood, 0.7f);
            B.Circle(hub.x, hub.y, 3.6f, C(126, 92, 52));
            var blade = cv2.ToTexture(px, px);
            parts = new[] { tower, blade };
            if (millCache.Count > 40)
            {
                foreach (var p in millCache.Values) { UnityEngine.Object.Destroy(p[0]); UnityEngine.Object.Destroy(p[1]); }
                millCache.Clear();
            }
            millCache[key] = parts;
            return parts;
        }

        // ================================================================ Icons
        /// <summary>Kleines Symbol in der gewünschten Pixelgröße (wird zwischengespeichert).</summary>
        public static Texture2D Icon(string name, int size)
        {
            size = Mathf.Clamp(size, 4, 512);
            var key = (name, size);
            if (iconCache.TryGetValue(key, out var t)) return t;
            if (iconCache.Count > 1500)
            {
                foreach (var x in iconCache.Values) UnityEngine.Object.Destroy(x);
                iconCache.Clear();
            }
            t = BuildIcon(name, size);
            iconCache[key] = t;
            return t;
        }

        static Texture2D BuildIcon(string name, int size)
        {
            if (name == "pump") return BuildPumpPx(0f, size, size);
            var big = new Canvas(size * SS, size * SS);
            var P = new Pen(big, SS, 0, 0, size / 32f, 1.1f);
            var gold = C(250, 196, 46);
            switch (name)
            {
                case "coin":
                    P.Circle(16, 16, 13, gold);
                    P.Circle(16, 16, 9.5f, C(238, 170, 30), 0.8f, false);
                    P.Poly(StarPts(16, 16.5f, 6.2f, 2.7f), C(255, 228, 120), 0.6f);
                    break;
                case "coins":
                    foreach (var d in new[] { V(11, 22), V(21, 22), V(16, 13) })
                    {
                        P.Ellipse(d.x, d.y, 15, 15, gold);
                        P.Ellipse(d.x, d.y, 9, 9, C(238, 170, 30), 0.6f, false);
                    }
                    break;
                case "star":
                    P.Poly(StarPts(16, 17, 15, 6.6f), C(255, 204, 52), 1.3f);
                    P.Poly(StarPts(15, 15, 6, 2.6f), C(255, 236, 150), 0);
                    break;
                case "sun":
                case "heat":
                case "sunny":
                {
                    var ray = name == "heat" ? C(255, 120, 50) : C(255, 190, 60);
                    var core = name == "heat" ? C(255, 160, 70) : C(255, 216, 80);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4;
                        P.Poly(new[]
                        {
                            V(16 + Mathf.Cos(a - 0.24f) * 10, 16 + Mathf.Sin(a - 0.24f) * 10),
                            V(16 + Mathf.Cos(a) * 15.5f, 16 + Mathf.Sin(a) * 15.5f),
                            V(16 + Mathf.Cos(a + 0.24f) * 10, 16 + Mathf.Sin(a + 0.24f) * 10),
                        }, ray, 0.8f);
                    }
                    P.Circle(16, 16, 9, core);
                    break;
                }
                case "moon":
                {
                    P.Circle(16, 16, 12, C(236, 236, 252));
                    var c = P.P(22.5f, 11);
                    big.FillCircle(c.x, c.y, P.D(10), new Color32(0, 0, 0, 0));
                    P.Circle(10, 19, 1.8f, C(205, 205, 228), 0, false);
                    P.Circle(14, 25, 1.3f, C(205, 205, 228), 0, false);
                    break;
                }
                case "drop":
                {
                    var pts = new List<Vector2> { V(16, 3) };
                    for (int a = -30; a <= 210; a += 15)
                        pts.Add(V(16 + 9 * Mathf.Cos(Rad(a)), 20 + 9 * Mathf.Sin(Rad(a))));
                    P.Poly(pts, C(90, 166, 250));
                    P.Ellipse(12.5f, 19, 3, 6, C(190, 225, 255), 0, false);
                    break;
                }
                case "seedbag":
                    P.Poly(new[] { V(8, 12), V(24, 12), V(27, 28), V(5, 28) }, C(206, 166, 106));
                    P.Poly(new[] { V(10, 12), V(22, 12), V(19, 7), V(13, 7) }, C(186, 146, 90));
                    P.Line(11, 12, 21, 12, 1.2f, C(125, 84, 44));
                    foreach (var d in new[] { V(12, 19), V(19, 21), V(15, 24) })
                        P.Ellipse(d.x, d.y, 3.4f, 2.4f, C(120, 80, 40), 0, false);
                    P.Leaf(V(16, 7), V(22, 1), 4.5f, G3, vein: false);
                    break;
                case "sowbag":
                    P.Poly(new[] { V(9, 13), V(23, 13), V(26.5f, 20.5f), V(25, 28.5f), V(7, 28.5f), V(5.5f, 20.5f) }, C(206, 166, 106));
                    P.Ellipse(16, 12.5f, 16.5f, 6, C(226, 190, 128), float.NaN, false);
                    P.Ellipse(16, 12.8f, 12.5f, 3.6f, C(104, 72, 38), 0, false);
                    foreach (var d in new[] { V(12.6f, 12.4f), V(15.6f, 11.9f), V(18.8f, 12.5f), V(14.2f, 13.4f), V(17.4f, 13.5f) })
                        P.Ellipse(d.x, d.y, 2.8f, 1.9f, C(244, 216, 150), 0.35f, false);
                    foreach (var d in new[] { V(11.5f, 21), V(19.5f, 22.5f), V(15, 25.5f) })
                        P.Ellipse(d.x, d.y, 3.4f, 2.4f, C(160, 118, 68), 0, false);
                    break;
                case "can":
                {
                    Color32 body = C(74, 144, 222), dark = C(52, 108, 182), light = C(168, 214, 255);
                    var handle = new List<Vector2>();
                    for (int a = 180; a <= 360; a += 15)
                        handle.Add(V(14.5f + Mathf.Cos(Rad(a)) * 6, 14 + Mathf.Sin(Rad(a)) * 8.6f));
                    P.Curve(handle, 1.9f, dark);
                    P.Poly(new[] { V(21.5f, 25.5f), V(21.5f, 20.5f), V(27.2f, 11.6f), V(29.4f, 13.2f) }, body, 0.9f);
                    P.Line(22.6f, 21.6f, 27.3f, 13.6f, 0.6f, light, 0);
                    P.Poly(new[] { V(7, 14), V(22, 14), V(23.6f, 26.4f), V(22.4f, 28.6f), V(6.6f, 28.6f), V(5.4f, 26.4f) }, body);
                    P.Poly(new[] { V(6.6f, 17.2f), V(22.4f, 17.2f), V(22.6f, 19), V(6.4f, 19) }, dark, 0);
                    P.Poly(new[] { V(5.8f, 24.6f), V(23.2f, 24.6f), V(23.4f, 26.3f), V(5.6f, 26.3f) }, dark, 0);
                    P.Line(8.6f, 19.8f, 8.2f, 23.8f, 1.0f, light, 0);
                    P.Line(8.8f, 15, 8.7f, 16.4f, 1.0f, light, 0);
                    P.Circle(15, 22.2f, 1.9f, C(210, 236, 255), 0, false);
                    P.Poly(new[] { V(13.3f, 21.6f), V(15, 19), V(16.7f, 21.6f) }, C(210, 236, 255), 0);
                    P.Ellipse(14.5f, 14, 16.4f, 3.6f, C(106, 172, 236), float.NaN, false);
                    P.Ellipse(14.5f, 14, 12, 1.8f, C(34, 70, 120), 0, false);
                    P.Ellipse(29.5f, 10, 5.4f, 6.6f, dark);
                    P.Ellipse(30, 10, 3.2f, 4.6f, C(120, 186, 246), 0.5f, false);
                    foreach (var d in new[] { V(29.4f, 9), V(30.6f, 9.4f), V(29.6f, 10.8f), V(30.6f, 11.2f), V(30, 10) })
                        P.Circle(d.x, d.y, 0.38f, C(30, 64, 112), 0, false);
                    P.Circle(30.4f, 16.2f, 1.3f, C(160, 214, 255), 0.5f, false);
                    P.Circle(28.6f, 19.6f, 1.0f, C(160, 214, 255), 0.5f, false);
                    break;
                }
                case "fert":
                    P.Poly(new[] { V(7, 9), V(25, 9), V(27, 29), V(5, 29) }, C(92, 172, 82));
                    P.Poly(new[] { V(7, 9), V(25, 9), V(24, 5), V(8, 5) }, C(70, 142, 66));
                    P.Leaf(V(11, 25), V(21, 14), 8, C(232, 255, 214), 0.6f);
                    break;
                case "sickle":
                {
                    void Blade(float rOff, float tScale, List<Vector2> outp, List<Vector2> inn)
                    {
                        const float a0 = 145, a1 = 345;
                        const int n = 28;
                        for (int i = 0; i <= n; i++)
                        {
                            float s = i / (float)n;
                            float a = Rad(a0 + (a1 - a0) * s);
                            float th = 3.8f * Mathf.Pow(1 - s, 0.75f) * tScale + 0.05f;
                            float r = 11 - rOff;
                            outp.Add(V(19 + Mathf.Cos(a) * r, 15 + Mathf.Sin(a) * r));
                            inn.Add(V(19 + Mathf.Cos(a) * (r - th), 15 + Mathf.Sin(a) * (r - th)));
                        }
                    }
                    List<Vector2> Join(List<Vector2> a, List<Vector2> b)
                    {
                        var l = new List<Vector2>(a);
                        for (int i = b.Count - 1; i >= 0; i--) l.Add(b[i]);
                        return l;
                    }
                    var o1 = new List<Vector2>(); var i1 = new List<Vector2>();
                    Blade(0, 1, o1, i1);
                    P.Poly(Join(o1, i1), C(190, 198, 212), 0.9f);
                    var o2 = new List<Vector2>(); var i2 = new List<Vector2>();
                    Blade(0.25f, 0.42f, o2, i2);
                    P.Poly(Join(o2, i2), C(150, 158, 176), 0);
                    var e1o = new List<Vector2>(); var e1 = new List<Vector2>();
                    Blade(0, 1, e1o, e1);
                    var e2o = new List<Vector2>(); var e2 = new List<Vector2>();
                    Blade(0, 0.6f, e2o, e2);
                    P.Poly(Join(e1, e2), C(246, 249, 255), 0);
                    P.Line(15.5f, 5.6f, 17.5f, 4.9f, 0.7f, C(255, 255, 255), 0);
                    P.Line(7, 28, 11.4f, 21.5f, 3.6f, C(168, 110, 58));
                    P.Line(6.6f, 27.0f, 10.4f, 21.6f, 0.8f, C(214, 160, 100), 0);
                    P.Circle(7, 28, 1.75f, C(126, 80, 40), float.NaN, false);
                    Vector2 d = V(0.557f, -0.83f), nrm = V(0.83f, 0.557f);
                    float cx = 11.8f, cy = 20.9f;
                    var ferrule = new List<Vector2>();
                    foreach (var (sx, sy) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                        ferrule.Add(V(cx + d.x * sx * 1.3f + nrm.x * sy * 2.3f, cy + d.y * sx * 1.3f + nrm.y * sy * 2.3f));
                    P.Poly(ferrule, C(214, 170, 84), 0.8f);
                    P.Circle(cx, cy, 0.6f, C(255, 226, 150), 0, false);
                    break;
                }
                case "bulb":
                    for (int i = 0; i < 5; i++)
                    {
                        float a = Mathf.PI + i * Mathf.PI / 4;
                        P.Line(16 + Mathf.Cos(a) * 12, 13 + Mathf.Sin(a) * 12, 16 + Mathf.Cos(a) * 15, 13 + Mathf.Sin(a) * 15,
                               0.9f, C(255, 220, 90), 0.4f);
                    }
                    P.Circle(16, 13, 8.5f, C(255, 232, 112));
                    P.Poly(new[] { V(12, 19), V(20, 19), V(19, 27), V(13, 27) }, C(164, 164, 176));
                    P.Line(12.5f, 22, 19.5f, 22, 0.6f, C(110, 110, 120), 0);
                    P.Line(12.8f, 24.5f, 19.2f, 24.5f, 0.6f, C(110, 110, 120), 0);
                    break;
                case "field":
                    P.Poly(new[] { V(3, 16), V(16, 9), V(29, 16), V(16, 23) }, C(140, 96, 60));
                    for (int k = 0; k < 3; k++)
                        P.Line(7 + k * 4, 14 + k * 2.2f, 16 + k * 4, 9.3f + k * 2.2f, 0.6f, C(110, 72, 42), 0);
                    P.Circle(24, 24, 6.8f, C(100, 204, 96));
                    P.Line(24, 20.5f, 24, 27.5f, 1.4f, C(255, 255, 255), 0);
                    P.Line(20.5f, 24, 27.5f, 24, 1.4f, C(255, 255, 255), 0);
                    break;
                case "soil":
                    P.Poly(new[] { V(3, 18), V(16, 10), V(29, 18), V(16, 26) }, C(122, 82, 50));
                    P.Leaf(V(16, 17), V(10, 7), 5, G2);
                    P.Leaf(V(16, 17), V(22, 6), 5, G3);
                    break;
                case "lock":
                {
                    var pts = new List<Vector2> { V(10.5f, 15) };
                    for (int a = 180; a <= 360; a += 20) pts.Add(V(16 + 5.5f * Mathf.Cos(Rad(a)), 13 + 5.5f * Mathf.Sin(Rad(a))));
                    pts.Add(V(21.5f, 15));
                    P.Curve(pts, 2.2f, C(176, 176, 188));
                    P.Poly(new[] { V(8, 14), V(24, 14), V(24, 28), V(8, 28) }, C(232, 182, 62));
                    P.Circle(16, 20, 2, C(96, 62, 22), 0, false);
                    P.Line(16, 21, 16, 25, 1.2f, C(96, 62, 22), 0);
                    break;
                }
                case "cloud":
                case "rain":
                case "storm":
                case "calm":
                case "frost":
                {
                    if (name == "calm")
                    {
                        for (int i = 0; i < 8; i++)
                        {
                            float a = i * Mathf.PI / 4;
                            P.Line(21 + Mathf.Cos(a) * 8, 11 + Mathf.Sin(a) * 8, 21 + Mathf.Cos(a) * 11, 11 + Mathf.Sin(a) * 11,
                                   1, C(255, 190, 60), 0.4f);
                        }
                        P.Circle(21, 11, 6.5f, C(255, 216, 80));
                    }
                    var col = name == "storm" ? C(124, 126, 152) : name == "rain" ? C(214, 222, 236) : name == "frost" ? C(226, 236, 250) : C(250, 252, 255);
                    float oy = name == "rain" || name == "storm" || name == "frost" ? 4 : 0;
                    foreach (var (x, y, r) in new[] { (9f, 20f, 6f), (16f, 15f, 8f), (24f, 19f, 6f), (16f, 21f, 7f) })
                        P.Circle(x, y - oy, r, col, float.NaN, false);
                    P.Ellipse(16, 22 - oy, 26, 8, col, 0, false);
                    if (name == "rain")
                        foreach (float x in new float[] { 9, 16, 23 })
                            P.Line(x, 24, x - 2, 29, 1.2f, C(96, 170, 255), 0.4f);
                    if (name == "storm")
                        P.Poly(new[] { V(18, 17), V(12, 25), V(16, 25), V(13, 31), V(22, 22), V(17.5f, 22), V(21, 17) }, C(255, 222, 62), 0.8f);
                    if (name == "frost")
                        for (int k = 0; k < 3; k++)
                        {
                            float a = k * Mathf.PI / 3;
                            P.Line(24 - Mathf.Cos(a) * 5, 25 - Mathf.Sin(a) * 5, 24 + Mathf.Cos(a) * 5, 25 + Mathf.Sin(a) * 5,
                                   0.9f, C(160, 220, 255), 0.4f);
                        }
                    break;
                }
                case "snow":
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k * Mathf.PI / 3;
                        P.Line(16 - Mathf.Cos(a) * 13, 16 - Mathf.Sin(a) * 13, 16 + Mathf.Cos(a) * 13, 16 + Mathf.Sin(a) * 13,
                               1.6f, C(200, 236, 255), 0.8f);
                        foreach (int sgn in new[] { -1, 1 })
                        {
                            float bx = 16 + Mathf.Cos(a) * 8 * sgn, by = 16 + Mathf.Sin(a) * 8 * sgn;
                            foreach (float da in new[] { 0.7f, -0.7f })
                                P.Line(bx, by, bx + Mathf.Cos(a + da) * 4 * sgn, by + Mathf.Sin(a + da) * 4 * sgn, 1, C(200, 236, 255), 0.5f);
                        }
                    }
                    break;
                case "locust":
                    foreach (var (a, b) in new[] { (V(12, 19), V(8, 27)), (V(17, 20), V(15, 28)), (V(20, 18), V(26, 26)) })
                        P.Line(a, b, 0.9f, C(90, 120, 40), 0.4f);
                    P.Ellipse(15, 17, 19, 8, C(134, 174, 62));
                    P.Circle(25, 15, 4.2f, C(124, 164, 58));
                    P.Circle(26.5f, 14, 1.2f, C(20, 20, 20), 0, false);
                    P.Leaf(V(10, 14), V(23, 10), 6, C(190, 214, 130), vein: false);
                    P.Line(27, 12, 31, 6, 0.6f, C(90, 120, 40), 0.3f);
                    break;
                case "rainbow":
                {
                    var cols = new[] { C(240, 70, 70), C(250, 160, 60), C(250, 230, 80), C(90, 200, 90), C(80, 150, 240), C(150, 100, 220) };
                    var cc = P.P(16, 24);
                    for (int i = 0; i < cols.Length; i++)
                    {
                        float r = 14 - i * 1.8f;
                        big.Arc(cc.x, cc.y, P.D(r), P.D(1.9f), 0, Mathf.PI, cols[i]);
                    }
                    P.Circle(4, 24, 3.4f, C(250, 252, 255), float.NaN, false);
                    P.Circle(28, 24, 3.4f, C(250, 252, 255), float.NaN, false);
                    break;
                }
                case "trophy":
                    P.Curve(new[] { V(9, 9), V(4, 9), V(5, 15), V(11, 17) }, 1.4f, C(230, 170, 40));
                    P.Curve(new[] { V(23, 9), V(28, 9), V(27, 15), V(21, 17) }, 1.4f, C(230, 170, 40));
                    P.Poly(new[] { V(14, 18), V(18, 18), V(18, 23), V(14, 23) }, C(230, 170, 40));
                    P.Poly(new[] { V(8, 6), V(24, 6), V(22, 16), V(16, 20), V(10, 16) }, C(252, 204, 56));
                    P.Poly(new[] { V(10, 23), V(22, 23), V(24, 28), V(8, 28) }, C(150, 100, 44));
                    P.Poly(StarPts(16, 12, 4, 1.8f), C(255, 240, 160), 0);
                    break;
                case "check":
                    P.Circle(16, 16, 13, C(92, 192, 92));
                    P.Line(10, 16, 14.5f, 21, 2.2f, C(255, 255, 255), 0);
                    P.Line(14.5f, 21, 23, 11, 2.2f, C(255, 255, 255), 0);
                    break;
                case "scarecrow":
                    P.Line(16, 30, 16, 8, 1.8f, C(150, 104, 58));
                    P.Line(5, 15, 27, 15, 1.6f, C(150, 104, 58));
                    P.Poly(new[] { V(10, 14), V(22, 14), V(21, 24), V(11, 24) }, C(190, 80, 70));
                    P.Circle(16, 9, 4.6f, C(232, 206, 140));
                    P.Poly(new[] { V(9, 6), V(23, 6), V(19, 4), V(18, 0), V(14, 0), V(13, 4) }, C(120, 86, 50), 0.8f);
                    break;
                case "box":
                    P.Poly(new[] { V(5, 12), V(27, 12), V(25, 28), V(7, 28) }, C(176, 124, 70));
                    P.Poly(new[] { V(4, 8), V(28, 8), V(27, 13), V(5, 13) }, C(196, 142, 84));
                    P.Line(9, 17, 23, 17, 0.7f, C(130, 88, 48), 0);
                    P.Line(9, 22, 23, 22, 0.7f, C(130, 88, 48), 0);
                    P.Circle(12, 6, 3, C(230, 60, 60), float.NaN, false);
                    P.Circle(19, 6, 3, C(250, 210, 70), float.NaN, false);
                    break;
                case "sprinkler":
                    P.Ellipse(16, 28, 20, 5, C(120, 120, 130), float.NaN, false);
                    P.Line(16, 28, 16, 15, 2.4f, C(214, 166, 78));
                    P.Ellipse(16, 14, 9, 5, C(196, 150, 70));
                    foreach (int a in new[] { -1, 1 })
                    {
                        P.Curve(new[] { V(16 + a * 4, 12), V(16 + a * 10, 6), V(16 + a * 14, 10), V(16 + a * 15, 16) }, 1, C(110, 190, 255), 0.4f);
                        P.Circle(16 + a * 15, 19, 1.4f, C(150, 210, 255), 0, false);
                    }
                    break;
                case "clover":
                    P.Line(16, 17, 20, 29, 1.6f, C(60, 130, 60));
                    for (int a = 0; a < 4; a++)
                    {
                        float r = a * Mathf.PI / 2 + Mathf.PI / 4;
                        float cx = 16 + Mathf.Cos(r) * 6, cy = 15 + Mathf.Sin(r) * 6;
                        P.Circle(cx + Mathf.Cos(r + 0.6f) * 2.5f, cy + Mathf.Sin(r + 0.6f) * 2.5f, 4.6f, C(90, 190, 80));
                        P.Circle(cx + Mathf.Cos(r - 0.6f) * 2.5f, cy + Mathf.Sin(r - 0.6f) * 2.5f, 4.6f, C(90, 190, 80));
                    }
                    P.Circle(16, 15, 2, C(150, 230, 120), 0, false);
                    break;
                case "hoe":
                    P.Line(7, 29, 21, 9, 2.2f, C(152, 102, 56));
                    P.Poly(new[] { V(17, 5), V(28, 9), V(27, 14), V(22, 12), V(18, 10) }, C(196, 200, 212), 0.9f);
                    P.Line(20, 8, 22, 11, 1.2f, C(110, 112, 124), 0);
                    P.Ellipse(8, 28.5f, 9, 3, C(120, 88, 52), float.NaN, false);
                    break;
                case "sail":
                    P.Line(6, 29, 6, 10, 1.4f, C(130, 92, 56));
                    P.Line(26, 29, 26, 10, 1.4f, C(130, 92, 56));
                    P.Poly(new[] { V(4, 9), V(28, 9), V(26, 17), V(16, 14), V(6, 17) }, C(246, 228, 190));
                    P.Line(9, 11, 14, 14, 0.6f, C(210, 180, 130), 0);
                    P.Line(23, 11, 18, 14, 0.6f, C(210, 180, 130), 0);
                    P.Circle(16, 24, 4.5f, C(255, 214, 90), float.NaN, false);
                    break;
                case "book":
                    P.Poly(new[] { V(6, 6), V(24, 4), V(27, 26), V(9, 28) }, C(60, 110, 190));
                    P.Poly(new[] { V(9, 28), V(27, 26), V(27, 28.5f), V(9.5f, 30) }, C(236, 226, 200), 0.7f);
                    P.Line(8.5f, 7, 10.5f, 27.5f, 1.2f, C(40, 76, 140), 0);
                    P.Poly(StarPts(17.5f, 15.5f, 6, 2.6f), C(255, 210, 70), 0.7f);
                    break;
                case "medal":
                    P.Poly(new[] { V(10, 3), V(15, 3), V(18, 13), V(13, 13) }, C(210, 70, 70), 0.7f);
                    P.Poly(new[] { V(22, 3), V(17, 3), V(14, 13), V(19, 13) }, C(70, 110, 210), 0.7f);
                    P.Circle(16, 20, 8.5f, C(255, 208, 80));
                    P.Circle(16, 20, 5, C(238, 176, 50), float.NaN, false);
                    break;
                case "flask":
                    P.Poly(new[] { V(13, 4), V(19, 4), V(19, 12), V(26, 26), V(6, 26), V(13, 12) }, C(210, 230, 240), 0.9f);
                    P.Poly(new[] { V(10.5f, 18), V(21.5f, 18), V(25, 25.5f), V(7, 25.5f) }, C(190, 110, 240), 0);
                    P.Circle(14, 21, 1.6f, C(240, 200, 255), 0, false);
                    P.Circle(18, 23, 1.1f, C(240, 200, 255), 0, false);
                    break;
                case "motor":
                    P.Poly(new[] { V(5, 12), V(21, 12), V(21, 27), V(5, 27) }, C(200, 70, 60));
                    P.Poly(new[] { V(21, 15), V(28, 15), V(28, 24), V(21, 24) }, C(120, 124, 136));
                    P.Line(9, 16, 17, 16, 1, C(240, 150, 130), 0);
                    P.Line(9, 20, 17, 20, 1, C(240, 150, 130), 0);
                    P.Circle(13, 8, 3.5f, C(90, 92, 104));
                    break;
                case "cart":
                    P.Poly(new[] { V(4, 9), V(28, 9), V(25, 21), V(7, 21) }, C(176, 124, 70));
                    P.Circle(10, 25, 3.6f, C(80, 80, 90));
                    P.Circle(22, 25, 3.6f, C(80, 80, 90));
                    P.Circle(11, 7, 3.2f, C(240, 196, 70), float.NaN, false);
                    P.Circle(17, 6, 3.2f, C(230, 80, 70), float.NaN, false);
                    P.Circle(22, 8, 3, C(110, 200, 90), float.NaN, false);
                    break;
                case "cross":
                    P.Circle(16, 16, 12.5f, C(206, 84, 70));
                    P.Line(11, 11, 21, 21, 2.4f, C(255, 255, 255), 0);
                    P.Line(21, 11, 11, 21, 2.4f, C(255, 255, 255), 0);
                    break;
            }
            return big.ToTexture(size, size);
        }

        // ================================================================ Texturen
        static void InnerEdge(Canvas s, float q, Color32 rgb, int alpha, int steps)
        {
            bool old = s.blend;
            s.blend = true;
            for (int i = 0; i < steps; i++)
            {
                var c = rgb;
                c.a = (byte)Mathf.Clamp(alpha - i * 10, 0, 255);
                s.RoundRect(i * q, i * q, s.W - 2 * i * q, s.H - 2 * i * q, 9 * q, c, q);
            }
            s.blend = old;
        }

        static Texture2D SoilTexture(int size, bool wet, int seed)
        {
            var rnd = new System.Random(seed);
            int q = Q * SS;      // 3x so fein zeichnen, dann weich verkleinern
            var baseC = wet ? C(84, 56, 37) : C(136, 93, 58);
            var s = new Canvas(size * q, size * q);
            s.Clear(baseC);
            for (int i = 0; i < size * size / 12; i++)
            {
                var c = Shade(baseC, U(rnd, 0.8f, 1.14f));
                int r = rnd.Next(4) == 3 ? 2 : 1;
                s.FillCircle((rnd.Next(size) + 0.5f) * q, (rnd.Next(size) + 0.5f) * q, r * q * 0.9f, c);
            }
            for (int i = 0; i < 4; i++)
            {
                int y = (int)(size * (0.15f + i * 0.22f));
                s.ThickLine(V(5 * q, (y + 2.5f) * q), V((size - 5) * q, (y + 2.5f) * q), 4 * q, Shade(baseC, 0.68f));
                s.ThickLine(V(5 * q, (y - 0.5f) * q), V((size - 5) * q, (y - 0.5f) * q), 2 * q, Shade(baseC, 1.2f));
            }
            for (int i = 0; i < 5; i++)
            {
                int x = rnd.Next(6, size - 10), y = rnd.Next(6, size - 8);
                var pc = wet ? C(118, 108, 100) : C(170, 158, 140);
                int w1 = RI(rnd, 4, 6), h1 = RI(rnd, 3, 4), w2 = RI(rnd, 4, 6), h2 = RI(rnd, 3, 4);
                s.FillEllipse(x * q, (y + 1) * q, w1 * q, h1 * q, Shade(pc, 0.6f));
                s.FillEllipse(x * q, y * q, w2 * q, h2 * q, pc);
            }
            if (wet)
                for (int i = 0; i < 6; i++)
                {
                    int x = rnd.Next(6, size - 14), y = rnd.Next(6, size - 8);
                    s.FillEllipse(x * q, y * q, RI(rnd, 6, 11) * q, 2 * q, C(120, 100, 92));
                }
            InnerEdge(s, q, C(0, 0, 0), 70, 7);
            s.blend = true;
            s.ThickLine(V(8 * q, (size - 1.5f) * q), V((size - 8) * q, (size - 1.5f) * q), q, C(255, 255, 255, 30));
            s.blend = false;
            MaskRounded(s, 9 * q);
            return s.ToTexture(size * Q, size * Q);
        }

        static Texture2D GrassTexture(int size, int seed)
        {
            var rnd = new System.Random(seed);
            int q = Q * SS;
            var baseC = C(80, 136, 60);
            var s = new Canvas(size * q, size * q);
            s.Clear(baseC);
            for (int i = 0; i < size * size / 10; i++)
                s.FillCircle((rnd.Next(size) + 0.5f) * q, (rnd.Next(size) + 0.5f) * q, q * 0.9f, Shade(baseC, U(rnd, 0.84f, 1.12f)));
            for (int i = 0; i < 26; i++)
            {
                int x = rnd.Next(4, size - 4), y = rnd.Next(8, size - 2);
                var c = Shade(baseC, U(rnd, 1.05f, 1.3f));
                s.ThickLine(V(x * q, y * q), V((x - 2) * q, (y - RI(rnd, 4, 8)) * q), q, c);
                s.ThickLine(V(x * q, y * q), V((x + 2) * q, (y - RI(rnd, 4, 8)) * q), q, c);
            }
            int flowers = RI(rnd, 0, 3);
            var fcs = new[] { C(255, 255, 245), C(255, 220, 80), C(240, 140, 190), C(170, 170, 255) };
            for (int i = 0; i < flowers; i++)
            {
                int x = rnd.Next(6, size - 6), y = rnd.Next(6, size - 6);
                var fc = fcs[rnd.Next(fcs.Length)];
                for (int a = 0; a < 4; a++)
                    s.FillCircle((x + (int)(Mathf.Cos(a * 1.57f) * 2) + 0.5f) * q, (y + (int)(Mathf.Sin(a * 1.57f) * 2) + 0.5f) * q, q * 0.9f, fc);
                s.FillCircle((x + 0.5f) * q, (y + 0.5f) * q, q * 0.9f, C(250, 200, 60));
            }
            InnerEdge(s, q, C(0, 30, 0), 50, 5);
            MaskRounded(s, 9 * q);
            return s.ToTexture(size * Q, size * Q);
        }

        static Texture2D BuildHills(int w, int h)
        {
            var rnd = new System.Random(7);
            int q = Q * SS;
            var s = new Canvas(w * q, h * q);
            var pts = new List<Vector2> { V(0, h * q) };
            for (int x = 0; x < w + 20; x += 16)
                pts.Add(V(x * q, (h * 0.32f + Mathf.Sin(x * 0.006f + 1) * h * 0.16f + Mathf.Sin(x * 0.019f) * h * 0.06f) * q));
            pts.Add(V(w * q, h * q));
            s.FillPoly(pts, C(134, 176, 168));
            var ridge = new List<Vector2>();
            pts = new List<Vector2> { V(0, h * q) };
            for (int x = 0; x < w + 10; x += 8)
            {
                float y = h * 0.6f + Mathf.Sin(x * 0.009f + 3) * h * 0.13f + Mathf.Sin(x * 0.031f) * h * 0.04f;
                pts.Add(V(x * q, y * q));
                ridge.Add(V(x, y));
            }
            pts.Add(V(w * q, h * q));
            s.FillPoly(pts, C(100, 154, 86));
            var tc = new[] { C(62, 122, 62), C(72, 134, 66), C(56, 112, 70) };
            for (int i = 0; i < 34; i++)
            {
                var p = ridge[rnd.Next(ridge.Count)];
                int r = RI(rnd, 5, 9);
                s.ThickLine(V(p.x * q, (p.y + 3) * q), V(p.x * q, (p.y - r) * q), 2 * q, C(86, 64, 44));
                var c = tc[rnd.Next(tc.Length)];
                float cy = p.y - r - r / 2;
                s.FillCircle(p.x * q, cy * q, (r + 1) * q, Shade(c, 0.7f));
                s.FillCircle(p.x * q, cy * q, r * q, c);
                s.FillCircle((p.x - r / 3) * q, (cy - r / 3) * q, Mathf.Max(1, r / 3) * q, Shade(c, 1.2f));
            }
            return s.ToTexture(w * Q, h * Q);
        }

        static Texture2D BuildMeadow()
        {
            var rnd = new System.Random(3);
            int q = Q * (Q >= 3 ? 1 : 2);     // große Fläche: 2x Supersampling (bei 4K reicht Q selbst)
            int w = W, h = H, horizon = HORIZON;
            var s = new Canvas(w * q, h * q);
            Color32 top = C(120, 174, 80), bot = C(76, 130, 56);
            s.VGradient(horizon * q, (h - horizon) * q, top, bot);
            for (int x = 0; x < w; x += 5)
                s.FillCircle(x * q, (horizon + RI(rnd, -1, 2)) * q, 4 * q, top);
            for (int i = 0; i < 9000; i++)
            {
                int x = rnd.Next(w), y = rnd.Next(horizon + 3, h);
                var c = s.Get(x * q, y * q);
                s.FillCircle((x + 0.5f) * q, (y + 0.5f) * q, q * 0.9f, Shade(c, U(rnd, 0.86f, 1.12f)));
            }
            for (int i = 0; i < 2200; i++)
            {
                int x = rnd.Next(w), y = rnd.Next(horizon + 6, h);
                var c = Shade(s.Get(x * q, y * q), U(rnd, 1.06f, 1.3f));
                s.ThickLine(V(x * q, y * q), V((x - 2) * q, (y - RI(rnd, 3, 7)) * q), q, c);
                s.ThickLine(V(x * q, y * q), V((x + 2) * q, (y - RI(rnd, 3, 7)) * q), q, c);
            }
            var fcs = new[] { C(255, 255, 245), C(255, 220, 80), C(240, 140, 190), C(170, 170, 255), C(255, 160, 90) };
            for (int i = 0; i < 260; i++)
            {
                int x = rnd.Next(w), y = rnd.Next(horizon + 8, h);
                var fc = fcs[rnd.Next(fcs.Length)];
                for (int a = 0; a < 5; a++)
                    s.FillCircle((x + (int)(Mathf.Cos(a * 1.26f) * 2) + 0.5f) * q, (y + (int)(Mathf.Sin(a * 1.26f) * 2) + 0.5f) * q, q * 0.9f, fc);
                s.FillCircle((x + 0.5f) * q, (y + 0.5f) * q, q * 0.9f, C(250, 200, 60));
            }
            for (int i = 0; i < 18; i++)
            {
                int x = rnd.Next(w), y = rnd.Next(horizon + 10, h);
                int rw = RI(rnd, 6, 12);
                s.FillEllipse(x * q, (y + 2) * q, rw * q, rw * 0.6f * q, C(88, 96, 92));
                s.FillEllipse(x * q, y * q, rw * q, rw * 0.6f * q, C(150, 154, 146));
            }
            // Feldbeet mit weichem Schatten, Holzrahmen und Zaun
            var g = GRID_RECT;
            var bed = new Rect(g.x - 15, g.y - 15, g.width + 30, g.height + 30);
            s.blend = true;
            for (int i = 0; i < 10; i++)
                s.RoundRect((bed.x - 20 + i * 2) * q, (bed.y - 20 + i * 2 + 6) * q, (bed.width + 40 - i * 4) * q, (bed.height + 40 - i * 4) * q,
                            24 * q, C(0, 0, 0, 14));
            s.blend = false;
            s.RoundRect(bed.x * q, bed.y * q, bed.width * q, bed.height * q, 16 * q, C(104, 72, 44));
            s.RoundRect((g.x - 5) * q, (g.y - 5) * q, (g.width + 10) * q, (g.height + 10) * q, 12 * q, C(72, 48, 30));
            s.RoundRect(bed.x * q, bed.y * q, bed.width * q, bed.height * q, 16 * q, C(130, 92, 58), 2 * q);
            DrawFence(s, q, new Rect(bed.x - 3, bed.y - 3, bed.width + 6, bed.height + 6), TILE);
            return s.ToTexture(w * Q, h * Q);
        }

        static void Post(Canvas s, int q, float x, float y)
        {
            float rx = x - 4, ry = y - 14, rw = 8, rh = 18;
            s.RoundRect((rx - 1) * q, (ry - 1) * q, (rw + 2) * q, (rh + 2) * q, 3 * q, C(70, 46, 28));
            s.RoundRect(rx * q, ry * q, rw * q, rh * q, 3 * q, C(160, 112, 66));
            s.ThickLine(V((rx + 2.5f) * q, (ry + 2) * q), V((rx + 2.5f) * q, (ry + rh - 3) * q), q, C(196, 148, 96));
            s.FillPoly(new[] { V((rx - 1) * q, (ry + 1) * q), V((rx + rw) * q, (ry + 1) * q), V(x * q, (ry - 5) * q) }, C(70, 46, 28));
            s.FillPoly(new[] { V((rx + 1) * q, (ry + 1) * q), V((rx + rw - 2) * q, (ry + 1) * q), V(x * q, (ry - 3) * q) }, C(180, 130, 80));
        }

        static void DrawFence(Canvas s, int q, Rect r, int tile)
        {
            Color32 wood = C(168, 120, 72), dark = C(70, 46, 28);
            foreach (float y in new[] { r.yMin - 6, r.yMin - 1, r.yMax - 6, r.yMax - 1 })
            {
                s.ThickLine(V(r.xMin * q, (y + 1.5f) * q), V(r.xMax * q, (y + 1.5f) * q), 4 * q, dark);
                s.ThickLine(V(r.xMin * q, (y + 0.5f) * q), V(r.xMax * q, (y + 0.5f) * q), 2 * q, wood);
            }
            foreach (float x in new[] { r.xMin - 1, r.xMin + 4, r.xMax - 4, r.xMax + 1 })
            {
                s.ThickLine(V((x + 1.5f) * q, r.yMin * q), V((x + 1.5f) * q, r.yMax * q), 4 * q, dark);
                s.ThickLine(V((x + 0.5f) * q, r.yMin * q), V((x + 0.5f) * q, r.yMax * q), 2 * q, wood);
            }
            int nx = Mathf.Max(1, Mathf.RoundToInt(r.width / tile));
            int ny = Mathf.Max(1, Mathf.RoundToInt(r.height / tile));
            for (int i = 0; i <= nx; i++) Post(s, q, (int)(r.xMin + i * r.width / nx), r.yMin);
            for (int i = 1; i < ny; i++)
            {
                float y = r.yMin + i * r.height / ny;
                Post(s, q, r.xMin + 1, (int)y + 6);
                Post(s, q, r.xMax - 1, (int)y + 6);
            }
            for (int i = 0; i <= nx; i++) Post(s, q, (int)(r.xMin + i * r.width / nx), r.yMax + 2);
        }

        static Texture2D BuildCloud(int w, int seed, bool darkC)
        {
            var rnd = new System.Random(seed);
            int h = (int)(w * 0.55f);
            float k = 2 * Q;
            var big = new Canvas((int)(w * k), (int)(h * k));
            var main = darkC ? C(128, 132, 150) : C(255, 255, 255);
            var low = darkC ? C(98, 102, 120) : C(214, 222, 236);
            var blobs = new List<Vector3>();
            for (int i = 0; i < 7; i++)
            {
                float r = U(rnd, 0.13f, 0.24f) * w;
                float x = U(rnd, 0.22f, 0.78f) * w;
                float y = h * 0.62f - (1 - Mathf.Abs(x / w - 0.5f) * 2) * h * 0.22f + U(rnd, -0.04f, 0.04f) * h;
                blobs.Add(new Vector3(x, y, r));
            }
            foreach (var b in blobs) big.FillCircle(b.x * k, (b.y + b.z * 0.18f) * k, b.z * k, low);
            foreach (var b in blobs) big.FillCircle(b.x * k, (b.y - b.z * 0.08f) * k, b.z * 0.9f * k, main);
            return big.ToTexture(w * Q, h * Q);
        }

        static Texture2D BuildVignette()
        {
            const int sw = 64, sh = 40;
            var t = NewTex(sw, sh);
            var px = new Color32[sw * sh];
            for (int y = 0; y < sh; y++)
                for (int x = 0; x < sw; x++)
                {
                    float dx = (x + 0.5f) / sw * 2 - 1, dy = (y + 0.5f) / sh * 2 - 1;
                    float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy);
                    float a = Mathf.Max(0f, d - 0.65f) / 0.75f;
                    px[y * sw + x] = new Color32(0, 0, 0, (byte)(Mathf.Pow(Mathf.Min(1f, a), 1.6f) * 120));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        // ================================================================ Objekte im Feld
        static Texture2D BuildPump(float angle, int w, int h) => BuildPumpPx(angle, w * Q, h * Q, w);

        static Texture2D BuildPumpPx(float angle, int outW, int outH, int logicalW = 72)
        {
            var big = new Canvas(outW * SS, outH * SS);
            var P = new Pen(big, SS, 0, 0, outW / 72f, 1.1f);
            if (outW != outH) P.sc = outW / 72f;
            else P.sc = outW / 100f;      // als quadratisches Symbol: ganze Pumpe hineinpassen
            foreach (var (x, y, r) in new[] { (12f, 92f, 6f), (22f, 95f, 5f), (36f, 96f, 6f), (50f, 95f, 5f), (62f, 92f, 5f) })
                P.Circle(x, y, r, C(138, 136, 128));
            P.Ellipse(36, 90, 60, 10, C(150, 148, 140), float.NaN, false);
            var iron = C(58, 108, 92);
            P.Poly(new[] { V(48, 72), V(66, 72), V(64, 90), V(50, 90) }, C(156, 112, 66));
            foreach (float y in new float[] { 77, 85 }) P.Line(49, y, 65, y, 0.8f, C(90, 90, 96), 0.3f);
            P.Ellipse(57, 72.5f, 16, 4, C(96, 170, 240), 0.6f, false);
            P.Poly(new[] { V(25, 40), V(41, 40), V(42, 88), V(24, 88) }, iron);
            foreach (float y in new float[] { 50, 74 }) P.Line(24.5f, y, 41.5f, y, 1.2f, Shade(iron, 0.7f), 0);
            P.Ellipse(33, 88, 22, 5, Shade(iron, 0.8f), float.NaN, false);
            P.Ellipse(33, 40, 20, 6, Shade(iron, 1.15f), float.NaN, false);
            P.Circle(33, 35, 6, iron);
            P.Poly(new[] { V(41, 52), V(56, 50), V(58, 56), V(41, 59) }, iron);
            P.Poly(new[] { V(53, 55), V(58, 55), V(58, 63), V(54, 63) }, Shade(iron, 0.9f));
            var pv = V(27, 33);
            var end = V(pv.x - Mathf.Cos(angle) * 24, pv.y - 4 - Mathf.Sin(angle) * 24);
            P.Line(pv, end, 2.6f, C(140, 96, 54));
            P.Circle(end.x, end.y, 3.4f, C(110, 74, 42));
            P.Circle(pv.x, pv.y, 2.4f, C(90, 90, 100));
            return big.ToTexture(outW, outH);
        }

        static Texture2D BuildLamp()
        {
            const int w = 20, h = 40;
            var big = new Canvas(w * SS * Q, h * SS * Q);
            var P = new Pen(big, SS * Q, 0, 0, 1, 0.9f);
            P.Line(10, h - 2, 10, 12, 1.6f, C(70, 72, 84));
            P.Ellipse(10, h - 2, 9, 3, C(70, 72, 84), float.NaN, false);
            P.Poly(new[] { V(5, 8), V(15, 8), V(14, 17), V(6, 17) }, C(255, 226, 120));
            P.Poly(new[] { V(3, 8), V(17, 8), V(10, 3) }, C(60, 62, 74));
            P.Line(5, 17, 15, 17, 1.2f, C(60, 62, 74));
            return big.ToTexture(w * Q, h * Q, false, false);   // wie früher: ohne Mipmaps
        }

        /// <summary>
        /// Laterne für die Zaunpfosten (16 x 26). glassOnly = nur die Glasscheiben (weiß, Streben ausgespart):
        /// wird nachts nach der Abdunklung leuchtend darübergelegt.
        /// </summary>
        static Texture2D BuildLantern(bool glassOnly)
        {
            const int w = LANTERN_W, h = LANTERN_H;
            var big = new Canvas(w * SS * Q, h * SS * Q);
            var P = new Pen(big, SS * Q, 0, 0, 1, 0.8f);
            var iron = C(56, 54, 62);
            var glassPts = new[] { V(4, 9), V(12, 9), V(11.5f, 19), V(4.5f, 19) };
            var clear = new Color32(0, 0, 0, 0);
            if (glassOnly)
            {
                P.Poly(glassPts, C(255, 255, 255), 0);
                foreach (float x in new float[] { 4.2f, 8, 11.8f }) P.Line(x, 9, x, 19, 0.7f, clear, 0);
                return big.ToTexture(w * Q, h * Q);
            }
            P.Line(8, 22, 8, 26, 2.2f, iron);                                     // Halter zum Pfosten
            P.Circle(8, 2.6f, 1.5f, iron, float.NaN, false);                      // Aufhängering
            P.Poly(glassPts, C(206, 196, 160));                                   // Glas (aus)
            P.Line(5.2f, 10.5f, 5.6f, 17, 0.7f, C(240, 236, 214), 0);             // Spiegelung
            foreach (float x in new float[] { 4.2f, 8, 11.8f }) P.Line(x, 9, x, 19, 0.7f, iron, 0);
            P.Poly(new[] { V(1.5f, 9.5f), V(14.5f, 9.5f), V(8, 3.5f) }, iron);    // Dach
            P.Line(4, 7.6f, 7, 5, 0.5f, C(110, 108, 120), 0);
            P.Poly(new[] { V(3, 19), V(13, 19), V(12, 22.5f), V(4, 22.5f) }, iron); // Sockel
            return big.ToTexture(w * Q, h * Q);
        }

        static Texture2D BuildNet(int size)
        {
            int q = Q * SS;
            var s = new Canvas(size * q, size * q);
            s.blend = true;
            s.Clear(C(20, 50, 34, 60));
            for (int i = -size; i < size * 2; i += 7)
            {
                s.ThickLine(V(i * q, 0), V((i - size) * q, size * q), q, C(24, 52, 36, 80));
                s.ThickLine(V(i * q, 0), V((i + size) * q, size * q), q, C(24, 52, 36, 80));
            }
            s.blend = false;
            foreach (var d in new[] { V(3, 3), V(size - 4, 3), V(3, size - 4), V(size - 4, size - 4) })
                s.FillCircle((d.x + 0.5f) * q, (d.y + 0.5f) * q, 3 * q, C(110, 80, 50));
            s.blend = true;
            s.RoundRect(0, 0, size * q, size * q, 6 * q, C(40, 70, 50, 160), 2 * q);
            s.blend = false;
            MaskRounded(s, 8 * q);
            return s.ToTexture(size * Q, size * Q);
        }

        static Texture2D BuildSail(int size)
        {
            int q = Q * SS;
            var s = new Canvas(size * q, size * q);
            var pts = new[] { V(4, 6), V(size - 4, 6), V(size - 6, size / 2), V(size / 2, size / 2 - 6), V(6, size / 2) };
            var ptsQ = new Vector2[pts.Length];
            for (int i = 0; i < pts.Length; i++) ptsQ[i] = pts[i] * q;
            s.FillPoly(ptsQ, C(250, 236, 200, 120));
            for (int i = 10; i < size - 6; i += 9)
                s.ThickLine(V(i * q, 8 * q), V(i * q, (size / 2 - 8) * q), 2 * q, C(226, 196, 140, 120));
            s.blend = true;
            s.Polyline(ptsQ, true, 2 * q, C(200, 170, 120, 220));
            s.blend = false;
            foreach (float x in new float[] { 4, size - 5 })
            {
                s.ThickLine(V((x + 0.5f) * q, 5 * q), V((x + 0.5f) * q, (size - 4) * q), 3 * q, C(120, 86, 52));
                s.FillCircle((x + 0.5f) * q, 5.5f * q, 3 * q, C(90, 64, 40));
            }
            s.blend = true;
            s.FillRect(0, 0, size * q, size * q, C(40, 30, 10, 30));
            s.blend = false;
            MaskRounded(s, 8 * q);
            return s.ToTexture(size * Q, size * Q);
        }

        static Texture2D BuildSprinklerBase(int lvl)
        {
            const int w = SPRINKLER_W, h = SPRINKLER_H;
            var big = new Canvas(w * SS * Q, h * SS * Q);
            var P = new Pen(big, SS * Q, 0, 0, 1, 0.9f);
            float cx = w / 2f;
            P.Ellipse(cx, 56, 50, 13, C(84, 70, 56), 0, false);
            P.Ellipse(cx, 55, 44, 10, C(120, 150, 170), 0, false);
            foreach (var (x, y, r, c) in new[]
                     {
                         (cx - 19, 56f, 4.2f, C(150, 146, 136)), (cx - 10, 59f, 4.0f, C(134, 130, 122)),
                         (cx + 1, 60f, 4.4f, C(156, 152, 142)), (cx + 12, 59f, 3.8f, C(138, 134, 126)),
                         (cx + 20, 55f, 4.0f, C(148, 144, 134)), (cx - 15, 51f, 3.4f, C(128, 124, 116)),
                         (cx + 15, 51f, 3.2f, C(140, 136, 128)),
                     })
                P.Circle(x, y, r, c);
            int hub = SPRINKLER_HUB[lvl];
            if (lvl == 1)
            {
                P.Poly(new[] { V(cx - 4, 54), V(cx + 4, 54), V(cx + 3.5f, hub + 3), V(cx - 3.5f, hub + 3) }, BRASS);
                P.Line(cx - 1.6f, 52, cx - 1.6f, hub + 5, 1.0f, Shade(BRASS, 1.35f), 0);
                foreach (float y in new float[] { 50, 38 }) P.Ellipse(cx, y, 11, 4, Shade(BRASS, 0.8f));
                P.Line(cx + 4, 45, cx + 9, 45, 1.6f, C(150, 150, 160));
                P.Circle(cx + 10, 45, 3.6f, C(200, 64, 52), float.NaN, false);
                P.Circle(cx + 10, 45, 1.2f, C(240, 210, 120), 0, false);
            }
            else
            {
                P.Poly(new[] { V(cx - 9, 54), V(cx + 9, 54), V(cx + 8, 32), V(cx - 8, 32) }, COPPER);
                P.Line(cx - 5, 52, cx - 5, 34, 1.4f, Shade(COPPER, 1.3f), 0);
                foreach (float y in new float[] { 52, 33 }) P.Ellipse(cx, y, 20, 5, Shade(BRASS, 0.9f));
                P.Ellipse(cx, 31, 16, 5, Shade(COPPER, 1.15f), float.NaN, false);
                P.Circle(cx + 1, 43, 4.6f, C(238, 234, 222), float.NaN, false);
                P.Line(cx + 1, 43, cx + 3.4f, 40.6f, 0.7f, C(200, 40, 40), 0);
                P.Circle(cx + 1, 43, 0.9f, C(40, 40, 40), 0, false);
                P.Poly(new[] { V(cx - 3, 32), V(cx + 3, 32), V(cx + 2.6f, hub + 3), V(cx - 2.6f, hub + 3) }, BRASS);
                P.Ellipse(cx, hub + 6, 9, 3.4f, Shade(BRASS, 0.8f));
            }
            return big.ToTexture(w * Q, h * Q);
        }

        static Texture2D BuildSprinklerHead(int lvl, float angle)
        {
            const int w = 60, h = 30;
            var big = new Canvas(w * SS * Q, h * SS * Q);
            var P = new Pen(big, SS * Q, 0, 0, 1, 0.8f);
            float cx = w / 2f, cy = 15;
            int n = lvl == 1 ? 2 : 3;
            float R = lvl == 1 ? 19 : 23;
            var arms = new List<(float s, float a)>();
            for (int i = 0; i < n; i++)
            {
                float a = angle + i * Mathf.PI * 2 / n;
                arms.Add((Mathf.Sin(a), a));
            }
            arms.Sort((x, y) => x.s.CompareTo(y.s));
            var col = lvl == 1 ? BRASS : Shade(COPPER, 1.1f);

            void Arm(float a)
            {
                float ex = cx + Mathf.Cos(a) * R, ey = cy + Mathf.Sin(a) * R * 0.42f;
                float mx = cx + Mathf.Cos(a) * R * 0.55f, my = cy + Mathf.Sin(a) * R * 0.42f * 0.55f - 2.2f;
                P.Curve(new[] { V(cx, cy - 1), V(mx, my), V(ex, ey) }, 2.3f, col, 0.8f);
                float tx = ex - Mathf.Sin(a) * 4, ty = ey + Mathf.Cos(a) * 4 * 0.42f;
                P.Line(ex, ey, tx, ty, 2.0f, Shade(col, 0.85f), 0.6f);
                P.Circle(tx, ty, 1.9f, C(150, 210, 255), 0.6f, false);
            }

            foreach (var (s, a) in arms) if (s < 0) Arm(a);
            P.Ellipse(cx, cy + 1, 11, 6, Shade(col, 0.75f));
            P.Circle(cx, cy - 1, 4.2f, col);
            P.Circle(cx, cy - 5, 2, Shade(col, 1.25f), 0.5f, false);
            foreach (var (s, a) in arms) if (s >= 0) Arm(a);
            return big.ToTexture(w * Q, h * Q);
        }

        static Texture2D[] BuildDroplets()
        {
            var outp = new Texture2D[4];
            for (int r = 1; r <= 4; r++)
            {
                int k = 4 * Q;
                int sz = r * 2 * k + k * 2;
                var s = new Canvas(sz, sz);
                float c = sz / 2f;
                s.FillCircle(c, c, r * k + k / 2f, C(120, 186, 245, 150));
                s.FillCircle(c, c, r * k, C(176, 222, 255, 220));
                s.FillCircle(c - r * k / 3f, c - r * k / 3f, Mathf.Max(1, r * k / 3f), C(245, 252, 255, 240));
                outp[r - 1] = s.ToTexture((r * 2 + 2) * Q, (r * 2 + 2) * Q);
            }
            return outp;
        }
    }
}
