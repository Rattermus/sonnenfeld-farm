// Sonnenfeld Farm – Zeichnen (Welt, Oberfläche, Fenster). Alles in Spielkoordinaten 1422 x 800.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using static Sonnenfeld.FD;

namespace Sonnenfeld
{
    public partial class FarmGame
    {
        static readonly Color32 WHITE = C(255, 255, 255);
        List<Vector4> panelGrain;              // Holzmaserung der Seitenleiste (x, y, Länge, -)

        void OnGUI()
        {
            if (!ready || Art.white == null || Event.current.type != EventType.Repaint) return;
            Gx.Layout();
            GUI.color = Color.white;
            DrawAll();
            // schwarze Ränder, wenn das Fenster ein anderes Seitenverhältnis hat
            GUI.color = Color.black;
            if (Gx.OX > 0)
            {
                GUI.DrawTexture(new Rect(0, 0, Gx.OX, Screen.height), Art.white);
                GUI.DrawTexture(new Rect(Screen.width - Gx.OX - 1, 0, Gx.OX + 1, Screen.height), Art.white);
            }
            if (Gx.OY > 0)
            {
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Gx.OY), Art.white);
                GUI.DrawTexture(new Rect(0, Screen.height - Gx.OY - 1, Screen.width, Gx.OY + 1), Art.white);
            }
            GUI.color = Color.white;
        }

        void DrawAll()
        {
            DrawWorld();
            if (mode == "game")
            {
                DrawFieldUi();
                DrawParticles();
                DrawCanCursor();
                DrawBagCursor();
                DrawSickleCursor();
                DrawHoeCursor();
                DrawFertCursor();
                DrawHud();
                DrawToolbar();
                DrawPanel();
                DrawOverlays();
                DrawTooltip();
                DrawGoalHover();
            }
            else if (mode == "title")
            {
                DrawParticles();
                DrawTitle();
            }
            else if (mode == "win") DrawWin();
            else if (mode == "settings") DrawSettings();
            if (showHelp) DrawHelp();
            if (settings.showFps)
            {
                var col = fpsSmooth >= settings.fps * 0.9f ? C_GOOD : fpsSmooth >= 50 ? C_GOLD : C_BAD;
                Gx.Text($"{fpsSmooth:0} FPS", "sb", col, 10, H - 6, Anchor.BottomLeft);
            }
        }

        // ================================================================ kleine Bausteine
        /// <summary>Abgerundeter Kasten mit Farbverlauf, Glanzkante und Rand, auf Wunsch mit weichem Schatten.</summary>
        void Card(Rect r, Color32 top, Color32 bot, Color32? border, float radius = 12, float alpha = 240, bool shadow = true, float fade = 1f)
        {
            if (shadow) Gx.SoftShadow(r, radius, 70 * fade);
            Gx.Round(r, WHITE, radius, alpha / 255f * fade, Art.Gradient(top, bot));
            Gx.Fill(r.x + radius, r.y + 1, r.width - 2 * radius, 1, WHITE, 46 / 255f * fade);
            if (border.HasValue) Gx.RoundBorder(r, border.Value, 2, radius, fade);
        }

        /// <summary>Fortschrittsbalken; frac = gefüllter Anteil 0..1.</summary>
        void Bar(Rect r, float frac, Color32 c1, Color32? c2 = null, Color32? bg = null)
        {
            frac = Mathf.Clamp01(frac);
            var back = bg ?? C(28, 22, 18);
            if (r.height <= 4)
            {
                Gx.Fill(r, back);
                if (frac > 0) Gx.Fill(r.x, r.y, Mathf.Max(1, r.width * frac), r.height, c1);
                return;
            }
            Gx.Round(r, back, r.height / 2);
            if (frac > 0)
            {
                float w = Mathf.Max(r.height, r.width * frac);
                Gx.Round(new Rect(r.x, r.y, w, r.height), WHITE, r.height / 2, 1f, Art.Gradient(Shade(c1, 1.2f), c2 ?? Shade(c1, 0.8f)));
                Gx.Fill(r.x + r.height / 2, r.y + 1, w - r.height, 1, Shade(c1, 1.45f));
            }
        }

        /// <summary>Weicher, ovaler Bodenschatten.</summary>
        static void EllipseShadow(float x, float y, float w, float h, float alpha)
        {
            for (int i = 0; i < 6; i++)
                Gx.Tex(Art.circle, x + i * w / 14, y + i * h / 14, w - i * w / 7, h - i * h / 7, C(0, 0, 0), alpha / 6f / 255f);
        }

        static void Ellipse(float x, float y, float w, float h, Color32 c, float alpha = 1f) => Gx.Tex(Art.circle, x, y, w, h, c, alpha);

        /// <summary>Samen-Symbol = reife Pflanze, auf Höhe hgt verkleinert, mittig an (cx, cy).</summary>
        static void SeedIcon(int kind, float hgt, float cx, float cy, Color32 tint, float alpha = 1f)
        {
            float w = TILE * hgt / SPRITE_H;
            Gx.TexC(Art.plant[kind, 4], cx, cy, w, hgt, tint, alpha);
        }

        static void SeedIcon(int kind, float hgt, float cx, float cy) => SeedIcon(kind, hgt, cx, cy, WHITE);

        /// <summary>Windmühle: Turm plus vier gedrehte Flügel; (x, y) = linke obere Ecke.</summary>
        static void DrawWindmill(float size, float angle, bool golden, float x, float y, Color32 tint)
        {
            var parts = Art.Windmill(Mathf.RoundToInt(size * Gx.S), golden);
            Gx.Tex(parts[0], x, y, size, size, tint);
            var hub = new Vector2(x + 0.5f * size, y + 0.46f * size);
            for (int i = 0; i < 4; i++)
            {
                float deg = (angle + i * Mathf.PI / 2) * Mathf.Rad2Deg;
                Gx.TexRot(parts[1], new Rect(hub.x - size / 2, hub.y - size / 2, size, size), deg, hub, tint);
            }
        }

        void Button(Rect rc, string label, string font, float radius, bool gold = false, Color32? color = null)
        {
            bool hov = rc.Contains(mouse);
            if (gold)
            {
                if (hov) Gx.Glow(rc.center.x, rc.center.y, rc.width * 0.55f, C(255, 196, 90), 0.22f);
                Card(rc, hov ? C(255, 214, 96) : C(240, 194, 70), C(196, 138, 40), C(255, 240, 170), radius, 255);
                Gx.Text(label, font, C(60, 36, 10), rc.center.x, rc.center.y, Anchor.Center, false);
            }
            else
            {
                Card(rc, hov ? C(96, 76, 56) : C(76, 60, 44), C(52, 40, 30), C(170, 130, 80), radius, 245);
                Gx.Text(label, font, color ?? C_TEXT, rc.center.x, rc.center.y, Anchor.Center);
            }
        }

        // ================================================================ Welt
        /// <summary>Farbe, mit der die ganze Welt eingefärbt wird: nachts blau, morgens/abends warm, dazu das Wetter.</summary>
        (Color32 col, float nt) GradeColor()
        {
            float h = Hour();
            float nt = Smooth(Daylight() / 0.45f);
            var b = Mix(C(58, 68, 134), C(255, 255, 255), nt);
            float warm = Mathf.Max(0, 1 - Mathf.Abs(h - 19f) / 1.6f) + Mathf.Max(0, 1 - Mathf.Abs(h - 6.6f) / 1.2f);
            if (warm > 0) b = Mix(b, C(b.r, (int)(b.g * 0.8f), (int)(b.b * 0.62f)), Mathf.Min(1, warm) * 0.75f);
            Color32 tint = lookTint;
            return (C(b.r * tint.r / 255, b.g * tint.g / 255, b.b * tint.b / 255), nt);
        }

        void DrawWorld()
        {
            DrawSky();
            Gx.Tex(Art.meadow, 0, 0, W, H);
            DrawPump();
            DrawPumpLantern();
            if (won)
            {
                float bob = Mathf.Sin(t * 1.6f) * 4;
                DrawLuckyStar(PUMP_RECT.center.x, PUMP_RECT.y - 40 + bob, 58, 1f);
            }
            DrawField();
            DrawSprinkler();
            foreach (var p in LanternSpots())
                Gx.Tex(Art.lantern, p.x - Art.LANTERN_W / 2f, p.y - Art.LANTERN_H, Art.LANTERN_W, Art.LANTERN_H);
            if (evName == "Regenbogen")
            {
                float fade = Mathf.Max(0, Mathf.Min(1, Mathf.Min((EVENT_DURATION - eventLeft) / 3, eventLeft / 3)));
                var cols = new[] { C(240, 70, 70), C(250, 160, 60), C(250, 230, 80), C(90, 200, 90), C(80, 150, 240), C(150, 100, 220) };
                float cx = GRID_X + GRID_W / 2f, cy = GRID_Y + GRID_W + 120;
                for (int i = 0; i < cols.Length; i++)
                {
                    float r = 520 - i * 13;
                    Gx.RoundBorder(new Rect(cx - r, cy - r, r * 2, r * 2), cols[i], 13, r, 70 / 255f * fade);
                }
            }
            var (grade, nt) = GradeColor();
            lastGrade = grade;
            float lon = LanternLevel(1 - nt);
            if (lon > 0.001f) Gx.MultiplyLit(grade, LitGrade(grade, lon), LightMask());
            else Gx.Multiply(grade);
            Gx.Tex(Art.vignette, 0, 0, W, H);
            DrawLights(nt);
            DrawWeatherParticles();
        }

        void DrawSky()
        {
            // Farbverlauf in Streifen (bleibt bei jedem Wetterwechsel ohne neue Texturen)
            float hh = HORIZON + 24;
            const int bands = 28;
            Color32 top = lookTop, bot = lookBot;
            for (int i = 0; i < bands; i++)
            {
                float y0 = hh * i / bands, y1 = hh * (i + 1) / bands;
                Gx.Fill(0, y0, W, y1 - y0 + 0.5f, Mix(top, bot, (i + 0.5f) / bands));
            }
            float h = Hour();
            if (h >= 5.5f && h <= 20.5f)
            {
                float tt = (h - 5.5f) / 15;
                float x = 40 + tt * (W - 80), y = 116 - Mathf.Sin(Mathf.PI * tt) * 96;
                Gx.Glow(x, y, 70, C(255, 200, 120), 0.6f * (1 - lookDark));
                Gx.Icon("sun", 46, x, y);
            }
            foreach (var c in clouds)
            {
                float a = Mathf.Clamp01((lookCover - c[4]) * 4 + 0.05f);
                if (a <= 0.01f) continue;
                int idx = (int)c[2];
                float w = CLOUD_W(idx), hgt = (int)(w * 0.55f);
                if (lookDark < 0.98f) Gx.Tex(Art.cloudLight[idx], c[0], c[1], w, hgt, a * (1 - lookDark));
                if (lookDark > 0.02f) Gx.Tex(Art.cloudDark[idx], c[0], c[1], w, hgt, a * lookDark);
            }
            Gx.Tex(Art.hills, 0, HORIZON - 52, W, 70);
        }

        static float CLOUD_W(int i) => Art.CLOUD_W[i];

        Texture PlantSprite(Plant p)
        {
            if (p.dead) return p.burnt ? Art.burnt : Art.dead;
            string m = p.mutations.Contains("Golden") ? "Golden" : p.mutations.Contains("Gefroren") ? "Gefroren" : null;
            return Art.Tinted(p.kind, p.Stage, m);
        }

        void DrawPump()
        {
            var r = PUMP_RECT;
            EllipseShadow(r.center.x - 42, r.yMax - 14, 84, 18, 120);
            Ellipse(r.x + 40, r.yMax - 12, 34, 9, C(70, 120, 170));
            Ellipse(r.x + 46, r.yMax - 11, 16, 4, C(120, 170, 220));
            float ang = pumping > 0 ? Mathf.Sin((pumpTotal - pumping) * 16 * PUMP_TIME / pumpTotal) * 0.35f : -0.35f;
            int idx = Mathf.Clamp(Mathf.RoundToInt((ang + 0.35f) / 0.1f), 0, 7);
            Gx.Tex(Art.pump[idx], r.x, r.y, r.width, r.height);
        }

        void DrawField()
        {
            for (int r = 0; r < GRID_N; r++)
                for (int c = 0; c < GRID_N; c++)
                {
                    var tile = tiles[r, c];
                    var rect = TileRect(r, c);
                    float px = rect.x + 2, py = rect.y + 2, sz = TILE - 4;
                    if (!tile.owned)
                    {
                        Gx.Tex(Art.grass[tile.var], px, py, sz, sz);
                        continue;
                    }
                    Gx.Tex(Art.soilDry[tile.var], px, py, sz, sz);
                    var p = tile.plant;
                    float wet = p != null && !p.dead && !p.Ripe ? p.water : tile.wet;
                    if (p != null && p.Ripe) wet = Mathf.Max(wet, 30);
                    if (wet > 2) Gx.Tex(Art.soilWet[tile.var], px, py, sz, sz, Mathf.Min(1, wet / 70));
                }
            // Sperr-Schleier mit Schloss (beim Kaufen-Werkzeug ohne Schloss auf kaufbaren Feldern)
            for (int r = 0; r < GRID_N; r++)
                for (int c = 0; c < GRID_N; c++)
                {
                    if (tiles[r, c].owned) continue;
                    var rect = TileRect(r, c);
                    Gx.Round(new Rect(rect.x + 2, rect.y + 2, TILE - 4, TILE - 4), C(10, 20, 10), 9, 80 / 255f);
                    if (!(tool == T_BUY && AdjacentOwned(r, c) && mode == "game"))
                        Gx.Icon("lock", 22, rect.center.x, rect.center.y, 150 / 255f);
                }
            // Pflanzen (zeilenweise, damit untere Reihen vorne liegen)
            float wind = 1 + (evName == "Gewitter" ? 2.6f : evName == "Regen" ? 1.2f : 0f);
            for (int r = 0; r < GRID_N; r++)
                for (int c = 0; c < GRID_N; c++)
                {
                    var tile = tiles[r, c];
                    var p = tile.plant;
                    var rect = TileRect(r, c);
                    if (p != null)
                    {
                        float bx = rect.center.x, by = rect.yMax - 14;
                        EllipseShadow(bx - 24, by - 8, 48, 14, 110);
                        var spr = PlantSprite(p);
                        float ang = 0;
                        if (!p.dead && p.Stage >= 1) ang = Mathf.Sin(t * 1.7f + p.phase) * 1.8f * wind;
                        float sc = 1;
                        if (p.pop > 0)
                        {
                            float k = p.pop / 0.45f;
                            sc = 1 + 0.22f * Mathf.Sin(k * Mathf.PI) * k;
                        }
                        var sr = new Rect(bx - TILE / 2f * sc, by - (SPRITE_H - 12) * sc, TILE * sc, SPRITE_H * sc);
                        Gx.TexRot(spr, sr, -ang, new Vector2(bx, by), WHITE);
                    }
                    if (tile.owned && tile.lightMode == 2) Gx.Tex(Art.net, rect.x + 2, rect.y + 2, TILE - 4, TILE - 4);
                    else if (tile.owned && tile.lightMode == 3) Gx.Tex(Art.sail, rect.x + 2, rect.y + 2, TILE - 4, TILE - 4);
                    if (tile.owned && tile.lightMode == 1) Gx.Tex(Art.lamp, rect.xMax - 22, rect.y - 6, 20, 40);
                }
        }

        void DrawSprinkler()
        {
            int lvl = U("sprinkler");
            if (lvl == 0) return;
            var g = SprinklerGeom(lvl);
            var jets = new float[g.n];
            for (int i = 0; i < g.n; i++) jets[i] = sprayAngle + i * Mathf.PI * 2 / g.n;
            foreach (float a in jets) if (Mathf.Sin(a - 0.35f) < 0) DrawJet(g.sx, g.sy, g.hubY, a, g.reach, g.lift);
            EllipseShadow(g.sx - 28, g.sy - 5, 56, 16, 110);
            Gx.Tex(Art.sprinklerBase[lvl], g.sx - Art.SPRINKLER_W / 2f, g.sy + 6 - Art.SPRINKLER_H, Art.SPRINKLER_W, Art.SPRINKLER_H);
            var frames = Art.sprinklerHead[lvl];
            var head = frames[(int)(sprayAngle / (Mathf.PI * 2) * frames.Length) % frames.Length];
            Gx.TexC(head, g.sx, g.hubY + 1, 60, 30, WHITE);
            foreach (float a in jets) if (Mathf.Sin(a - 0.35f) >= 0) DrawJet(g.sx, g.sy, g.hubY, a, g.reach, g.lift);
        }

        void DrawJet(float sx, float sy, float hubY, float a, float reach, float lift)
        {
            float h0 = sy - hubY;
            const int steps = 34;
            for (int k = 1; k <= steps; k++)
            {
                float tt = k / (float)steps;
                if (Mathf.Repeat(tt * 6f - t * 4f, 1f) > 0.82f) continue;
                float ang = a - tt * 0.75f;
                float d = 10 + (reach - 10) * tt;
                float z = h0 * (1 - tt) + lift * 4 * tt * (1 - tt);
                float x = sx + Mathf.Cos(ang) * d, y = sy + Mathf.Sin(ang) * d * 0.42f - z;
                int i = tt < 0.35f ? 0 : tt < 0.8f ? 1 : 2;
                float s = (i + 1) * 2 + 2;
                Gx.TexC(Art.droplets[i], x, y, s, s, WHITE);
            }
        }

        // ---------------------------------------------------------------- Zaun-Laternen (nur Optik)
        List<Vector2> lanternSpots;

        /// <summary>Fußpunkte der Laternen: oben auf den Zaunpfosten links und rechts (wie in Art.DrawFence).</summary>
        List<Vector2> LanternSpots()
        {
            if (lanternSpots != null) return lanternSpots;
            var g = GRID_RECT;
            var r = new Rect(g.x - 18, g.y - 18, g.width + 36, g.height + 36);
            int ny = Mathf.Max(1, Mathf.RoundToInt(r.height / TILE));
            lanternSpots = new List<Vector2>();
            foreach (int i in new[] { 1, 4, 7 })
            {
                if (i >= ny) continue;
                float top = (int)(r.yMin + i * r.height / ny) + 6 - 14 - 5;   // Spitze des Pfostens
                lanternSpots.Add(new Vector2(r.xMin + 1, top + 3));
                lanternSpots.Add(new Vector2(r.xMax - 1, top + 3));
            }
            return lanternSpots;
        }

        /// <summary>
        /// Nachts leuchten die Laternen: warmer Schein am Glas und ein Lichtfleck auf dem Boden.
        /// Reine Deko – Lichtwerte der Felder (TileLight) bleiben unverändert.
        /// </summary>
        float lanternOn;
        Color32 lastGrade = new Color32(255, 255, 255, 255);
        Texture2D lightMask;

        // Warmes Laternenlicht wie in der Abenddämmerung: so stark wird das beleuchtete Feld höchstens eingefärbt
        static readonly Color32 LANTERN_LIT = new Color32(250, 220, 176, 255);

        /// <summary>Wie stark die Laternen gerade leuchten (0 = Tag, 1 = Nacht) – weich, ohne Sprünge.</summary>
        static float LanternLevel(float night) => Smooth((night - 0.15f) / 0.35f);

        /// <summary>Abdunklungsfarbe für das beleuchtete Feld: nie dunkler als das warme Laternenlicht.</summary>
        static Color32 LitGrade(Color32 grade, float on)
        {
            byte Ch(byte g, byte lit) => (byte)Mathf.RoundToInt(g + (Mathf.Max(g, lit) - g) * on);
            return new Color32(Ch(grade.r, LANTERN_LIT.r), Ch(grade.g, LANTERN_LIT.g), Ch(grade.b, LANTERN_LIT.b), 255);
        }

        /// <summary>
        /// Lichtmaske über das ganze Spielbild (1/4 Auflösung, weich gefiltert):
        /// das Feld samt Zaun und ein Lichtkreis an der Pumpe.
        /// </summary>
        Texture2D LightMask()
        {
            if (lightMask != null) return lightMask;
            const int D = 4;
            int w = W / D, h = H / D;
            var px = new Color32[w * h];
            var gr = GRID_RECT;
            float inset = -34;                                     // Lichtfläche reicht etwas über den Zaun
            var pc = new Vector2(PUMP_RECT.center.x + 14, PUMP_RECT.center.y + 6);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float vx = (x + 0.5f) * D, vy = (y + 0.5f) * D;
                    float dx = Mathf.Max(gr.x - inset - vx, 0, vx - (gr.xMax + inset));
                    float dy = Mathf.Max(gr.y - inset - vy, 0, vy - (gr.yMax + inset));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 1 - Mathf.SmoothStep(0, 1, d / 70f);
                    float dp = Vector2.Distance(new Vector2(vx, vy), pc);
                    a = Mathf.Max(a, 1 - Mathf.SmoothStep(0, 1, (dp - 40) / 100f));
                    px[(h - 1 - y) * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255));
                }
            lightMask = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            lightMask.SetPixels32(px);
            lightMask.Apply(false, true);
            return lightMask;
        }

        /// <summary>Laterne an der Pumpe: kleiner Pfahl rechts neben der Pumpe.</summary>
        static Vector2 PumpLanternPos() => new Vector2(PUMP_RECT.xMax + 12, PUMP_RECT.yMax - 40);

        void DrawPumpLantern()
        {
            var p = PumpLanternPos();
            float baseY = PUMP_RECT.yMax - 6;
            EllipseShadow(p.x - 10, baseY - 4, 20, 7, 90);
            Gx.Fill(p.x - 3, p.y - 2, 6, baseY - p.y + 2, C(92, 64, 40));
            Gx.Fill(p.x - 3, p.y - 2, 2, baseY - p.y + 2, C(120, 86, 56));
            Gx.Fill(p.x - 5, p.y - 3, 10, 3, C(70, 48, 30));
            Gx.Tex(Art.lantern, p.x - Art.LANTERN_W / 2f, p.y - Art.LANTERN_H, Art.LANTERN_W, Art.LANTERN_H);
        }

        void DrawLanternLight(float night)
        {
            // Das Feld selbst wird schon beim Abdunkeln warm beleuchtet (MultiplyLit in DrawWorld);
            // hier nur noch die leuchtenden Laternen.
            float on = lanternOn = LanternLevel(night);
            if (on <= 0.01f) return;
            var pl = PumpLanternPos();
            var lamps = new List<Vector2>(LanternSpots()) { pl };
            for (int i = 0; i < lamps.Count; i++)
            {
                var p = lamps[i];
                // nur das Glas flackert ganz leicht – der Lichtschein auf dem Boden bleibt ruhig
                float flick = on * (0.95f + 0.05f * Mathf.Sin(t * 7.3f + i * 1.7f) * Mathf.Sin(t * 3.1f + i));
                float gx = p.x, gy = p.y - Art.LANTERN_H + 14;           // Mitte des Glases
                Gx.Glow(gx, gy, 46, C(255, 200, 120), 0.5f * on);
                Gx.Glow(gx, gy, 14, C(255, 236, 180), 0.8f * flick);
                // leuchtendes Glas (nach der Abdunklung gezeichnet, darum hell)
                Gx.Tex(Art.lanternGlass, p.x - Art.LANTERN_W / 2f, p.y - Art.LANTERN_H, Art.LANTERN_W, Art.LANTERN_H,
                       C(255, 224, 150), flick);
            }
        }

        /// <summary>Goldener Glücksstern: dreht sich (schmaler/breiter), schwebt, glitzert.</summary>
        void DrawLuckyStar(float cx, float cy, float size, float alpha)
        {
            if (Art.luckyStar == null) return;
            Gx.Glow(cx, cy, size * 0.85f, C(255, 200, 80), 0.32f * alpha);
            float spin = Mathf.Cos(t * 1.1f);
            float sx = 0.3f + 0.7f * Mathf.Abs(spin);
            var tint = alpha >= 1 ? WHITE : C(150, 140, 120);
            Gx.Tex(Art.luckyStar, cx - size * sx / 2, cy - size / 2, size * sx, size, tint, Mathf.Min(1, alpha + 0.4f));
            for (int i = 0; i < 4; i++)
            {
                float a = t * 0.8f + i * Mathf.PI / 2;
                float tw = 0.5f + 0.5f * Mathf.Sin(t * 4 + i * 1.9f);
                Gx.Glow(cx + Mathf.Cos(a) * size * 0.55f, cy + Mathf.Sin(a) * size * 0.3f, size * 0.07f + 2, C(255, 250, 210), 0.5f * tw * alpha);
            }
        }

        void DrawLights(float nt)
        {
            float night = 1 - nt;
            float cover = lookCover;
            DrawLanternLight(night);
            if (won && night > 0.05f)
            {
                // Glücksstern leuchtet nachts von selbst
                float sy = PUMP_RECT.y - 40 + Mathf.Sin(t * 1.6f) * 4, sx = PUMP_RECT.center.x;
                Gx.Glow(sx, sy, 60, C(255, 205, 90), 0.4f * night);
                float sw = 58 * (0.3f + 0.7f * Mathf.Abs(Mathf.Cos(t * 1.1f)));
                Gx.Tex(Art.luckyStar, sx - sw / 2, sy - 29, sw, 58, WHITE, 0.75f * night);
            }
            if (night > 0.05f)
            {
                foreach (var s in stars)
                {
                    float b = night * (1 - cover * 0.9f) * (0.6f + 0.4f * Mathf.Sin(t * 2 + s.z));
                    if (b > 0.05f)
                    {
                        int v = (int)(255 * b);
                        Gx.Circle(s.x, s.y, s.w, C(v, v, Mathf.Min(255, v + 20)));
                    }
                }
                float h = Hour();
                float tm = Mathf.Repeat(h - 20, 24) / 10;
                if (tm >= 0 && tm <= 1)
                {
                    float mx = 40 + tm * (W - 80), my = 116 - Mathf.Sin(Mathf.PI * tm) * 96;
                    Gx.Glow(mx, my, 50, C(150, 160, 220), 0.5f * night);
                    Gx.Icon("moon", 40, mx, my, Mathf.Min(1, night * 1.5f));
                }
            }
            for (int r = 0; r < GRID_N; r++)
                for (int c = 0; c < GRID_N; c++)
                {
                    var tile = tiles[r, c];
                    var rect = TileRect(r, c);
                    if (tile.anim > 0) Gx.Glow(rect.center.x, rect.center.y, 60, C(255, 210, 90), tile.anim * 0.8f);
                    if (!tile.owned) continue;
                    // Lampenschein; wenn die Laternen das Feld schon erhellen, schwächer (sonst überstrahlt es)
                    if (tile.lightMode == 1) Gx.Glow(rect.xMax - 12, rect.y + 4, 80, C(255, 200, 110), (0.22f + 0.5f * night) * (1 - 0.7f * lanternOn));
                    var p = tile.plant;
                    if (p == null || p.dead) continue;
                    if (p.mutations.Count > 0)
                        Gx.Glow(rect.center.x, rect.yMax - 34, 40, MutColor(p.mutations[p.mutations.Count - 1], t), 0.28f + 0.1f * Mathf.Sin(t * 3 + p.phase));
                    if (PLANTS[p.kind].id == "mondblume" && p.Stage >= 3)
                        Gx.Glow(rect.center.x, rect.yMax - 58, 34, C(170, 150, 255), 0.18f + 0.45f * night);
                    if (PLANTS[p.kind].id == "sternorchidee" && p.Stage >= 3)
                    {
                        float tw = 0.5f + 0.5f * Mathf.Sin(t * 2.2f + p.phase);
                        Gx.Glow(rect.center.x - 2, rect.yMax - 60, 30, C(255, 140, 210), 0.14f + 0.12f * tw + 0.25f * night);
                        Gx.Glow(rect.center.x + 8 * Mathf.Sin(t * 0.9f + p.phase), rect.yMax - 70 + 4 * Mathf.Cos(t * 1.3f), 8, C(255, 230, 140), 0.3f + 0.4f * tw);
                    }
                }
            if (night > 0.4f && evName != "Regen" && evName != "Gewitter" && evName != "Frost")
                foreach (var ff in fireflies)
                {
                    float b = (0.5f + 0.5f * Mathf.Sin(t * 3 + ff.z * 5)) * (night - 0.4f) / 0.6f;
                    if (b > 0.1f) Gx.Glow(ff.x, ff.y, 12, C(220, 255, 120), b);
                }
            if (bolt != null)
            {
                float k = bolt.life / 0.4f;
                var all = new List<List<Vector2>> { bolt.main };
                all.AddRange(bolt.forks);
                foreach (var pts in all)
                    for (int i = 0; i < pts.Count; i += 2)
                        Gx.Glow(pts[i].x, pts[i].y, 26, C(170, 170, 255), 0.5f * k);
                Gx.Lines(bolt.main, 5, C(220, 220, 255));
                Gx.Lines(bolt.main, 2, C(255, 255, 255));
                foreach (var f in bolt.forks) Gx.Lines(f, 2, C(220, 220, 255));
            }
        }

        void DrawWeatherParticles()
        {
            foreach (var d in drops) Gx.Tex(Art.streak, d.x - 3.5f, d.y - 0.5f, 5, 16, C(196, 210, 236));
            foreach (var f in flakes) Gx.Circle(f.x, f.y, 2, C(250, 252, 255));
            if (evName == "Heuschrecken")
                foreach (var l in locusts)
                {
                    float ang = l.x + t * l.z;
                    float x = swarm.x + Mathf.Cos(ang) * l.y;
                    float y = swarm.y + Mathf.Sin(ang * 1.3f) * l.y * 0.6f;
                    Ellipse(x - 5, y - 2, 10, 5, C(40, 50, 20));
                    Ellipse(x - 4, y - 2, 8, 4, C(120, 160, 60));
                    float wy = Mathf.Sin(t * 40 + l.x) * 3;
                    Gx.Line(new Vector2(x - 1, y - 1), new Vector2(x - 5, y - 4 + wy), 1, C(200, 220, 160));
                    Gx.Line(new Vector2(x + 1, y - 1), new Vector2(x + 3, y - 5 + wy), 1, C(200, 220, 160));
                }
            if (Daylight() > 0.3f && (evName == null || evName == "Sonniger Tag" || evName == "Regenbogen"))
                foreach (var (b, col) in butterflies)
                {
                    float x = b.x, y = b.y;
                    float f = Mathf.Abs(Mathf.Sin(t * 12 + b.z));
                    float ww = 6 * f + 1;
                    Ellipse(x - ww, y - 5, ww, 8, col);
                    Ellipse(x, y - 5, ww, 8, col);
                    Gx.Fill(x - 0.5f, y - 3, 1, 6, C(40, 30, 30));
                }
        }

        void DrawParticles()
        {
            foreach (var p in parts)
            {
                float f = p.life / p.max;
                float x = p.x, y = p.y;
                switch (p.kind)
                {
                    case PK.Dot:
                        Gx.Circle(x, y, Mathf.Max(1, p.size * (0.4f + 0.6f * f)), p.col);
                        break;
                    case PK.Drop:
                        Gx.Fill(x - 1, y, 2, 5, p.col);
                        break;
                    case PK.Spark:
                    case PK.Rocket:
                    {
                        float rr = Mathf.Max(3, p.size * 3);
                        Gx.Glow(x, y, rr, p.col, Mathf.Min(1, f * 1.4f));
                        if (p.size >= 2.5f && f > 0.3f)
                        {
                            float L = (int)(p.size * 1.8f * f);
                            Gx.Fill(x - L, y - 0.5f, 2 * L + 1, 1, C(255, 255, 240));
                            Gx.Fill(x - 0.5f, y - L, 1, 2 * L + 1, C(255, 255, 240));
                        }
                        break;
                    }
                    case PK.Leaf:
                    {
                        float L = p.size * 1.4f, Wd = p.size * 0.6f;
                        var rc = new Rect(x - L, y - Wd, 2 * L, 2 * Wd);
                        float deg = p.rot * Mathf.Rad2Deg;
                        Gx.TexRot(Art.leafEdge, rc, deg, new Vector2(x, y), Shade(p.col, 0.6f));
                        Gx.TexRot(Art.leafFill, rc, deg, new Vector2(x, y), p.col);
                        break;
                    }
                    case PK.Ring:
                    {
                        float rr = 2 + p.size * (1 - f);
                        Gx.Tex(Art.ring, x - rr, y - rr / 2, rr * 2, rr, p.col);
                        break;
                    }
                    case PK.Smoke:
                        Gx.Circle(x, y, Mathf.Max(1, p.size * (1.6f - f)), C(100, 100, 100), 120 * f / 255f);
                        break;
                    case PK.Seed:
                    {
                        float dx = Mathf.Cos(p.rot) * 1.5f, dy = Mathf.Sin(p.rot) * 1.5f;
                        Gx.Line(new Vector2(x - dx + 1, y - dy + 1), new Vector2(x + dx + 1, y + dy + 1), 3, Shade(p.col, 0.55f));
                        Gx.Line(new Vector2(x - dx, y - dy), new Vector2(x + dx, y + dy), 3, p.col);
                        break;
                    }
                }
            }
        }

        // ================================================================ Anzeigen auf dem Feld
        void DrawFieldUi()
        {
            bool hover = mode == "game" && !showHelp && TileAt(mouse, out _, out _);
            TileAt(mouse, out int hr, out int hc);
            int cost = TileCost();
            for (int r = 0; r < GRID_N; r++)
                for (int c = 0; c < GRID_N; c++)
                {
                    var tile = tiles[r, c];
                    var rect = TileRect(r, c);
                    if (!tile.owned)
                    {
                        if (tool == T_BUY && AdjacentOwned(r, c) && mode == "game")
                        {
                            bool ok = money >= cost;
                            var col = ok ? C_GOLD : C_BAD;
                            float pul = 0.5f + 0.5f * Mathf.Sin(t * 4);
                            Gx.RoundBorder(Gx.Inflate(rect, -4, -4), Mix(col, WHITE, pul * 0.4f), 2, 9);
                            var badge = Gx.CenterRect(rect.center, 62, 24);
                            Card(badge, C(60, 46, 30), C(36, 28, 20), col, 12, 235, false);
                            Gx.Icon("coin", 16, badge.x + 12, badge.center.y);
                            string label = cost < 10000 ? $"{cost}" : $"{cost / 1000}k";
                            Gx.Text(label, "sb", col, badge.x + 22, badge.center.y, Anchor.MidLeft);
                        }
                        continue;
                    }
                    var p = tile.plant;
                    if (p == null || p.dead) continue;
                    float bob = Mathf.Sin(t * 3 + p.phase) * 2;
                    if (!p.Ripe)
                    {
                        Gx.Round(new Rect(rect.x + 11, rect.yMax - 14, TILE - 22, 11), C(16, 12, 8), 5, 170 / 255f);
                        var wc = p.water > 25 ? C_BLUE : p.water > 0 ? C(255, 160, 80) : C_BAD;
                        Bar(new Rect(rect.x + 13, rect.yMax - 12, TILE - 26, 3), p.water / 100, wc, null, C(40, 34, 30));
                        Bar(new Rect(rect.x + 13, rect.yMax - 7, TILE - 26, 3), p.growth, C(130, 230, 90), null, C(40, 34, 30));
                        if (p.water < 25)
                        {
                            bool blink = p.water <= 0 && (int)(t * 4) % 2 == 1;
                            Gx.Icon("drop", 18, rect.x + 13, rect.y + 12 + bob, blink ? C(255, 150, 140) : WHITE);
                        }
                        float lf = LightFactor(PLANTS[p.kind].light, TileLight(tile), out _);
                        if (lf < 1)
                        {
                            var ring = lf > 0.3f ? C_GOLD : C_BAD;
                            float cx = rect.xMax - 12, cy = rect.y + 12;
                            Gx.Circle(cx, cy, 10, C(20, 14, 10));
                            Gx.CircleRing(cx, cy, 10, ring, 2);
                            Gx.Icon(LIGHT_ICONS[PLANTS[p.kind].light], 14, cx, cy);
                        }
                    }
                    for (int i = 0; i < p.mutations.Count; i++)
                    {
                        var cc = MutColor(p.mutations[i], t + i);
                        Gx.Circle(rect.x + 9 + i * 9, rect.yMax - 22, 4, C(20, 14, 10));
                        Gx.Circle(rect.x + 9 + i * 9, rect.yMax - 22, 3, cc);
                    }
                }
            if (hover)
            {
                if (tool == T_WATER && tiles[hr, hc].owned)
                    foreach (var rc in WaterArea(hr, hc))
                        if (tiles[rc.x, rc.y].owned)
                            Gx.RoundBorder(Gx.Inflate(TileRect(rc.x, rc.y), -6, -6), C(130, 200, 255), 2, 8);
                Gx.RoundBorder(Gx.Inflate(TileRect(hr, hc), -2, -2), WHITE, 2, 10);
                if (tool == T_LIGHT && U("licht") > 0 && tiles[hr, hc].owned)
                {
                    var ch = LIGHT_CHOICES.First(l => l.mode == lightChoice);
                    Gx.Icon(ch.icon, 20, mouse.x + 24, mouse.y + 22);
                    Gx.Text(ch.label, "xs", C_GOLD, mouse.x + 38, mouse.y + 22, Anchor.MidLeft);
                }
            }
            if (tool == T_LIGHT && mode == "game")
            {
                var rects = LightChoiceRects();
                float top = rects[0].rc.y - 30;
                var box = new Rect(rects[0].rc.x - 6, top - 6, rects[0].rc.width + 12, rects[rects.Count - 1].rc.yMax - top + 12);
                Card(box, C(58, 46, 34), C(36, 28, 20), C(170, 130, 80), 12, 230);
                Gx.Text("Licht (Rad/5)", "xs", C_GOLD, box.center.x, top + 12, Anchor.Center);
                bool has = U("licht") > 0;
                foreach (var (rc, m, lab, ic) in rects)
                {
                    bool sel = m == lightChoice;
                    bool hov = rc.Contains(mouse);
                    if (sel) Card(rc, C(255, 214, 96), C(196, 138, 40), C(255, 240, 170), 10, 255);
                    else Card(rc, hov ? C(96, 76, 56) : C(74, 58, 42), C(52, 40, 30), C(150, 115, 72), 10, 240);
                    Gx.Icon(ic, 24, rc.x + 20, rc.center.y);
                    Gx.Text(lab, "xs", sel ? C(60, 36, 10) : C_TEXT, rc.x + 36, rc.center.y, Anchor.MidLeft, !sel);
                    if (!has || (m == 3 && U("segel") == 0)) Gx.Icon("lock", 16, rc.xMax - 12, rc.y + 12);
                }
            }
            var pr = PUMP_RECT;
            if (mode == "game")
            {
                bool empty = can < 1;
                if (pumpHint > 0 || empty)
                {
                    Gx.Glow(pr.center.x, pr.center.y, 70, C(110, 170, 255), 0.25f + 0.15f * Mathf.Sin(t * 5));
                    float bob = Mathf.Abs(Mathf.Sin(t * 4)) * 8;
                    Gx.Icon("drop", 24, pr.center.x, pr.y - 14 - bob);
                }
                if (pr.Contains(mouse) && !showHelp) Gx.RoundBorder(Gx.Inflate(pr, 6, 6), WHITE, 2, 12);
                var gauge = new Rect(pr.x + 4, pr.yMax + 8, pr.width - 8, 22);
                Card(gauge, C(40, 34, 28), C(26, 22, 18), C(110, 150, 200), 8, 225, false);
                Bar(new Rect(gauge.x + 6, gauge.y + 7, gauge.width - 12, 8), can / canMax, empty ? C_BAD : C_BLUE);
                Gx.Text("Pumpe", "sb", C_TEXT, pr.center.x, gauge.yMax + 11, Anchor.Center);
            }
        }

        void DrawCanCursor()
        {
            if (mode != "game" || showHelp || tool != T_WATER) return;
            if (!TileAt(mouse, out _, out _) && canTilt < 0.05f) return;
            float tilt = canTilt;
            float ang = 14 + 46 * tilt;
            var c = CanCenter(mouse.x, mouse.y, tilt);
            var img = Art.Icon("can", Mathf.RoundToInt(64 * Gx.S));
            Gx.TexRot(img, Gx.CenterRect(c, 64, 64), ang, c, WHITE);
            var bar = new Rect((int)c.x - 26, (int)c.y - 54, 56, 10);
            var plate = new Rect(bar.x - 24, bar.y - 7, bar.width + 74, bar.height + 14);
            Card(plate, C(52, 42, 34), C(30, 24, 19), C(150, 116, 72), 11, 225);
            WaterGauge(bar);
            Gx.Icon("drop", 18, bar.x - 11, bar.center.y);
            string txt = can.ToString("0.0", CultureInfo.InvariantCulture).TrimEnd('0').TrimEnd('.') + $"/{canMax}";
            Gx.Text(txt, "xs", can < 1 ? C_BAD : C(170, 215, 255), bar.xMax + 6, bar.center.y, Anchor.MidLeft);
        }

        /// <summary>Wasserstand der Gießkanne: Kapsel mit Rahmen, blaues Wasser mit Glanz und Welle, ein Strich je Füllung.</summary>
        void WaterGauge(Rect rect, bool vertical = false)
        {
            float frac = Mathf.Clamp01(can / canMax);
            bool low = can < 1;
            var col = low ? C_BAD : C(64, 156, 250);
            float rad = Mathf.Min(rect.width, rect.height) / 2;
            var frame = low && Mathf.Sin(t * 8) > 0 ? C(200, 70, 60) : C(16, 24, 36);
            Gx.Round(Gx.Inflate(rect, 4, 4), frame, rad + 2);
            Gx.Round(rect, C(34, 44, 60), rad);
            if (frac > 0)
            {
                float n = Mathf.Max(1, (vertical ? rect.height : rect.width) * frac);
                Rect fill = vertical
                    ? new Rect(rect.x, rect.yMax - Mathf.Max(rect.width, n), rect.width, Mathf.Max(rect.width, n))
                    : new Rect(rect.x, rect.y, Mathf.Max(rect.height, n), rect.height);
                Gx.Round(fill, WHITE, rad, 1, Art.Gradient(Shade(col, 1.3f), Shade(col, 0.72f)));
                float wave = Mathf.Round(Mathf.Sin(t * 5) * 1.2f);
                if (vertical && frac < 1)
                    Gx.Line(new Vector2(fill.x + 1, fill.y + wave + 1), new Vector2(fill.xMax - 2, fill.y - wave + 1), 1, Shade(col, 1.6f));
                else if (!vertical && frac < 1)
                    Gx.Line(new Vector2(fill.xMax - 2 + wave, fill.y + 2), new Vector2(fill.xMax - 2 - wave, fill.yMax - 3), 1, Shade(col, 1.6f));
                if (vertical) Gx.Fill(fill.x + 1, fill.y + rad, 1, fill.height - 2 * rad, Shade(col, 1.7f));
                else Gx.Fill(fill.x + rad, fill.y + 1, fill.width - 2 * rad, 1, Shade(col, 1.7f));
            }
            int units = canMax;
            if (units > 1 && units <= 12)
                for (int i = 1; i < units; i++)
                {
                    if (vertical) Gx.Fill(rect.x + 1, rect.yMax - rect.height * i / units, rect.width - 2, 1, C(16, 24, 36));
                    else Gx.Fill(rect.x + rect.width * i / units, rect.y + 1, 1, rect.height - 2, C(16, 24, 36));
                }
        }

        void DrawBagCursor()
        {
            if (mode != "game" || showHelp || tool != T_SOW) return;
            if (sowTimer <= 0 && bagTilt < 0.05f) return;
            var (c, ang) = BagPose(mouse.x, mouse.y);
            var img = Art.Icon("sowbag", Mathf.RoundToInt(BAG_SIZE * Gx.S));
            Gx.TexRot(img, Gx.CenterRect(c, BAG_SIZE, BAG_SIZE), -ang, c, WHITE);
        }

        void DrawHoeCursor()
        {
            if (mode != "game" || showHelp || tool != T_HOE || hoeSwing <= 0) return;
            const float S = 56f, k = S / 32f;
            float u = 1 - hoeSwing;
            float ang = HoeAngle(u);
            // Griffende (Symbol-Punkt 7/29) als Drehpunkt; beim Aufschlag liegt die Klinge am Mauszeiger
            var grip = new Vector2(mouse.x - 40, mouse.y + 16);
            var rect = new Rect(grip.x - 7 * k, grip.y - 29 * k, S, S);
            var img = Art.Icon("hoe", Mathf.RoundToInt(S * Gx.S));
            Gx.TexRot(img, rect, ang, grip, WHITE);
            if (u > HOE_HIT - 0.06f && u < HOE_HIT + 0.12f)
            {
                float f = 1 - Mathf.Abs(u - HOE_HIT) / 0.12f;
                Gx.Glow(mouse.x, mouse.y + 6, 22, C(255, 240, 200), 0.35f * f);
            }
        }

        void DrawFertCursor()
        {
            if (mode != "game" || showHelp || tool != T_FERT || fertTimer <= 0) return;
            float ang = FertAngle();
            var c = new Vector2(mouse.x + 22, mouse.y - 30);
            var img = Art.Icon("fert", Mathf.RoundToInt(42 * Gx.S));
            Gx.TexRot(img, Gx.CenterRect(c, 42, 42), -ang, c, WHITE);
        }

        void DrawSickleCursor()
        {
            if (mode != "game" || showHelp || tool != T_HARVEST || swing <= 0) return;
            float u = 1 - swing;
            float wob = Mathf.Sin(t * 2.2f) * 3;
            float ang = SickleAngle(u) + wob;
            float px = mouse.x - 30, py = mouse.y + 18;
            float a = ang * Mathf.Deg2Rad;
            var gp = SICKLE_GRIP;
            var center = new Vector2(px - (gp.x * Mathf.Cos(a) - gp.y * Mathf.Sin(a)), py - (gp.x * Mathf.Sin(a) + gp.y * Mathf.Cos(a)));
            // Schwung-Bogen entlang der Bahn der Klingenspitze
            if (u < 0.45f)
            {
                float now = SickleAngle(u), back = SickleAngle(Mathf.Max(0, u - 0.25f));
                if (now - back >= 3)
                {
                    float strength = 1 - u / 0.45f;
                    float tip = SICKLE_TIP + wob * Mathf.Deg2Rad;
                    float R = SICKLE_REACH + 5;
                    const int n = 26;
                    for (int i = 0; i <= n; i++)
                    {
                        float f = i / (float)n;
                        float aa = tip + (back + (now - back) * f) * Mathf.Deg2Rad;
                        float half = 7 * Mathf.Pow(f, 1.1f) * Mathf.Min(1, (1 - f) * 8);
                        if (half < 0.3f) continue;
                        Gx.Circle(px + Mathf.Cos(aa) * R, py + Mathf.Sin(aa) * R, half, C(255, 255, 240), 0.45f * Mathf.Pow(f, 1.2f) * strength);
                    }
                }
            }
            var img = Art.Icon("sickle", Mathf.RoundToInt(SICKLE_SIZE * Gx.S));
            Gx.TexRot(img, Gx.CenterRect(center, SICKLE_SIZE, SICKLE_SIZE), ang, center, WHITE);
        }

        // ================================================================ Oberfläche
        Rect HudBox(float x, float w)
        {
            var b = new Rect(x, 10, w, 76);
            Card(b, C(64, 50, 38), C(40, 31, 24), C(160, 124, 76), 14, 225);
            return b;
        }

        void DrawHud()
        {
            // Geld (die Münze pulsiert, wenn Geld dazukommt)
            var b = HudBox(16, 206);
            float sc = 1 + 0.15f * moneyPulse;
            Gx.Icon("coin", 42 * sc, b.x + 34, b.center.y);
            Gx.Text("Geld", "xs", C_DIM, b.x + 64, b.y + 12);
            Gx.Text(FmtMoney(moneyDisp), "l", C_GOLD, b.x + 64, b.y + 30);
            // Level mit XP-Balken (der Stern wackelt beim Aufstieg)
            b = HudBox(232, 214);
            sc = 1 + 0.3f * Mathf.Sin(levelPulse * Mathf.PI);
            float rot = Mathf.Sin(levelPulse * 12) * 10 * levelPulse;
            var star = Art.Icon("star", Mathf.RoundToInt(50 * sc * Gx.S));
            var sp = new Vector2(b.x + 36, b.center.y);
            Gx.TexRot(star, Gx.CenterRect(sp, 50 * sc, 50 * sc), -rot, sp, WHITE);
            Gx.Text(level.ToString(), "m", C(90, 60, 10), b.x + 36, b.center.y + 2, Anchor.Center, false);
            Gx.Text($"Level {level}", "m", C_TEXT, b.x + 70, b.y + 12);
            int need = XpNeed(level);
            Bar(new Rect(b.x + 70, b.y + 42, b.width - 86, 12), xp / (float)need, C(110, 190, 255));
            Gx.Text($"{xp} / {need} XP", "xs", C_DIM, b.x + 70, b.y + 56);
            // Tag, Uhrzeit und aktuelles Licht
            b = HudBox(456, 216);
            float h = Hour();
            Gx.Icon(h >= 6 && h <= 20 ? "sun" : "moon", 42, b.x + 34, b.center.y);
            Gx.Text($"Tag {day}", "xs", C_DIM, b.x + 64, b.y + 10);
            Gx.Text($"{(int)h:00}:{(int)(h % 1 * 60):00} Uhr", "m", C_TEXT, b.x + 64, b.y + 24);
            float L = AmbientLight();
            Bar(new Rect(b.x + 64, b.y + 52, 100, 10), L / 100, C(255, 214, 90));
            Gx.Text($"{(int)L}", "xs", C_DIM, b.x + 170, b.y + 49);
            // Wetter: laufendes Ereignis mit Restzeit-Balken oder "Ruhiges Wetter"
            b = HudBox(682, W - 698);
            if (evName != null)
            {
                var ev = EVENTS[evName];
                Gx.Icon(ev.icon, 50, b.x + 38, b.center.y);
                Gx.Text(evName, "l", ev.color, b.x + 72, b.y + 6);
                Gx.Text(ev.desc, "xs", C_TEXT, b.x + 72, b.y + 38);
                Bar(new Rect(b.x + 72, b.y + 58, b.width - 200, 7), eventLeft / EVENT_DURATION, ev.color);
            }
            else
            {
                Gx.Icon(h >= 6 && h <= 20 ? "calm" : "moon", 50, b.x + 38, b.center.y);
                Gx.Text("Ruhiges Wetter", "l", C_TEXT, b.x + 72, b.y + 8);
                Gx.Text("Alle 2 Minuten passiert ein Zufallsereignis", "xs", C_DIM, b.x + 72, b.y + 44);
            }
            // Countdown-Ring bis zum nächsten Ereignis (während der Pause blau mit Pause-Zeichen)
            float cx = b.xMax - 48, cy = b.center.y;
            float frac = 1 - eventTimer / EventInterval();
            float hold = EventHold();
            var ring = hold > 0 ? C(120, 180, 255) : C_GOLD;
            Gx.Circle(cx, cy, 30, C(28, 22, 18));
            Gx.CircleRing(cx, cy, 28, C(80, 66, 50), 5);
            if (frac > 0.002f)
            {
                int n = Mathf.Max(2, Mathf.CeilToInt(90 * frac));
                for (int i = 0; i <= n; i++)
                {
                    float a = Mathf.PI / 2 + Mathf.PI * 2 * frac * i / n;
                    Gx.Circle(cx + Mathf.Cos(a) * 25.5f, cy - Mathf.Sin(a) * 25.5f, 2.6f, ring);
                }
            }
            int nxt = (int)eventTimer;
            if (hold > 0)
            {
                foreach (float dx in new float[] { -5, 2 }) Gx.Round(new Rect(cx + dx, cy - 17, 3, 9), ring, 1);
                Gx.Text($"{nxt / 60}:{nxt % 60:00}", "sb", ring, cx, cy + 5, Anchor.Center);
                Gx.Text("Timer pausiert", "xs", ring, cx - 40, b.y + 30, Anchor.TopRight);
                Gx.Text($"noch {(int)hold + 1} s", "xs", C_DIM, cx - 40, b.y + 44, Anchor.TopRight);
            }
            else
            {
                Gx.Text($"{nxt / 60}:{nxt % 60:00}", "sb", C_GOLD, cx, cy, Anchor.Center);
                Gx.Text("nächstes", "xs", C_DIM, cx - 40, b.y + 30, Anchor.TopRight);
                Gx.Text("Ereignis", "xs", C_DIM, cx - 40, b.y + 44, Anchor.TopRight);
            }
        }

        void DrawToolbar()
        {
            var tools = ToolRects();
            for (int i = 0; i < tools.Length; i++)
            {
                var rc = tools[i];
                bool active = tool == i;
                bool hov = rc.Contains(mouse);
                bool locked = i == T_LIGHT && U("licht") == 0;
                if (active)
                {
                    Gx.Glow(rc.center.x, rc.center.y, 60, C(255, 190, 80), 0.25f);
                    Card(rc, C(128, 98, 58), C(88, 66, 40), C_GOLD, 14, 245);
                }
                else if (hov) Card(rc, C(90, 72, 52), C(60, 46, 34), C(180, 140, 90), 14, 240);
                else Card(rc, C(70, 55, 42), C(46, 36, 28), C(140, 108, 70), 14, 235);
                float lift = active ? -2 - 2.5f * Mathf.Abs(Mathf.Sin(t * 3.2f)) : hov ? -1.5f : 0;
                if (active) Gx.Glow(rc.center.x, rc.y + 21, 26, C(255, 220, 140), 0.18f);
                Gx.Icon(TOOLS[i].icon, active ? 35 : 32, rc.center.x, rc.y + 21 + lift, locked ? 90 / 255f : 1f);
                if (i == T_SOW)
                {
                    float hgt = 23, w = TILE * hgt / SPRITE_H;
                    SeedIcon(seed, hgt, rc.xMax - w / 2 - 4, rc.y + 4 + hgt / 2);
                }
                if (i == T_WATER) WaterGauge(new Rect(rc.xMax - 12, rc.y + 9, 7, 30), true);
                if (locked) Gx.Icon("lock", 16, rc.xMax - 12, rc.y + 12);
                Gx.Text(TOOLS[i].name, "sb", active ? C_GOLD : locked ? C_DIM : C_TEXT, rc.center.x, rc.yMax - 13, Anchor.Center);
                Gx.Circle(rc.x + 11, rc.y + 11, 8, C(20, 14, 10), 0.75f);
                Gx.CircleRing(rc.x + 11, rc.y + 11, 8, active ? C_GOLD : C(120, 96, 66), 1);
                Gx.Text((i + 1).ToString(), "xs", active ? C_GOLD : C_DIM, rc.x + 11, rc.y + 11, Anchor.Center, false);
            }
        }

        void DrawPanelBg()
        {
            var r = new Rect(PANEL_X, PANEL_Y, PANEL_W, PANEL_H);
            Gx.Round(r, WHITE, 16, 1, Art.Gradient(C(74, 57, 42), C(48, 37, 28)));
            if (panelGrain == null)
            {
                var rnd = new System.Random(5);
                panelGrain = new List<Vector4>();
                for (int y = 0; y < PANEL_H; y += 34)
                    for (int k = 0; k < 5; k++)
                    {
                        int x = rnd.Next(PANEL_W);
                        int yy = y + 8 + rnd.Next(16);
                        panelGrain.Add(new Vector4(x, yy, rnd.Next(30, 121), 0));
                    }
            }
            for (int y = 0; y < PANEL_H; y += 34)
            {
                if (y > 0 && y < PANEL_H - 6)
                {
                    Gx.Fill(PANEL_X + 3, PANEL_Y + y, PANEL_W - 6, 2, C(40, 30, 22));
                    Gx.Fill(PANEL_X + 3, PANEL_Y + y + 2, PANEL_W - 6, 1, C(92, 72, 52));
                }
            }
            foreach (var g in panelGrain)
            {
                float x0 = PANEL_X + g.x, x1 = Mathf.Min(PANEL_X + PANEL_W - 4, x0 + g.z);
                if (x1 > x0 && g.y < PANEL_H - 4) Gx.Fill(x0, PANEL_Y + g.y, x1 - x0, 1, C(60, 46, 34));
            }
            Gx.RoundBorder(r, C(160, 124, 78), 3, 16);
            Gx.RoundBorder(Gx.Inflate(r, -6, -6), C(40, 30, 22), 1, 14);
        }

        void DrawPanel()
        {
            Gx.SoftShadow(new Rect(PANEL_X, PANEL_Y, PANEL_W, PANEL_H), 16, 90, 10, 6);
            DrawPanelBg();
            var tabs = TabRects();
            int invN = inventory.Values.Sum();
            for (int i = 0; i < tabs.Length; i++)
            {
                var rc = tabs[i];
                bool act = tab == i;
                bool hov = rc.Contains(mouse);
                if (act)
                {
                    Gx.Glow(rc.center.x, rc.center.y, rc.width * 0.55f, C(255, 200, 100), 0.16f);
                    Card(rc, C(150, 114, 66), C(98, 74, 46), C_GOLD, 12, 250, false);
                    Gx.Round(new Rect(rc.x + 16, rc.yMax - 5, rc.width - 32, 3), C(255, 226, 130), 1.5f);
                }
                else Card(rc, hov ? C(82, 64, 48) : C(64, 50, 38), hov ? C(54, 42, 32) : C(44, 34, 26), C(120, 94, 62), 12, 240, false);
                var (name, ic) = TABS[i];
                string label = i == TAB_INV ? $"{name} ({invN})" : i == TAB_SKILLS && skillPoints > 0 ? $"{name} ({skillPoints})" : name;
                if (tabPulse[i] > 0) Gx.Glow(rc.center.x, rc.center.y, 50, C(255, 220, 120), tabPulse[i] * 0.6f);
                float tw = Gx.TextSize(label, "sb").x;
                float x0 = rc.center.x - (tw + 26) / 2;
                Gx.Icon(ic, 22, x0 + 11, rc.center.y);
                Gx.Text(label, "sb", act ? C_TEXT : C_DIM, x0 + 26, rc.center.y, Anchor.MidLeft);
            }
            if (GoalsDone() && !won && (int)(t * 2) % 2 == 1)
                Gx.Circle(tabs[TAB_GOALS].xMax - 8, tabs[TAB_GOALS].y + 8, 5, C_BAD);
            switch (tab)
            {
                case TAB_SEEDS: DrawTabSeeds(); break;
                case TAB_SKILLS: DrawTabSkills(); break;
                case TAB_INV: DrawTabInventory(); break;
                case TAB_SHOP: DrawTabShop(); break;
                default: DrawTabGoals(); break;
            }
            float logTop = PANEL_Y + PANEL_H - 112;
            Gx.Fill(PANEL_X + 14, logTop - 8, PANEL_W - 28, 1, C(150, 116, 72));
            int start = Math.Max(0, log.Count - 5);
            int cnt = log.Count - start;
            for (int i = 0; i < cnt; i++)
            {
                var (txt, col) = log[start + i];
                float a = 120 + (int)(135f * (i + 1) / cnt);
                Gx.Text(txt.Length > 80 ? txt.Substring(0, 80) : txt, "xs", col, PANEL_X + 18, logTop + i * 20, Anchor.TopLeft, true, a);
            }
        }

        void RowCard(Rect rc, string state)
        {
            var (top, bot) = state == "sel" ? C_ROW_SEL : state == "hov" ? C_ROW_HOVER : C_ROW;
            var border = state == "sel" ? C_GOLD : C(118, 92, 60);
            Card(rc, top, bot, border, 10, 245, false);
        }

        void DrawTabSeeds()
        {
            if (S("autosaat"))
            {
                // Schalter für den Auto-Saat-Skill
                var ar = AutoSowRect();
                bool ah = ar.Contains(mouse);
                Card(ar, ah ? C(100, 80, 56) : C(84, 66, 48), C(60, 46, 34), autoSowOn ? C_GOOD : C(130, 100, 64), 10, 245, false);
                Gx.Icon("sowbag", 24, ar.x + 20, ar.center.y);
                Gx.Text("Auto-Saat", "sb", C_TEXT, ar.x + 38, ar.center.y, Anchor.MidLeft);
                Gx.Text("nach der Ernte automatisch neu säen", "xs", C_DIM, ar.x + 130, ar.center.y, Anchor.MidLeft);
                var sw = new Rect(ar.xMax - 70, ar.y + 6, 60, 24);
                Gx.Round(sw, autoSowOn ? C(90, 180, 80) : C(70, 58, 46), 12);
                float kx = autoSowOn ? sw.xMax - 12 : sw.x + 12;
                Gx.Circle(kx, sw.center.y, 9, C(245, 238, 220));
                Gx.Text(autoSowOn ? "AN" : "AUS", "xs", autoSowOn ? C(30, 60, 20) : C_DIM, autoSowOn ? sw.x + 18 : sw.xMax - 20, sw.center.y, Anchor.Center, false);
            }
            var rows = SeedRows();
            var view = SeedListRect();
            bool inView = view.Contains(mouse);
            Gx.BeginClip(Gx.Inflate(view, 8, 6));
            for (int i = 0; i < rows.Length; i++)
            {
                var rc = rows[i];
                if (rc.yMax < view.y - 4 || rc.y > view.yMax + 4) continue;
                var pl = PLANTS[i];
                bool locked = level < pl.level;
                bool buyable = !locked && !unlockedPlants.Contains(i);
                string st = seed == i && !buyable ? "sel" : inView && rc.Contains(mouse) && !locked ? "hov" : "";
                RowCard(rc, st);
                SeedIcon(i, 46, rc.x + 28, rc.center.y, locked ? C(60, 60, 60) : buyable ? C(150, 150, 150) : WHITE);
                if (locked)
                {
                    Gx.Icon("lock", 20, rc.x + 28, rc.center.y);
                    Gx.Text(pl.name, "m", C_DIM, rc.x + 58, rc.y + 3);
                    Gx.Text($"Freischaltung ab Level {pl.level}", "xs", C_BAD, rc.x + 58, rc.y + 26);
                    continue;
                }
                if (buyable)
                {
                    // Level erreicht: mit Geld freischalten
                    Gx.Icon("lock", 18, rc.x + 40, rc.y + 34);
                    Gx.Text(pl.name, "m", C_TEXT, rc.x + 58, rc.y + 2);
                    Gx.Text($"{pl.light}  ·  {pl.time}s  ·  Verkauf {(int)Math.Round(PlantValue(i))} $", "xs", C_DIM, rc.x + 58, rc.y + 26);
                    var ub = new Rect(rc.xMax - 150, rc.y + 7, 140, 32);
                    if (!PrevUnlocked(i))
                    {
                        // nicht überspringen: erst die vorige Sorte freischalten
                        Card(ub, C(70, 56, 44), C(52, 40, 30), C(110, 86, 62), 10, 235, false);
                        Gx.Text($"Erst {PLANTS[i - 1].name}", "xs", C_DIM, ub.center.x, ub.center.y, Anchor.Center);
                        continue;
                    }
                    int ucost = UnlockPrice(i);
                    bool afford = money >= ucost;
                    bool uh = inView && ub.Contains(mouse);
                    if (afford) Card(ub, uh ? C(255, 214, 96) : C(240, 194, 70), C(196, 138, 40), C(255, 240, 170), 10, 255, false);
                    else Card(ub, C(84, 66, 50), C(60, 46, 34), C(130, 100, 70), 10, 245, false);
                    Gx.Icon("coin", 16, ub.x + 14, ub.center.y);
                    Gx.Text(FmtMoney(ucost), "sb", afford ? C(60, 36, 10) : C_BAD, ub.x + 26, ub.center.y, Anchor.MidLeft, !afford);
                    continue;
                }
                Gx.Text(pl.name, "m", C_TEXT, rc.x + 58, rc.y + 2);
                Gx.Icon(LIGHT_ICONS[pl.light], 16, rc.x + 66, rc.y + 34);
                string thirst = pl.thirst < 1 ? "wenig" : pl.thirst < 1.25f ? "mittel" : "viel";
                Gx.Text($"{pl.light}  ·  {pl.time}s  ·  Durst: {thirst}", "xs", C_DIM, rc.x + 78, rc.y + 26);
                Gx.Text($"Samen {SeedCost(i)} $", "s", C_TEXT, rc.xMax - 12, rc.y + 3, Anchor.TopRight);
                int price = (int)Math.Round(PlantValue(i));
                Gx.Text($"Verkauf {price} $", "sb", C_GOLD, rc.xMax - 12, rc.y + 23, Anchor.TopRight);
            }
            Gx.EndClip();
            // Bildlaufleiste rechts neben der Liste
            float maxScroll = SeedScrollMax();
            if (maxScroll > 0)
            {
                var track = new Rect(view.xMax + 3, view.y + 2, 4, view.height - 4);
                Gx.Round(track, C(24, 18, 14), 2, 0.8f);
                float frac = view.height / (view.height + maxScroll);
                float hh = Mathf.Max(24, track.height * frac);
                float y = track.y + (track.height - hh) * (seedScroll / maxScroll);
                Gx.Round(new Rect(track.x - 1, y, 6, hh), inView ? C(214, 176, 110) : C(160, 128, 84), 3);
            }
        }

        void DrawTabSkills()
        {
            float top = ContentY();
            var head = new Rect(PANEL_X + 12, top, PANEL_W - 24, 36);
            Card(head, C(92, 72, 46), C(62, 48, 34), skillPoints > 0 ? C_GOLD : C(130, 100, 64), 10, 245, false);
            Gx.Icon("star", 26, head.x + 20, head.center.y);
            Gx.Text($"Skillpunkte: {skillPoints}", "m", C_GOLD, head.x + 38, head.center.y, Anchor.MidLeft);
            // Seiten-Knöpfe (je 4 Kategorien); Punkt = dort gibt es etwas freizuschalten
            for (int i = 0; i < SkillPages; i++)
            {
                var pr = SkillPageRect(i);
                bool cur = i == skillPage, ph = pr.Contains(mouse);
                if (cur) Card(pr, C(240, 194, 70), C(196, 138, 40), C(255, 240, 170), 8, 255, false);
                else Card(pr, ph ? C(110, 88, 60) : C(84, 66, 50), C(60, 46, 34), C(140, 110, 76), 8, 245, false);
                Gx.Text($"Seite {i + 1}", "sb", cur ? C(60, 36, 10) : C_TEXT, pr.center.x, pr.center.y, Anchor.Center, !cur);
                int page = i;
                if (!cur && SKILLS.Any(s => OnSkillPage(s, page) && SkillState(s.id) == "ready"))
                {
                    float pul = 0.5f + 0.5f * Mathf.Sin(t * 4);
                    Gx.Circle(pr.xMax - 8, pr.y + 7, 5, Mix(C_GOLD, WHITE, pul * 0.5f));
                }
            }
            float bw = (PANEL_W - 24) / (float)SKILL_PAGE_SIZE;
            for (int b = skillPage * SKILL_PAGE_SIZE; b < Mathf.Min(SKILL_BRANCHES.Length, (skillPage + 1) * SKILL_PAGE_SIZE); b++)
            {
                var (name, col) = SKILL_BRANCHES[b];
                var colRect = new Rect((int)(PANEL_X + 12 + (b % SKILL_PAGE_SIZE) * bw + 3), top + 44, (int)(bw - 6), 430);
                Card(colRect, Mix(col, C(40, 32, 26), 0.86f), C(34, 27, 21), Mix(col, C(60, 48, 36), 0.6f), 12, 150, false);
                Gx.Text(name, "sb", col, colRect.center.x, top + 60, Anchor.Center);
            }
            foreach (var sk in SKILLS)
            {
                if (!OnSkillPage(sk, skillPage)) continue;
                var p2 = SkillPos(sk);
                var col = SKILL_BRANCHES[sk.br].col;
                foreach (var rid in sk.req)
                {
                    var p1 = SkillPos(SKILL_BY_ID[rid]);
                    Color32 c;
                    float w;
                    if (skills.Contains(sk.id)) { c = col; w = 5; }
                    else if (skills.Contains(rid)) { c = Mix(col, C(60, 50, 40), 0.45f); w = 3; }
                    else { c = C(54, 44, 36); w = 3; }
                    Gx.Line(p1 + new Vector2(0, 2), p2 + new Vector2(0, 2), w + 3, C(20, 15, 11));
                    Gx.Line(p1, p2, w, c);
                }
            }
            foreach (var sk in SKILLS)
            {
                if (!OnSkillPage(sk, skillPage)) continue;
                var p = SkillPos(sk);
                string st = SkillState(sk.id);
                var col = SKILL_BRANCHES[sk.br].col;
                bool hov = (mouse - p).sqrMagnitude <= 27 * 27;
                Color32 fill, ring;
                float rw;
                if (st == "owned")
                {
                    Gx.Glow(p.x, p.y, 44, col, 0.35f);
                    fill = Mix(col, C(40, 30, 20), 0.45f); ring = C_GOLD; rw = 3;
                }
                else if (st == "ready")
                {
                    float pul = 0.5f + 0.5f * Mathf.Sin(t * 4);
                    Gx.Glow(p.x, p.y, 40, col, 0.15f + 0.2f * pul);
                    fill = C(70, 56, 42); ring = Mix(col, WHITE, pul * 0.4f); rw = 3;
                }
                else if (st == "open") { fill = C(58, 46, 36); ring = Mix(col, C(80, 64, 50), 0.5f); rw = 2; }
                else { fill = C(38, 30, 24); ring = C(74, 62, 50); rw = 2; }
                float r = 25 + (hov ? 2 : 0);
                Gx.Circle(p.x + 1, p.y + 3, r + 2, C(16, 12, 9));
                Gx.Circle(p.x, p.y, r, fill);
                Gx.CircleRing(p.x, p.y, r, ring, rw);
                Gx.Icon(sk.icon, 30, p.x, p.y, st == "locked" ? C(90, 90, 90) : WHITE);
                if (st == "owned") Gx.Icon("check", 16, p.x + 18, p.y - 18);
                else
                {
                    var bc = st == "ready" ? C_GOLD : C(120, 104, 86);
                    Gx.Circle(p.x + 19, p.y - 18, 10, C(20, 15, 11));
                    Gx.CircleRing(p.x + 19, p.y - 18, 10, bc, 2);
                    Gx.Text(sk.cost.ToString(), "sb", bc, p.x + 19, p.y - 18, Anchor.Center, false);
                }
            }
            // Namen erst nach allen Knoten zeichnen (mit dunklem Hintergrund), damit kein Knoten sie verdeckt
            foreach (var sk in SKILLS)
            {
                if (!OnSkillPage(sk, skillPage)) continue;
                var p = SkillPos(sk);
                string st = SkillState(sk.id);
                var tc = st == "owned" || st == "ready" ? C_TEXT : C_DIM;
                var ts = Gx.TextSize(sk.name, "xs");
                float ly = p.y + 34;
                Gx.Round(new Rect(p.x - ts.x / 2 - 5, ly - ts.y / 2 - 1, ts.x + 10, ts.y + 2), C(30, 23, 17), 6, 0.82f);
                Gx.Text(sk.name, "xs", tc, p.x, ly, Anchor.Center, false);
            }
        }

        void DrawTabInventory()
        {
            var rows = InvRows();
            if (rows.Count == 0)
            {
                Gx.Icon("box", 64, PANEL_X + PANEL_W / 2f, PANEL_Y + 170);
                Gx.Text("Dein Lager ist leer", "m", C_TEXT, PANEL_X + PANEL_W / 2f, PANEL_Y + 222, Anchor.Center);
                Gx.Text("Ernte reife Pflanzen und verkaufe sie hier.", "s", C_DIM, PANEL_X + PANEL_W / 2f, PANEL_Y + 248, Anchor.Center);
            }
            foreach (var (k, rc) in rows)
            {
                int n = inventory[k];
                RowCard(rc, rc.Contains(mouse) ? "hov" : "");
                SeedIcon(k.kind, 46 * 0.65f, rc.x + 20, rc.center.y);
                Gx.Text($"{n}x {PLANTS[k.kind].name}", "sb", C_TEXT, rc.x + 40, rc.center.y, Anchor.MidLeft);
                float x = rc.x + 190;
                var muts = k.Mutations;
                for (int j = 0; j < muts.Length; j++)
                {
                    var col = MutColor(muts[j], t);
                    float w = Gx.TextSize(muts[j], "xs").x + 12;
                    if (x + w > rc.xMax - 150)
                    {
                        Gx.Text($"+{muts.Length - j}", "xs", C_DIM, x, rc.center.y, Anchor.MidLeft);
                        break;
                    }
                    var chip = new Rect(x, rc.center.y - 9, w, 18);
                    Gx.Round(chip, col, 9);
                    Gx.RoundBorder(chip, Shade(col, 0.6f), 1, 9);
                    Gx.Text(muts[j], "xs", C(30, 20, 12), chip.center.x, chip.center.y, Anchor.Center, false);
                    x += w + 4;
                }
                int v = SellValue(k);
                Gx.Text(FmtMoney((long)v * n), "sb", C_GOLD, rc.xMax - 12, rc.center.y, Anchor.MidRight);
            }
            if (inventory.Count > 11)
                Gx.Text($"... und {inventory.Count - 11} weitere Sorten (werden mitverkauft)", "xs", C_DIM, PANEL_X + 16, ContentY() + 11 * 38 - 2);
            long total = inventory.Sum(kv => (long)SellValue(kv.Key) * kv.Value);
            var btn = SellAllRect();
            bool hov = btn.Contains(mouse);
            if (total > 0) Card(btn, hov ? C(110, 176, 84) : C(96, 160, 76), C(60, 116, 50), C(160, 230, 130), 12, 250);
            else Card(btn, C(80, 70, 60), C(60, 52, 44), C(110, 96, 80), 12, 250);
            Gx.Icon("coins", 30, btn.x + 30, btn.center.y);
            Gx.Text($"Alles verkaufen  ·  {FmtMoney(total)}", "m", C_TEXT, btn.center.x + 10, btn.center.y, Anchor.Center);
            Gx.Text("[V]", "xs", C_DIM, btn.xMax - 14, btn.center.y, Anchor.MidRight);
            Gx.Text("Tipp: Klick auf eine Zeile verkauft nur diese Sorte.", "xs", C_DIM, PANEL_X + 16, btn.yMax + 8);
        }

        void PriceButton(Rect btn, int cost, string state)
        {
            bool hov = btn.Contains(mouse);
            if (state == "ok")
            {
                Card(btn, hov ? C(255, 214, 96) : C(240, 194, 70), C(196, 138, 40), C(255, 240, 170), 10, 255, false);
                Gx.Icon("coin", 18, btn.x + 16, btn.center.y);
                Gx.Text(FmtMoney(cost), "sb", C(60, 36, 10), btn.x + 30, btn.center.y, Anchor.MidLeft, false);
            }
            else if (state == "poor")
            {
                Card(btn, C(84, 66, 50), C(60, 46, 34), C(130, 100, 70), 10, 245, false);
                Gx.Icon("coin", 18, btn.x + 16, btn.center.y);
                Gx.Text(FmtMoney(cost), "sb", C_BAD, btn.x + 30, btn.center.y, Anchor.MidLeft);
            }
            else
            {
                Card(btn, C(90, 140, 74), C(60, 100, 50), C(150, 220, 120), 10, 245, false);
                Gx.Text("Maximal", "sb", C_TEXT, btn.center.x, btn.center.y, Anchor.Center);
            }
        }

        static void Pips(float x, float y, int n, int mx, Color32 col, float r = 4, float gap = 11)
        {
            for (int k = 0; k < mx; k++)
            {
                Gx.Circle(x + k * gap, y, r + 1, C(24, 18, 14));
                if (k < n) Gx.Circle(x + k * gap, y, r, col);
            }
        }

        void DrawTabShop()
        {
            Gx.Text("Dauerhafte Verbesserungen für deinen Hof", "xs", C_DIM, PANEL_X + PANEL_W / 2f, ContentY() + 14, Anchor.Center);
            foreach (var (uid, rc, btn) in ShopLayout())
            {
                var u = FARM_UPG_BY_ID[uid];
                int lvl = FU(uid);
                RowCard(rc, rc.Contains(mouse) ? "hov" : "");
                Gx.Icon(u.icon, 44, rc.x + 34, rc.center.y);
                Gx.Text(u.name, "m", C_TEXT, rc.x + 68, rc.y + 4);
                Gx.Text(u.desc, "xs", C_DIM, rc.x + 68, rc.y + 29);
                Pips(rc.x + 74, rc.yMax - 16, lvl, u.max, C_GOLD, 5, 15);
                Gx.Text($"Stufe {lvl}/{u.max}", "xs", C_TEXT, rc.x + 74 + u.max * 15 + 4, rc.yMax - 16, Anchor.MidLeft);
                int cost = FarmUpgCost(uid);
                string st = lvl >= u.max ? "max" : money >= cost ? "ok" : "poor";
                PriceButton(btn, cost, st);
            }
        }

        void DrawTabGoals()
        {
            float y0 = ContentY();
            Gx.Text("Hol dir den Goldenen Glücksstern, um das Spiel zu gewinnen!", "sb", C_GOLD, PANEL_X + PANEL_W / 2f, y0 + 8, Anchor.Center);
            var rows = GoalRows();
            var goals = Goals();
            for (int i = 0; i < rows.Length; i++)
            {
                var rc = rows[i];
                var (title, desc, v, mx, ic) = goals[i];
                bool done = v >= mx;
                RowCard(rc, done ? "sel" : "");
                Gx.Icon(done ? "check" : ic, 32, rc.x + 30, rc.center.y);
                Gx.Text(title, "m", done ? C_GOOD : C_TEXT, rc.x + 58, rc.y + 2);
                Gx.Text(desc, "xs", C_DIM, rc.x + 58, rc.y + 27);
                Bar(new Rect(rc.xMax - 190, rc.center.y - 5, 120, 10), v / (float)mx, done ? C_GOOD : C_GOLD);
                Gx.Text($"{v}/{mx}", "sb", C_TEXT, rc.xMax - 12, rc.center.y, Anchor.MidRight);
            }
            bool allDone = GoalsDone();
            var box = new Rect(PANEL_X + 12, GoalBoxY(), PANEL_W - 24, 194);
            Card(box, C(92, 72, 46), C(60, 46, 32), allDone ? C_GOLD : C(130, 100, 64), 14, 250, false);
            if (allDone || won) Gx.Glow(box.x + 100, box.center.y, 110, C(255, 200, 90), 0.25f);
            DrawLuckyStar(box.x + 100, box.center.y - 6, 120, !allDone && !won ? 0.35f : 1f);
            float tx = box.x + 200;
            Gx.Text("Goldener Glücksstern", "l", C_GOLD, tx, box.y + 14);
            if (won)
            {
                Gx.Text("Er schwebt über deiner Pumpe!", "s", C_GOOD, tx, box.y + 52);
                Gx.Text("Alle Verkäufe bringen doppeltes Geld.", "s", C_TEXT, tx, box.y + 76);
                Gx.Text($"Geschafft an Tag {wonDay} nach {FmtTime(wonTime)}", "s", C_DIM, tx, box.y + 100);
                return;
            }
            Gx.Text("Schwebt für immer über deiner Pumpe", "s", C_TEXT, tx, box.y + 52);
            Gx.Text("und verdoppelt alle Verkäufe.", "s", C_GOLD, tx, box.y + 74);
            Gx.Text("Erfülle dafür alle fünf Ziele.", "s", C_DIM, tx, box.y + 96);
            var btn = WindmillBtn();
            bool readyToBuild = allDone && money >= STAR_COST;
            bool hov = btn.Contains(mouse);
            if (readyToBuild)
            {
                Card(btn, hov ? C(255, 214, 90) : C(240, 196, 70), C(196, 140, 40), C(255, 240, 170), 12, 255);
                Gx.Text($"Kaufen · {FmtMoney(STAR_COST)}", "m", C(60, 36, 10), btn.center.x, btn.center.y, Anchor.Center, false);
            }
            else
            {
                Card(btn, C(90, 78, 64), C(64, 56, 46), C(120, 104, 84), 12, 250);
                string lab = allDone ? FmtMoney(STAR_COST) : "Ziele erfüllen";
                Gx.Icon("lock", 18, btn.x + 18, btn.center.y);
                Gx.Text(lab, "m", C_DIM, btn.center.x + 8, btn.center.y, Anchor.Center);
            }
        }

        /// <summary>Detail-Fenster beim Überfahren der Ziele (z.B. welche Pflanzen noch fehlen).</summary>
        void DrawGoalHover()
        {
            if (tab != TAB_GOALS || showHelp) return;
            var rows = GoalRows();
            int idx = Array.FindIndex(rows, rc => rc.Contains(mouse));
            if (idx < 0) return;
            string title = Goals()[idx].title;
            var items = new List<(int kind, string txt, bool done)>();
            string head;
            if (title == "Sammler")
            {
                head = "Geerntete Sorten";
                for (int i = 0; i < PLANTS.Length; i++)
                {
                    var pl = PLANTS[i];
                    bool done = harvestedKinds.Contains(i);
                    string extra = done ? "" : level < pl.level ? $"  (ab Lv {pl.level})" : !unlockedPlants.Contains(i) ? "  (freischalten)" : "";
                    items.Add((i, pl.name + extra, done));
                }
            }
            else if (title == "Meisterbauer")
            {
                head = "Skilltree-Fortschritt";
                for (int b = 0; b < SKILL_BRANCHES.Length; b++)
                {
                    var sks = SKILLS.Where(s => s.br == b).ToList();
                    int have = sks.Count(s => skills.Contains(s.id));
                    var miss = sks.Where(s => !skills.Contains(s.id)).Select(s => s.name).ToList();
                    string txt = $"{SKILL_BRANCHES[b].name}: {have}/{sks.Count}";
                    if (miss.Count > 0) txt += $"  – fehlt: {string.Join(", ", miss.Take(2))}{(miss.Count > 2 ? " ..." : "")}";
                    items.Add((-1, txt, have == sks.Count));
                }
            }
            else if (title == "Großgrundbesitzer")
            {
                head = "Felder";
                int n = OwnedCount();
                items.Add((-1, $"{n} von 64 Feldern gehören dir", n >= 64));
                items.Add((-1, $"Nächstes Feld kostet {FmtMoney(TileCost())}", false));
            }
            else if (title == "Ausbaumeister")
            {
                head = "Ausbau";
                foreach (var u in FARM_UPGRADES)
                {
                    int lv = FU(u.id);
                    string txt = $"{u.name}: Stufe {lv}/{u.max}" + (lv < u.max ? $"  – nächste {FmtMoney(FarmUpgCost(u.id))}" : "");
                    items.Add((-1, txt, lv >= u.max));
                }
            }
            else
            {
                head = "Mutationen";
                items.Add((-1, $"{mutHarvests} von 25 mutierten Ernten", mutHarvests >= 25));
                items.Add((-1, "Mutationen entstehen bei Ereignissen", false));
            }
            const float lh = 30;
            int cols = items.Count > 12 ? 2 : 1;                 // viele Sorten: zwei Spalten
            int perCol = (items.Count + cols - 1) / cols;
            float colW = title == "Meisterbauer" || title == "Ausbaumeister" ? 420 : 330;
            float w = colW * cols;
            float bh = 50 + perCol * lh;
            var box = new Rect(PANEL_X - 10 - w, Mathf.Max(PANEL_Y, Mathf.Min(mouse.y - 30, H - bh - 10)), w, bh);
            Card(box, C(40, 32, 24), C(28, 22, 17), C_GOLD, 12, 245);
            Gx.Text(head, "m", C_GOLD, box.x + 16, box.y + 12);
            for (int k = 0; k < items.Count; k++)
            {
                var (kind, txt, done) = items[k];
                float y = box.y + 50 + (k % perCol) * lh + lh / 2 - 4;
                float x = box.x + 18 + (k / perCol) * colW;
                if (kind >= 0)
                {
                    SeedIcon(kind, 23, x + 12, y, done ? WHITE : C(110, 110, 110));
                    x += 30;
                }
                Gx.Icon(done ? "check" : "lock", 16, x + 8, y);
                Gx.Text(txt, "s", done ? C_GOOD : C_TEXT, x + 24, y, Anchor.MidLeft);
            }
        }

        /// <summary>Oberste Ebene: fliegende Symbole, aufsteigende Texte, Ereignis-Banner und Blitz-Aufhellung.</summary>
        void DrawOverlays()
        {
            foreach (var fl in flyers)
            {
                if (fl.t < 0) continue;
                float k = Smooth(fl.t / fl.dur);
                float cx = (fl.a.x + fl.b.x) / 2, cy = Mathf.Min(fl.a.y, fl.b.y) - 120;
                float x = (1 - k) * (1 - k) * fl.a.x + 2 * (1 - k) * k * cx + k * k * fl.b.x;
                float y = (1 - k) * (1 - k) * fl.a.y + 2 * (1 - k) * k * cy + k * k * fl.b.y;
                float sc = 1 - 0.4f * k;
                if (fl.plantKind >= 0) SeedIcon(fl.plantKind, 46 * sc, x, y);
                else Gx.Icon("coin", 22 * sc, x, y);
            }
            foreach (var f in floats)
                Gx.Text(f.text, "m", f.col, f.x, f.y, Anchor.Center, true, 255 * Mathf.Min(1, f.life));
            if (announce != null)
            {
                var a = announce;
                float age = a.max - a.life;
                float slide = Smooth(Mathf.Min(1, age / 0.35f));
                float fade = Mathf.Min(1, a.life / 0.6f);
                float subw = Gx.TextSize(a.sub, "s").x;
                float titw = Gx.TextSize(a.title, "xl").x;
                float bw = Mathf.Max(360, Mathf.Max(subw + 120, titw + 110));
                var c = new Vector2(GRID_X + GRID_W / 2f, (int)(GRID_Y + 8 + 44 * slide - 30 * (1 - fade)));
                var rc = Gx.CenterRect(c, bw, 86);
                Card(rc, C(72, 56, 40), C(40, 30, 22), a.col, 16, 245, true, fade);
                Gx.Icon(a.icon, 56, rc.x + 46, rc.center.y, fade);
                Gx.Text(a.title, "xl", a.col, rc.x + 82, rc.y + 4, Anchor.TopLeft, true, 255 * fade);
                Gx.Text(a.sub, "s", C_TEXT, rc.x + 84, rc.y + 54, Anchor.TopLeft, true, 255 * fade);
            }
            if (flash > 0) Gx.AddFlash(Mathf.Min(255, flash * 500) / 255f);
        }

        /// <summary>Inhalt des Info-Fensters für das, was unter der Maus liegt.</summary>
        (List<(string text, Color32 col)> lines, string icon, int plantKind) TooltipLines()
        {
            var tools = ToolRects();
            for (int i = 0; i < tools.Length; i++)
                if (tools[i].Contains(mouse))
                {
                    var lines = new List<(string, Color32)> { ($"{TOOLS[i].name}  [{i + 1}]", C_GOLD), (TOOLS[i].desc, C_TEXT) };
                    if (i == T_SOW) lines.Add(($"Gewählt: {PLANTS[seed].name} ({SeedCost(seed)} $)", C_DIM));
                    if (i == T_WATER)
                        lines.Add((new[] { "Gießt 1 Feld", "Gießt 5 Felder", "Gießt 9 Felder" }[U("kanne")] + $" · Kanne reicht für {canMax} Pflanzen", C_DIM));
                    if (i == T_BUY) lines.Add(($"Nächstes Feld: {FmtMoney(TileCost())}", C_DIM));
                    return (lines, null, -1);
                }
            if (PUMP_RECT.Contains(mouse))
                return (new List<(string, Color32)>
                {
                    ("Wasserpumpe", C_BLUE), ("Klicken, um die Gießkanne aufzufüllen", C_TEXT),
                    ($"Gießkanne: {can.ToString("0.0", CultureInfo.InvariantCulture)} / {canMax}", C_DIM),
                    ($"Eine Füllung reicht für {canMax} Pflanzen", C_DIM),
                }, null, -1);
            if (tab == TAB_SKILLS)
            {
                var sk = SkillAt(mouse);
                if (sk != null)
                {
                    string st = SkillState(sk.id);
                    var lines = new List<(string, Color32)> { (sk.name, SKILL_BRANCHES[sk.br].col), (sk.desc, C_TEXT) };
                    if (st == "owned") lines.Add(("Freigeschaltet", C_GOOD));
                    else
                    {
                        lines.Add(($"Kosten: {sk.cost} Skillpunkt(e)", st == "ready" ? C_GOLD : C_DIM));
                        var missing = sk.req.Where(r => !skills.Contains(r)).Select(r => SKILL_BY_ID[r].name).ToList();
                        if (missing.Count > 0) lines.Add(("Benötigt: " + string.Join(", ", missing), C_BAD));
                        else if (st == "ready") lines.Add(("Klicken zum Freischalten", C_GOOD));
                        else lines.Add(("Zu wenig Skillpunkte", C_BAD));
                    }
                    return (lines, sk.icon, -1);
                }
            }
            if (!TileAt(mouse, out int tr, out int tc)) return (null, null, -1);
            var tile = tiles[tr, tc];
            var ln = new List<(string, Color32)>();
            int plantKind = -1;
            if (!tile.owned)
            {
                ln.Add(("Gesperrtes Feld", C_TEXT));
                if (AdjacentOwned(tr, tc)) ln.Add(($"Kaufen für {FmtMoney(TileCost())} (Werkzeug 6)", C_GOLD));
                else ln.Add(("Erst ein angrenzendes Feld kaufen", C_DIM));
                return (ln, null, -1);
            }
            float L = TileLight(tile);
            var p = tile.plant;
            if (p == null)
            {
                ln.Add(("Leeres Feld", C_TEXT));
                ln.Add(($"Licht hier: {(int)L}  ({LIGHT_MODE_NAME[tile.lightMode]})", C_DIM));
            }
            else
            {
                var info = PLANTS[p.kind];
                plantKind = p.kind;
                ln.Add((info.name + (p.dead ? " (abgestorben)" : ""), C_TEXT));
                if (p.dead) ln.Add(("Mit Sichel (4) oder Hacke (7) entfernen", C_DIM));
                else if (p.Ripe) ln.Add(("Reif! Mit der Sichel (4) ernten", C_GOOD));
                else
                {
                    ln.Add(($"Wachstum: {(int)(p.growth * 100)}%", C_TEXT));
                    ln.Add(($"Wasser: {(int)p.water}%" + (p.water <= 0 ? "  – TROCKEN!" : ""), p.water <= 0 ? C_BAD : C_BLUE));
                    float lf = LightFactor(info.light, L, out string word);
                    ln.Add(($"Licht: {(int)L} – braucht {info.light} ({word})", lf == 1 ? C_GOOD : lf > 0.3f ? C_GOLD : C_BAD));
                    if (p.fert > 0)
                        ln.Add(($"Gedüngt: x{p.fertMult.ToString(CultureInfo.InvariantCulture)}, noch {(int)p.fert}s", C_GOOD));
                }
                if (p.mutations.Count > 0 && !p.dead)
                    ln.Add(("Mutationen: " + string.Join(", ", p.mutations), MutColor(p.mutations[p.mutations.Count - 1], t)));
                if (!p.dead) ln.Add(($"Wert: {FmtMoney(SellValue(p.kind, p.mutations))}", C_GOLD));
            }
            if (tile.lightMode != 0) ln.Add(($"Modul: {LIGHT_MODE_NAME[tile.lightMode]}", C_DIM));
            return (ln, null, plantKind);
        }

        void DrawTooltip()
        {
            if (showHelp || mode != "game") return;
            if (tool == T_WATER && (mouseDown || canTilt > 0.05f)) return;
            if (tool == T_SOW && (mouseDown || bagTilt > 0.05f)) return;
            if (tool == T_HARVEST && (mouseDown || swing > 0)) return;
            if (tool == T_HOE && hoeSwing > 0) return;
            if (tool == T_FERT && fertTimer > 0) return;
            var (lines, icon, plantKind) = TooltipLines();
            if (lines == null || lines.Count == 0) return;
            bool hasIcon = icon != null || plantKind >= 0;
            float ix = hasIcon ? 44 : 0;
            float maxW = 0, sumH = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                var sz = Gx.TextSize(lines[i].text, i > 0 ? "s" : "sb");
                maxW = Mathf.Max(maxW, sz.x);
                sumH += sz.y;
            }
            float w = maxW + 24 + ix, h = Mathf.Max(sumH + 16, hasIcon ? 60 : 0);
            float x = mouse.x + 20, y = mouse.y + 20;
            if (x + w > W - 4) x = mouse.x - w - 12;
            if (y + h > H - 4) y = mouse.y - h - 12;
            var box = new Rect(x, y, w, h);
            Card(box, C(40, 32, 26), C(24, 19, 15), C(170, 132, 82), 10, 238);
            if (icon != null) Gx.Icon(icon, 36, x + 26, y + h / 2);
            else if (plantKind >= 0) SeedIcon(plantKind, 46, x + 26, y + h / 2);
            float yy = y + 8;
            for (int i = 0; i < lines.Count; i++)
            {
                string f = i > 0 ? "s" : "sb";
                Gx.Text(lines[i].text, f, lines[i].col, x + 12 + ix, yy);
                yy += Gx.TextSize(lines[i].text, f).y;
            }
        }

        // ================================================================ Fenster
        void DrawHelp()
        {
            Gx.Fill(0, 0, W, H, C(8, 6, 4), 190 / 255f);
            var box = new Rect(W / 2f - 430, 60, 860, 680);
            Card(box, C(76, 60, 44), C(44, 34, 26), C_GOLD, 18, 250);
            Gx.Text("So funktioniert Sonnenfeld Farm", "xl", C_GOLD, box.center.x, box.y + 36, Anchor.Center);
            var rows = new[]
            {
                ("field", "Dein Land", "Du startest mit 3x3 Feldern. Kaufe angrenzende Felder dazu – bis zu 8x8."),
                ("seedbag", "Säen", "Wähle rechts im Shop einen Samen und klicke auf ein leeres Feld."),
                ("can", "Gießen & Pumpe", "Maus gedrückt halten: Die Kanne neigt sich und gießt langsam. Start: 3 Pflanzen, dann Pumpe."),
                ("sun", "Licht", "Sonne/Halbschatten/Schatten: Lampe, Netz oder später das Sonnensegel setzen (Mausrad)."),
                ("fert", "Düngen", "Dünger lässt die Pflanze eine Zeit lang deutlich schneller wachsen."),
                ("sickle", "Ernten & Verkaufen", "Reife Pflanzen mit der Sichel (4) ernten, verkaufen und im Tab Ausbau Geld investieren."),
                ("star", "Skilltree", "Jedes Level gibt Skillpunkte für Kanne, Lampen, Erde, Handel ... – Ziel: alles freischalten!"),
                ("storm", "Ereignisse", "Alle 2 Minuten: Regen, Gewitter, Frost ... Pflanzen können mutieren!"),
                ("rainbow", "Mutationen", "Nass x2 · Sonnengeküsst x2,5 · Gefroren x3 · Elektrisiert x5 · Golden x8 · Regenbogen x10"),
                ("trophy", "Ziel", "Erfülle die 5 Ziele (Tab 'Ziele') und hol dir den Glücksstern (doppeltes Geld)!"),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var (ic, title, desc) = rows[i];
                float y = box.y + 84 + i * 52;
                Gx.Icon(ic, 38, box.x + 52, y + 18);
                Gx.Text(title, "m", C_TEXT, box.x + 84, y);
                Gx.Text(desc, "s", C_DIM, box.x + 84, y + 24);
            }
            Gx.Text("Tasten: 1-7 Werkzeug · V Verkaufen · H Hilfe · O Einstellungen · F11 Vollbild · ESC Menü", "s", C_GOLD,
                    box.center.x, box.yMax - 62, Anchor.Center);
            Gx.Text("Klicken zum Weiterspielen", "m", C_GOOD, box.center.x, box.yMax - 30, Anchor.Center);
        }

        void DrawTitle()
        {
            Gx.Tex(Art.Gradient(C(20, 14, 8), C(10, 8, 6)), 0, 0, W, H, 150 / 255f);
            Gx.Glow(W / 2f, 190, 360, C(255, 190, 90), 0.25f);
            DrawLuckyStar(W / 2f + 380, 230 + Mathf.Sin(t * 1.2f) * 6, 190, 1f);
            DrawWindmill(170, t * 0.6f, false, W / 2f - 470, 200, WHITE);
            float y = 150 + Mathf.Sin(t * 1.5f) * 4;
            Gx.Text("Sonnenfeld", "xxl", C_GOLD, W / 2f, y, Anchor.Center);
            Gx.Text("F A R M", "xl", C_TEXT, W / 2f, y + 72, Anchor.Center);
            Gx.Text("Baue deine Farm aus, trotze dem Wetter und hole dir den Goldenen Glücksstern!", "s", C_DIM, W / 2f, y + 120, Anchor.Center);
            foreach (var (lab, act, rc) in TitleButtons())
            {
                if (act == "continue") Button(rc, lab, "l", 16, true);
                else Button(rc, lab, "m", 16, false, act == "new" && confirmNew > 0 ? C_BAD : C_TEXT);
            }
            if (won) Gx.Text("Du hast die Farm bereits gewonnen – spiel endlos weiter!", "s", C_GOOD, W / 2f, H - 40, Anchor.Center);
        }

        void DrawSettings()
        {
            Gx.Fill(0, 0, W, H, C(6, 6, 16), 150 / 255f);
            var L = SettingsLayout();
            var box = L.box;
            Card(box, C(76, 60, 44), C(44, 34, 26), C_GOLD, 18, 248);
            Gx.Text("Einstellungen", "title", C_GOLD, box.center.x, box.y + 46, Anchor.Center);

            void Option(Rect rc, string lab, bool sel)
            {
                bool hov = rc.Contains(mouse);
                if (sel)
                {
                    Card(rc, C(255, 214, 96), C(196, 138, 40), C(255, 240, 170), 12, 255);
                    Gx.Text(lab, "sb", C(60, 36, 10), rc.center.x, rc.center.y, Anchor.Center, false);
                }
                else
                {
                    Card(rc, hov ? C(100, 80, 58) : C(74, 58, 42), C(52, 40, 30), C(150, 115, 72), 12, 245);
                    Gx.Text(lab, "sb", C_TEXT, rc.center.x, rc.center.y, Anchor.Center);
                }
            }

            float y = L.modeRow[0].rc.center.y;
            Gx.Text("Anzeige", "m", C_TEXT, box.x + 40, y, Anchor.MidLeft);
            foreach (var (rc, v, lab) in L.modeRow) Option(rc, lab, settings.fullscreen == v);
            float ry = L.resRow[0].rc.y;
            Gx.Text("Auflösung", "m", C_TEXT, box.x + 40, ry - 22, Anchor.MidLeft);
            foreach (var (rc, i, lab) in L.resRow) Option(rc, lab, settings.res == i);
            string info = $"Aktuell: {Screen.width} x {Screen.height}" + (settings.fullscreen ? "  (Vollbild)" : "  (Fenster)");
            var (rw, rh, _) = RESOLUTIONS[settings.res];
            if (Screen.width != rw || Screen.height != rh) info += "  – an deinen Bildschirm angepasst";
            Gx.Text(info, "xs", C_DIM, box.x + 40, ry + 58);
            float fy = L.fpsRow[0].rc.center.y;
            Gx.Text("Bildrate", "m", C_TEXT, box.x + 40, fy, Anchor.MidLeft);
            foreach (var (rc, v, lab) in L.fpsRow) Option(rc, lab, settings.fps == v);
            Option(L.showFps, "Zähler " + (settings.showFps ? "an" : "aus"), settings.showFps);
            Gx.Text("Hinweis: 120/144 FPS lohnt nur mit passendem Monitor", "xs", C_DIM, box.x + 40, fy + 34);
            var sl = L.musicBar;
            Gx.Icon("sunny", 26, box.x + 54, sl.center.y);
            Gx.Text("Musik", "m", C_TEXT, box.x + 76, sl.center.y, Anchor.MidLeft);
            float mv = settings.music;
            Bar(sl, mv, C_GOLD);
            float kx = sl.x + sl.width * mv;
            Gx.Circle(kx + 1, sl.center.y + 2, 14, C(20, 15, 11));
            Gx.Circle(kx, sl.center.y, 13, C(255, 226, 130));
            Gx.CircleRing(kx, sl.center.y, 13, C(170, 120, 50), 2);
            Gx.Text($"{Mathf.RoundToInt(mv * 100)}%", "sb", C_GOLD, sl.xMax + 24, sl.center.y, Anchor.MidLeft);
            if (music == null || !music.ok) Gx.Text("Kein Audiogerät gefunden – Musik ist aus.", "xs", C_BAD, sl.x, sl.yMax + 14);
            Gx.Text("F11: Vollbild  ·  F3: FPS-Zähler  ·  O: Einstellungen im Spiel  ·  ESC: zurück", "xs", C_DIM,
                    box.center.x, box.yMax - 22, Anchor.Center);
            Button(L.back, "Zurück", "m", 14, true);
        }

        void DrawWin()
        {
            Gx.Fill(0, 0, W, H, C(6, 6, 20), 150 / 255f);
            Gx.Glow(330, 400, 300, C(255, 190, 80), 0.35f);
            float my = 400 + Mathf.Sin(t * 1.3f) * 10;
            DrawLuckyStar(330, my, 300, 1f);
            DrawParticles();
            Gx.Text("Du hast gewonnen!", "title", C_GOLD, W / 2f + 290, 120, Anchor.Center);
            Gx.Text("Der Goldene Glücksstern schwebt über deiner Pumpe – doppeltes Geld für immer!", "s", C_TEXT, W / 2f + 290, 180, Anchor.Center);
            var box = new Rect(W / 2f + 40, 220, 500, 390);
            Card(box, C(76, 60, 44), C(44, 34, 26), C_GOLD, 18, 245);
            var stats = new[]
            {
                ("Spielzeit", FmtTime(wonTime > 0 ? wonTime : playtime), "sun"),
                ("Tage auf der Farm", (wonDay > 0 ? wonDay : day).ToString(), "moon"),
                ("Ernten gesamt", harvests.ToString(), "sickle"),
                ("Davon mutiert", mutHarvests.ToString(), "rainbow"),
                ("Verdientes Geld", FmtMoney(earned), "coins"),
                ("Erlebte Ereignisse", eventsSeen.ToString(), "storm"),
                ("Level", level.ToString(), "star"),
            };
            for (int i = 0; i < stats.Length; i++)
            {
                var (lab, val, ic) = stats[i];
                float y = box.y + 30 + i * 50;
                Gx.Icon(ic, 34, box.x + 40, y + 12);
                Gx.Text(lab, "m", C_DIM, box.x + 72, y);
                Gx.Text(val, "m", C_GOLD, box.xMax - 28, y, Anchor.TopRight);
            }
            foreach (var (lab, act, rc) in WinButtons()) Button(rc, lab, "m", 14, act == "continue");
        }
    }
}
