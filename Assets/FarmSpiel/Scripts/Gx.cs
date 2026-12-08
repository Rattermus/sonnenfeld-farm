// Zeichen-Helfer für OnGUI: Das Spiel rechnet in 1422 x 800 ("virtuelle" Pixel) und wird
// mittig auf den Bildschirm skaliert (schwarze Ränder bei anderem Seitenverhältnis).
// Texte und Symbole werden in voller Bildschirmauflösung gezeichnet und bleiben dadurch scharf.
using System.Collections.Generic;
using UnityEngine;
using static Sonnenfeld.FD;

namespace Sonnenfeld
{
    public enum Anchor { TopLeft, TopRight, Center, MidLeft, MidRight, BottomLeft }

    public static class Gx
    {
        public static float S = 1f, OX, OY;
        static Material mulMat, addMat, briMat, litMat;
        static bool matsOk;
        static Font fReg, fSemi, fBlack;
        static readonly Dictionary<string, GUIStyle> styles = new Dictionary<string, GUIStyle>();
        static readonly Dictionary<(string, string), Vector2> sizeCache = new Dictionary<(string, string), Vector2>();
        static float styleScale = -1f;
        static readonly GUIContent content = new GUIContent();
        static readonly Color32 OUTLINE = C(22, 14, 8);

        // Schriften: Kürzel -> (Art, Größe); Segoe UI normal, halbfett und extra-fett
        static readonly Dictionary<string, (int font, int size)> SPECS = new Dictionary<string, (int, int)>
        {
            { "xs", (0, 13) }, { "s", (0, 15) }, { "sb", (1, 15) }, { "m", (1, 18) }, { "l", (1, 24) },
            { "xl", (2, 38) }, { "xxl", (2, 72) }, { "title", (2, 56) },
        };

        public static void Init()
        {
            var mul = Resources.Load<Shader>("FarmMultiply");
            var add = Resources.Load<Shader>("FarmAdditive");
            matsOk = mul != null && add != null && mul.isSupported && add.isSupported;
            if (matsOk)
            {
                mulMat = new Material(mul) { hideFlags = HideFlags.DontSave };
                addMat = new Material(add) { hideFlags = HideFlags.DontSave };
            }
            var bri = Resources.Load<Shader>("FarmBrighten");
            if (bri != null && bri.isSupported) briMat = new Material(bri) { hideFlags = HideFlags.DontSave };
            var lit = Resources.Load<Shader>("FarmMultiplyLit");
            if (lit != null && lit.isSupported) litMat = new Material(lit) { hideFlags = HideFlags.DontSave };
            var fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            fReg = OsFont(new[] { "Segoe UI", "Arial" }) ?? fallback;
            fSemi = OsFont(new[] { "Segoe UI Semibold", "Segoe UI", "Arial" }) ?? fReg;
            fBlack = OsFont(new[] { "Segoe UI Black", "Segoe UI Semibold", "Arial Black", "Arial" }) ?? fSemi;
        }

        static Font OsFont(string[] names)
        {
            try
            {
                var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
                foreach (var n in names)
                    if (installed.Contains(n))
                        return Font.CreateDynamicFontFromOSFont(n, 32);
            }
            catch (System.Exception) { }
            return null;
        }

        /// <summary>Maßstab und Lage des Spielbilds im Fenster neu berechnen.</summary>
        public static void Layout()
        {
            float sw = Screen.width, sh = Screen.height;
            S = Mathf.Max(0.1f, Mathf.Min(sw / W, sh / H));
            OX = Mathf.Round((sw - W * S) / 2);
            OY = Mathf.Round((sh - H * S) / 2);
            if (!Mathf.Approximately(S, styleScale)) BuildStyles();
        }

        static void BuildStyles()
        {
            styleScale = S;
            styles.Clear();
            sizeCache.Clear();
            foreach (var kv in SPECS)
            {
                var f = kv.Value.font == 0 ? fReg : kv.Value.font == 1 ? fSemi : fBlack;
                var st = new GUIStyle
                {
                    font = f, fontSize = Mathf.Max(6, Mathf.RoundToInt(kv.Value.size * S)), alignment = TextAnchor.UpperLeft,
                    wordWrap = false, richText = false, clipping = TextClipping.Overflow, padding = new RectOffset(0, 0, 0, 0),
                };
                // Ersatzschrift ohne eigene Fettschnitte: fett darstellen
                if (kv.Value.font > 0 && f == fReg) st.fontStyle = FontStyle.Bold;
                styles[kv.Key] = st;
            }
        }

        // ------------------------------------------------------------ Koordinaten
        public static Rect R(float x, float y, float w, float h) => new Rect(OX + x * S, OY + y * S, w * S, h * S);
        public static Rect R(Rect v) => R(v.x, v.y, v.width, v.height);
        public static Vector2 SP(float x, float y) => new Vector2(OX + x * S, OY + y * S);

        /// <summary>Bildschirm-Position (unten links = 0,0, wie das Input System sie liefert) -> Spielkoordinaten.</summary>
        public static Vector2 ToGame(Vector2 screen)
        {
            float gx = screen.x, gy = Screen.height - screen.y;
            return new Vector2((gx - OX) / S, (gy - OY) / S);
        }

        public static Rect Inflate(Rect r, float dx, float dy) => new Rect(r.x - dx / 2, r.y - dy / 2, r.width + dx, r.height + dy);
        public static Rect CenterRect(Vector2 c, float w, float h) => new Rect(c.x - w / 2, c.y - h / 2, w, h);

        static Color Col(Color32 c, float alpha = 1f)
        {
            Color k = c;
            k.a = c.a / 255f * alpha;
            return k;
        }

        // ------------------------------------------------------------ Bilder und Flächen
        public static void Tex(Texture t, float x, float y, float w, float h, Color32 col, float alpha = 1f)
        {
            if (t == null) return;
            GUI.color = Col(col, alpha);
            GUI.DrawTexture(R(x, y, w, h), t, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }

        public static void Tex(Texture t, float x, float y, float w, float h, float alpha = 1f) =>
            Tex(t, x, y, w, h, new Color32(255, 255, 255, 255), alpha);

        public static void TexC(Texture t, float cx, float cy, float w, float h, Color32 col, float alpha = 1f) =>
            Tex(t, cx - w / 2, cy - h / 2, w, h, col, alpha);

        /// <summary>Bild drehen (Grad im Uhrzeigersinn) um den Drehpunkt pivot (Spielkoordinaten).</summary>
        public static void TexRot(Texture t, Rect v, float degCW, Vector2 pivot, Color32 col, float alpha = 1f)
        {
            if (Mathf.Abs(degCW) < 0.01f) { Tex(t, v.x, v.y, v.width, v.height, col, alpha); return; }
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(degCW, SP(pivot.x, pivot.y));
            Tex(t, v.x, v.y, v.width, v.height, col, alpha);
            GUI.matrix = m;
        }

        public static void TexFlipX(Texture t, float x, float y, float w, float h, Color32 col)
        {
            GUI.color = Col(col);
            GUI.DrawTextureWithTexCoords(R(x, y, w, h), t, new Rect(1, 0, -1, 1), true);
            GUI.color = Color.white;
        }

        public static void Fill(float x, float y, float w, float h, Color32 c, float alpha = 1f)
        {
            if (w <= 0 || h <= 0) return;
            Tex(Art.white, x, y, w, h, c, alpha);
        }

        public static void Fill(Rect r, Color32 c, float alpha = 1f) => Fill(r.x, r.y, r.width, r.height, c, alpha);

        /// <summary>Gefülltes Rechteck mit runden Ecken (radius in Spielpixeln); tex = optionaler Verlauf.</summary>
        public static void Round(Rect v, Color32 c, float radius, float alpha = 1f, Texture tex = null)
        {
            if (v.width <= 0 || v.height <= 0) return;
            var r = R(v);
            float rad = Mathf.Min(radius * S, Mathf.Min(r.width, r.height) / 2);
            GUI.color = Color.white;
            GUI.DrawTexture(r, tex ?? Art.white, ScaleMode.StretchToFill, true, 0, Col(c, alpha), 0, rad);
        }

        /// <summary>Nur der Rand eines abgerundeten Rechtecks.</summary>
        public static void RoundBorder(Rect v, Color32 c, float width, float radius, float alpha = 1f)
        {
            if (v.width <= 0 || v.height <= 0) return;
            var r = R(v);
            float rad = Mathf.Min(radius * S, Mathf.Min(r.width, r.height) / 2);
            GUI.color = Color.white;
            GUI.DrawTexture(r, Art.white, ScaleMode.StretchToFill, true, 0, Col(c, alpha), Mathf.Max(1f, width * S), rad);
        }

        /// <summary>Weicher Schlagschatten um ein Rechteck (mehrere halbdurchsichtige Schichten).</summary>
        public static void SoftShadow(Rect v, float radius, float strength = 70, int spread = 8, float dy = 4)
        {
            float a = strength / 70f * 0.0095f;
            for (int i = 0; i < spread; i++)
            {
                var r = new Rect(v.x - spread + i, v.y - spread + dy + i, v.width + (spread - i) * 2, v.height + (spread - i) * 2);
                Round(r, C(0, 0, 0), radius + spread - i, a * 255f / 255f);
            }
        }

        public static void Circle(float cx, float cy, float r, Color32 c, float alpha = 1f)
        {
            if (r <= 0) return;
            Tex(Art.circle, cx - r, cy - r, r * 2, r * 2, c, alpha);
        }

        /// <summary>Kreisring (Rand) – für den Countdown und Skill-Knoten.</summary>
        public static void CircleRing(float cx, float cy, float r, Color32 c, float width)
        {
            var rc = new Rect(cx - r, cy - r, r * 2, r * 2);
            RoundBorder(rc, c, width, r);
        }

        /// <summary>Dicke Linie von a nach b.</summary>
        public static void Line(Vector2 a, Vector2 b, float w, Color32 c, float alpha = 1f)
        {
            Vector2 d = b - a;
            float L = d.magnitude;
            if (L < 0.01f) return;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            var rect = new Rect(a.x, a.y - w / 2, L, w);
            TexRot(Art.white, rect, ang, a, c, alpha);
        }

        public static void Lines(IList<Vector2> pts, float w, Color32 c)
        {
            for (int i = 0; i + 1 < pts.Count; i++) Line(pts[i], pts[i + 1], w, c);
        }

        /// <summary>Weiches Leuchten aufaddieren (wie BLEND_RGB_ADD in pygame).</summary>
        public static void Glow(float x, float y, float radius, Color32 col, float level)
        {
            level = Mathf.Clamp(level, 0.05f, 1f);
            var r = R(x - radius, y - radius, radius * 2, radius * 2);
            if (matsOk)
            {
                Color c = col;
                c.a = level;
                addMat.SetColor("_Color", c);
                Graphics.DrawTexture(r, Art.glow, addMat);
            }
            else
            {
                GUI.color = Col(col, level * 0.7f);
                GUI.DrawTexture(r, Art.glow, ScaleMode.StretchToFill, true);
                GUI.color = Color.white;
            }
        }

        /// <summary>Weiches, gestrecktes Leuchten im Rechteck v (z. B. Lichtkegel einer Laterne auf dem Boden).</summary>
        public static void GlowRect(Rect v, Color32 col, float level)
        {
            level = Mathf.Clamp01(level);
            if (level <= 0.01f) return;
            var r = R(v);
            if (matsOk)
            {
                Color c = col;
                c.a = level;
                addMat.SetColor("_Color", c);
                Graphics.DrawTexture(r, Art.glow, addMat);
            }
            else
            {
                GUI.color = Col(col, level * 0.7f);
                GUI.DrawTexture(r, Art.glow, ScaleMode.StretchToFill, true);
                GUI.color = Color.white;
            }
        }

        /// <summary>
        /// Lichtfleck, der das Bild darunter aufhellt (Bild * (1 + Farbe)), weich auslaufend.
        /// Mehrere Durchgänge verstärken die Wirkung (je Durchgang höchstens doppelt so hell).
        /// </summary>
        public static void LightPool(Rect v, Color32 col, float level, int passes = 2, Texture2D mask = null)
        {
            level = Mathf.Clamp01(level);
            if (level <= 0.01f) return;
            var r = R(v);
            if (briMat != null)
            {
                Color c = col;
                c.a = level;
                briMat.SetColor("_Color", c);
                for (int i = 0; i < passes; i++) Graphics.DrawTexture(r, mask ?? Art.glow, briMat);
            }
            else GlowRect(v, col, level * 0.35f);
        }

        /// <summary>
        /// Aufhellung mit eigenem Faktor je Farbkanal: pro Durchgang wird jeder Kanal mit (1 + gain) multipliziert
        /// (exakte, lineare Werte – keine Farbraum-Umrechnung).
        /// </summary>
        public static void LightPool(Rect v, Color gain, int passes, Texture2D mask = null)
        {
            if (gain.r <= 0.002f && gain.g <= 0.002f && gain.b <= 0.002f) return;
            var r = R(v);
            if (briMat != null)
            {
                briMat.SetVector("_Color", new Vector4(gain.r, gain.g, gain.b, 1f));
                for (int i = 0; i < passes; i++) Graphics.DrawTexture(r, mask ?? Art.glow, briMat);
            }
            else GlowRect(v, new Color(1f, 0.85f, 0.6f, 1f), gain.r * 0.35f);
        }

        /// <summary>Ganzes Spielbild mit einer Farbe multiplizieren (Tageszeit/Wetter-Färbung).</summary>
        public static void Multiply(Color32 c)
        {
            if (c.r >= 254 && c.g >= 254 && c.b >= 254) return;
            var r = R(0, 0, W, H);
            if (matsOk)
            {
                mulMat.SetColor("_Color", c);
                Graphics.DrawTexture(r, Art.white, mulMat);
            }
            else
            {
                // Ersatz ohne Shader: dunkler, eingefärbter Schleier
                float dark = 1f - (c.r + c.g + c.b) / (3f * 255f);
                GUI.color = new Color(c.r / 255f * 0.3f, c.g / 255f * 0.3f, c.b / 255f * 0.4f, Mathf.Clamp01(dark * 1.1f));
                GUI.DrawTexture(r, Art.white);
                GUI.color = Color.white;
            }
        }

        /// <summary>
        /// Ganzes Bild abdunkeln, aber wo die Maske (Alpha, über das ganze Spielbild gespannt) hell ist,
        /// mit der Lichtfarbe <paramref name="lit"/> statt mit <paramref name="dark"/> multiplizieren.
        /// </summary>
        public static void MultiplyLit(Color32 dark, Color32 lit, Texture2D mask)
        {
            if (litMat == null || mask == null) { Multiply(dark); return; }
            if (dark.r >= 254 && dark.g >= 254 && dark.b >= 254 && lit.r >= 254 && lit.g >= 254 && lit.b >= 254) return;
            litMat.SetColor("_Color", dark);
            litMat.SetColor("_Lit", lit);
            Graphics.DrawTexture(R(0, 0, W, H), mask, litMat);
        }

        /// <summary>Alles kurz aufhellen (Blitz).</summary>
        public static void AddFlash(float v)
        {
            var r = R(0, 0, W, H);
            if (matsOk)
            {
                addMat.SetColor("_Color", new Color(v, v, v, 1f));
                Graphics.DrawTexture(r, Art.white, addMat);
            }
            else Fill(0, 0, W, H, C(255, 255, 255), v * 0.8f);
        }

        // ------------------------------------------------------------ Text
        public static Vector2 TextSize(string text, string fkey)
        {
            var key = (text, fkey);
            if (sizeCache.TryGetValue(key, out var v)) return v;
            content.text = text;
            var sz = styles[fkey].CalcSize(content);
            v = new Vector2(sz.x / S, sz.y / S);
            if (sizeCache.Count > 5000) sizeCache.Clear();
            sizeCache[key] = v;
            return v;
        }

        /// <summary>Text zeichnen (mit dunkler Umrandung); gibt das Rechteck in Spielkoordinaten zurück.</summary>
        public static Rect Text(string text, string fkey, Color32 color, float x, float y, Anchor anchor = Anchor.TopLeft,
                                bool outline = true, float alpha = 255f)
        {
            if (string.IsNullOrEmpty(text)) return new Rect(x, y, 0, 0);
            var size = TextSize(text, fkey);
            float rx = x, ry = y;
            switch (anchor)
            {
                case Anchor.TopRight: rx = x - size.x; break;
                case Anchor.Center: rx = x - size.x / 2; ry = y - size.y / 2; break;
                case Anchor.MidLeft: ry = y - size.y / 2; break;
                case Anchor.MidRight: rx = x - size.x; ry = y - size.y / 2; break;
                case Anchor.BottomLeft: ry = y - size.y; break;
            }
            var rect = new Rect(rx, ry, size.x, size.y);
            if (alpha <= 0) return rect;
            var st = styles[fkey];
            content.text = text;
            var sr = R(rect);
            sr.x = Mathf.Round(sr.x);
            sr.y = Mathf.Round(sr.y);
            float a = Mathf.Clamp01(alpha / 255f);
            if (outline)
            {
                float u = Mathf.Max(1f, Mathf.Round(S));
                st.normal.textColor = Col(OUTLINE, a);
                Off(st, sr, -u, 0); Off(st, sr, u, 0); Off(st, sr, 0, -u); Off(st, sr, 0, u);
                Off(st, sr, u, u); Off(st, sr, -u, u); Off(st, sr, 0, 2 * u); Off(st, sr, u, 2 * u);
            }
            st.normal.textColor = Col(color, a);
            GUI.Label(sr, content, st);
            return rect;
        }

        static void Off(GUIStyle st, Rect r, float dx, float dy)
        {
            r.x += dx;
            r.y += dy;
            GUI.Label(r, content, st);
        }

        /// <summary>Symbol mittig an (cx, cy) in Spielgröße 'size' (scharf in Bildschirmauflösung erzeugt).</summary>
        public static void Icon(string name, float size, float cx, float cy, Color32 tint, float alpha = 1f)
        {
            var t = Art.Icon(name, Mathf.RoundToInt(size * S));
            TexC(t, cx, cy, size, size, tint, alpha);
        }

        static readonly Stack<Vector2> clipStack = new Stack<Vector2>();

        /// <summary>Alles danach Gezeichnete auf das Rechteck v (Spielkoordinaten) beschneiden – für Bildlauf-Listen.</summary>
        public static void BeginClip(Rect v)
        {
            var r = R(v);
            r.x = Mathf.Round(r.x); r.y = Mathf.Round(r.y);
            r.width = Mathf.Round(r.width); r.height = Mathf.Round(r.height);
            GUI.BeginClip(r);
            clipStack.Push(new Vector2(OX, OY));
            OX -= r.x;
            OY -= r.y;
        }

        public static void EndClip()
        {
            if (clipStack.Count == 0) return;
            GUI.EndClip();
            var o = clipStack.Pop();
            OX = o.x;
            OY = o.y;
        }


        public static void Icon(string name, float size, float cx, float cy, float alpha = 1f) =>
            Icon(name, size, cx, cy, new Color32(255, 255, 255, 255), alpha);
    }
}
