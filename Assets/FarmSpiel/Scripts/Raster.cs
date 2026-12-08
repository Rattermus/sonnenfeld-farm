// Software-Zeichenfläche für die prozedurale Grafik (Ersatz für pygame.draw).
// Gezeichnet wird in ein Pixel-Feld (oben links = 0,0); ToTexture verkleinert es weich (Supersampling)
// und macht daraus eine Unity-Textur.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sonnenfeld
{
    public sealed class Canvas
    {
        public readonly int W, H;
        public readonly Color32[] px;
        /// <summary>false = Pixel ersetzen (wie pygame.draw), true = Farbe mit Alpha überblenden.</summary>
        public bool blend;

        public Canvas(int w, int h)
        {
            W = Math.Max(1, w);
            H = Math.Max(1, h);
            px = new Color32[W * H];
        }

        public void Clear(Color32 c)
        {
            for (int i = 0; i < px.Length; i++) px[i] = c;
        }

        public Color32 Get(int x, int y)
        {
            x = Mathf.Clamp(x, 0, W - 1);
            y = Mathf.Clamp(y, 0, H - 1);
            return px[y * W + x];
        }

        public void Plot(int x, int y, Color32 c)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H) return;
            int i = y * W + x;
            if (!blend || c.a == 255) { px[i] = c; return; }
            if (c.a == 0) return;
            var d = px[i];
            float a = c.a / 255f, da = d.a / 255f;
            float oa = a + da * (1 - a);
            if (oa <= 0) { px[i] = new Color32(0, 0, 0, 0); return; }
            px[i] = new Color32(
                (byte)((c.r * a + d.r * da * (1 - a)) / oa),
                (byte)((c.g * a + d.g * da * (1 - a)) / oa),
                (byte)((c.b * a + d.b * da * (1 - a)) / oa),
                (byte)(oa * 255));
        }

        void Span(int y, int x0, int x1, Color32 c)
        {
            if ((uint)y >= (uint)H) return;
            if (x0 < 0) x0 = 0;
            if (x1 >= W) x1 = W - 1;
            for (int x = x0; x <= x1; x++) Plot(x, y, c);
        }

        public void FillRect(float x, float y, float w, float h, Color32 c)
        {
            int x0 = Mathf.RoundToInt(x), y0 = Mathf.RoundToInt(y), x1 = Mathf.RoundToInt(x + w) - 1, y1 = Mathf.RoundToInt(y + h) - 1;
            for (int yy = y0; yy <= y1; yy++) Span(yy, x0, x1, c);
        }

        /// <summary>Gefüllter Kreis (Pixelmitten innerhalb des Radius).</summary>
        public void FillCircle(float cx, float cy, float r, Color32 c)
        {
            if (r <= 0) return;
            int y0 = Mathf.FloorToInt(cy - r), y1 = Mathf.CeilToInt(cy + r);
            float r2 = r * r;
            for (int y = y0; y <= y1; y++)
            {
                float dy = y + 0.5f - cy;
                float s = r2 - dy * dy;
                if (s < 0) continue;
                float dx = Mathf.Sqrt(s);
                int xa = Mathf.CeilToInt(cx - dx - 0.5f), xb = Mathf.FloorToInt(cx + dx - 0.5f);
                if (xb >= xa) Span(y, xa, xb, c);
            }
        }

        /// <summary>Gefüllte Ellipse im Rechteck (x0, y0, w, h).</summary>
        public void FillEllipse(float x0, float y0, float w, float h, Color32 c)
        {
            if (w <= 0 || h <= 0) return;
            float cx = x0 + w / 2, cy = y0 + h / 2, rx = w / 2, ry = h / 2;
            int ya = Mathf.FloorToInt(y0), yb = Mathf.CeilToInt(y0 + h);
            for (int y = ya; y <= yb; y++)
            {
                float dy = (y + 0.5f - cy) / ry;
                float s = 1 - dy * dy;
                if (s < 0) continue;
                float dx = Mathf.Sqrt(s) * rx;
                int xa = Mathf.CeilToInt(cx - dx - 0.5f), xb = Mathf.FloorToInt(cx + dx - 0.5f);
                if (xb >= xa) Span(y, xa, xb, c);
            }
        }

        /// <summary>Ellipse mit Kugel-Schattierung: Licht von links oben, dunkler Rand unten rechts, kleiner Glanzpunkt.</summary>
        public void FillEllipseShaded(float x0, float y0, float w, float h, Color32 c)
        {
            if (w <= 0 || h <= 0) return;
            float cx = x0 + w / 2, cy = y0 + h / 2, rx = w / 2, ry = h / 2;
            int ya = Mathf.FloorToInt(y0), yb = Mathf.CeilToInt(y0 + h), xa = Mathf.FloorToInt(x0), xb = Mathf.CeilToInt(x0 + w);
            const float lx = -0.46f, ly = -0.58f, lz = 0.67f;
            for (int y = ya; y <= yb; y++)
                for (int x = xa; x <= xb; x++)
                {
                    float nx = (x + 0.5f - cx) / rx, ny = (y + 0.5f - cy) / ry;
                    float d = nx * nx + ny * ny;
                    if (d > 1) continue;
                    float nz = Mathf.Sqrt(1 - d);
                    float lam = Mathf.Clamp01(lx * nx + ly * ny + lz * nz);
                    float f = 0.7f + 0.46f * lam;
                    var o = FD.Shade(c, f);
                    if (lam > 0.94f)
                    {
                        float s = (lam - 0.94f) / 0.06f * 0.6f;
                        o = FD.Mix(o, new Color32(255, 255, 255, 255), s);
                    }
                    o.a = c.a;
                    Plot(x, y, o);
                }
        }

        /// <summary>Gefülltes Vieleck, Farbe pro Pixel aus einer Funktion (für Verläufe).</summary>
        public void FillPolyF(IList<Vector2> pts, Func<float, float, Color32> col)
        {
            int n = pts.Count;
            if (n < 3) return;
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < n; i++) { minY = Mathf.Min(minY, pts[i].y); maxY = Mathf.Max(maxY, pts[i].y); }
            int y0 = Mathf.FloorToInt(minY), y1 = Mathf.CeilToInt(maxY);
            for (int y = y0; y <= y1; y++)
            {
                if ((uint)y >= (uint)H) continue;
                float sy = y + 0.5f;
                xs.Clear();
                for (int i = 0; i < n; i++)
                {
                    Vector2 a = pts[i], b = pts[(i + 1) % n];
                    if ((a.y <= sy && b.y > sy) || (b.y <= sy && a.y > sy))
                        xs.Add(a.x + (sy - a.y) / (b.y - a.y) * (b.x - a.x));
                }
                xs.Sort();
                for (int k = 0; k + 1 < xs.Count; k += 2)
                {
                    int xa = Math.Max(0, Mathf.CeilToInt(xs[k] - 0.5f)), xb = Math.Min(W - 1, Mathf.FloorToInt(xs[k + 1] - 0.5f));
                    for (int x = xa; x <= xb; x++) Plot(x, y, col(x + 0.5f, sy));
                }
            }
        }

        /// <summary>
        /// Licht-Durchgang für fertige Sprites: unten (am Boden) etwas dunkler, oben heller,
        /// Lichtkante oben links und Eigenschatten unten rechts an der Silhouette.
        /// </summary>
        public void LightPass(float baseY, int d, float rimUp = 1.2f, float rimDown = 0.84f)
        {
            var src = (Color32[])px.Clone();
            int top = H;
            for (int i = 0; i < src.Length; i++) if (src[i].a > 0) { top = i / W; break; }
            float span = Mathf.Max(1, baseY - top);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    var c = src[i];
                    if (c.a == 0) continue;
                    float hy = Mathf.Clamp01((baseY - y) / span);
                    float f = 0.8f + 0.3f * FD.Smooth(hy);
                    bool ul = A(src, x - d, y - d) < 40;
                    bool lr = A(src, x + d, y + d) < 40;
                    if (ul && !lr) f *= rimUp;
                    else if (lr && !ul) f *= rimDown;
                    var o = FD.Shade(c, f);
                    o.a = c.a;
                    px[i] = o;
                }
        }

        byte A(Color32[] src, int x, int y)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H) return 0;
            return src[y * W + x].a;
        }

        /// <summary>Ellipsen-Ring (nur Rand) mit Breite width.</summary>
        public void EllipseRing(float x0, float y0, float w, float h, float width, Color32 c)
        {
            float cx = x0 + w / 2, cy = y0 + h / 2, rx = w / 2, ry = h / 2;
            float irx = Mathf.Max(0.01f, rx - width), iry = Mathf.Max(0.01f, ry - width);
            int ya = Mathf.FloorToInt(y0), yb = Mathf.CeilToInt(y0 + h), xa = Mathf.FloorToInt(x0), xb = Mathf.CeilToInt(x0 + w);
            for (int y = ya; y <= yb; y++)
                for (int x = xa; x <= xb; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float o = dx * dx / (rx * rx) + dy * dy / (ry * ry);
                    float i = dx * dx / (irx * irx) + dy * dy / (iry * iry);
                    if (o <= 1 && i >= 1) Plot(x, y, c);
                }
        }

        static readonly List<float> xs = new List<float>(64);

        /// <summary>Gefülltes Vieleck (Scanline, gerade/ungerade-Regel).</summary>
        public void FillPoly(IList<Vector2> pts, Color32 c)
        {
            int n = pts.Count;
            if (n < 3) return;
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < n; i++) { minY = Mathf.Min(minY, pts[i].y); maxY = Mathf.Max(maxY, pts[i].y); }
            int y0 = Mathf.FloorToInt(minY), y1 = Mathf.CeilToInt(maxY);
            for (int y = y0; y <= y1; y++)
            {
                float sy = y + 0.5f;
                xs.Clear();
                for (int i = 0; i < n; i++)
                {
                    Vector2 a = pts[i], b = pts[(i + 1) % n];
                    if ((a.y <= sy && b.y > sy) || (b.y <= sy && a.y > sy))
                        xs.Add(a.x + (sy - a.y) / (b.y - a.y) * (b.x - a.x));
                }
                xs.Sort();
                for (int k = 0; k + 1 < xs.Count; k += 2)
                {
                    int xa = Mathf.CeilToInt(xs[k] - 0.5f), xb = Mathf.FloorToInt(xs[k + 1] - 0.5f);
                    if (xb >= xa) Span(y, xa, xb, c);
                }
            }
        }

        readonly List<Vector2> quad = new List<Vector2>(4) { Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero };

        /// <summary>Dicke Linie als Viereck (ohne runde Enden).</summary>
        public void ThickLine(Vector2 a, Vector2 b, float w, Color32 c)
        {
            Vector2 d = b - a;
            float L = d.magnitude;
            if (L < 0.001f) { FillCircle(a.x, a.y, w / 2, c); return; }
            Vector2 n = new Vector2(-d.y, d.x) / L * (w / 2);
            quad[0] = a + n; quad[1] = b + n; quad[2] = b - n; quad[3] = a - n;
            FillPoly(quad, c);
        }

        /// <summary>Linienzug; closed = zurück zum ersten Punkt.</summary>
        public void Polyline(IList<Vector2> pts, bool closed, float w, Color32 c)
        {
            int n = pts.Count;
            for (int i = 0; i + 1 < n; i++) ThickLine(pts[i], pts[i + 1], w, c);
            if (closed && n > 2) ThickLine(pts[n - 1], pts[0], w, c);
        }

        /// <summary>Bogen (Ringstück) wie pygame.draw.arc: Winkel mathematisch (0 = rechts, pi/2 = oben).</summary>
        public void Arc(float cx, float cy, float r, float width, float a0, float a1, Color32 c)
        {
            int ya = Mathf.FloorToInt(cy - r), yb = Mathf.CeilToInt(cy + r), xa = Mathf.FloorToInt(cx - r), xb = Mathf.CeilToInt(cx + r);
            float ri = Mathf.Max(0, r - width);
            for (int y = ya; y <= yb; y++)
                for (int x = xa; x <= xb; x++)
                {
                    float dx = x + 0.5f - cx, dy = cy - (y + 0.5f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > r || d < ri) continue;
                    float a = Mathf.Atan2(dy, dx);
                    if (a < 0) a += Mathf.PI * 2;
                    if (a >= a0 && a <= a1) Plot(x, y, c);
                }
        }

        /// <summary>Gefülltes Rechteck mit runden Ecken; border > 0 = nur der Rand.</summary>
        public void RoundRect(float x, float y, float w, float h, float rad, Color32 c, float border = 0)
        {
            rad = Mathf.Min(rad, Mathf.Min(w, h) / 2);
            int ya = Mathf.FloorToInt(y), yb = Mathf.CeilToInt(y + h), xa = Mathf.FloorToInt(x), xb = Mathf.CeilToInt(x + w);
            for (int yy = ya; yy < yb; yy++)
                for (int xx = xa; xx < xb; xx++)
                {
                    float px_ = xx + 0.5f, py = yy + 0.5f;
                    if (!Inside(px_, py, x, y, w, h, rad)) continue;
                    if (border > 0 && Inside(px_, py, x + border, y + border, w - 2 * border, h - 2 * border, Mathf.Max(0, rad - border)))
                        continue;
                    Plot(xx, yy, c);
                }
        }

        static bool Inside(float px, float py, float x, float y, float w, float h, float rad)
        {
            if (w <= 0 || h <= 0) return false;
            if (px < x || py < y || px >= x + w || py >= y + h) return false;
            float cx = Mathf.Clamp(px, x + rad, x + w - rad), cy = Mathf.Clamp(py, y + rad, y + h - rad);
            float dx = px - cx, dy = py - cy;
            return dx * dx + dy * dy <= rad * rad + 0.001f;
        }

        /// <summary>Senkrechter Farbverlauf über die ganze Fläche (bzw. ab Zeile y0).</summary>
        public void VGradient(int y0, int h, Color32 top, Color32 bot)
        {
            for (int y = 0; y < h; y++)
            {
                var c = FD.Mix(top, bot, h > 1 ? y / (float)(h - 1) : 0);
                for (int x = 0; x < W; x++) Plot(x, y0 + y, c);
            }
        }

        /// <summary>Weich auf outW x outH verkleinern (Box-Filter mit Alpha-Gewichtung) und als Textur liefern.</summary>
        public Texture2D ToTexture(int outW, int outH, bool keepReadable = false, bool mips = true)
        {
            outW = Math.Max(1, outW);
            outH = Math.Max(1, outH);
            var data = Downsample(outW, outH);
            // mit Mipmaps: bleibt auch verkleinert gezeichnet glatt (keine Treppen/Flimmern)
            var tex = new Texture2D(outW, outH, TextureFormat.RGBA32, mips)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave, anisoLevel = mips ? 2 : 1,
            };
            tex.SetPixels32(data);
            tex.Apply(mips, !keepReadable);
            return tex;
        }

        /// <summary>Verkleinertes Pixelbild (Zeilen von unten nach oben, wie Unity-Texturen sie erwarten).</summary>
        public Color32[] Downsample(int outW, int outH)
        {
            var outPx = new Color32[outW * outH];
            float fx = W / (float)outW, fy = H / (float)outH;
            for (int oy = 0; oy < outH; oy++)
            {
                int sy0 = (int)(oy * fy), sy1 = Math.Max(sy0 + 1, (int)((oy + 1) * fy));
                for (int ox = 0; ox < outW; ox++)
                {
                    int sx0 = (int)(ox * fx), sx1 = Math.Max(sx0 + 1, (int)((ox + 1) * fx));
                    float r = 0, g = 0, b = 0, a = 0;
                    int n = 0;
                    for (int sy = sy0; sy < sy1 && sy < H; sy++)
                        for (int sx = sx0; sx < sx1 && sx < W; sx++)
                        {
                            var c = px[sy * W + sx];
                            float ca = c.a;
                            r += c.r * ca; g += c.g * ca; b += c.b * ca; a += ca;
                            n++;
                        }
                    Color32 o;
                    if (a <= 0) o = new Color32(0, 0, 0, 0);
                    else o = new Color32((byte)(r / a), (byte)(g / a), (byte)(b / a), (byte)(a / Math.Max(1, n)));
                    outPx[(outH - 1 - oy) * outW + ox] = o;
                }
            }
            return outPx;
        }
    }

    /// <summary>
    /// Zeichenstift im Cartoon-Look (wie Pen in grafik.py): eigene Koordinaten werden verschoben (ox, oy),
    /// skaliert (sc) und mit dem Supersampling-Faktor (k) multipliziert. Formen bekommen eine dunkle Kontur
    /// und Kreise/Ellipsen ein Glanzlicht.
    /// </summary>
    public sealed class Pen
    {
        public readonly Canvas s;
        public float k, ox, oy, sc, ol;
        /// <summary>true = Kugeln/Ellipsen räumlich schattieren und Blätter mit Farbverlauf füllen.</summary>
        public bool shade3d;
        readonly List<Vector2> buf = new List<Vector2>(64);

        public Pen(Canvas s, float k, float ox = 0, float oy = 0, float sc = 1, float ol = 1.2f)
        {
            this.s = s; this.k = k; this.ox = ox; this.oy = oy; this.sc = sc; this.ol = ol;
        }

        public Vector2 P(float x, float y) => new Vector2((ox + x * sc) * k, (oy + y * sc) * k);
        public Vector2 P(Vector2 v) => P(v.x, v.y);
        public float D(float v) => Mathf.Max(1f, v * sc * k);
        public static Color32 Olc(Color32 c) => FD.Shade(c, 0.42f);

        float OL(float o) => float.IsNaN(o) ? ol : o;

        public void Circle(float x, float y, float r, Color32 col, float o = float.NaN, bool hl = true)
        {
            o = OL(o);
            var c = P(x, y);
            if (o > 0) s.FillCircle(c.x, c.y, D(r + o), Olc(col));
            if (shade3d && hl && r >= 1.5f)
            {
                float rr = D(r);
                s.FillEllipseShaded(c.x - rr, c.y - rr, rr * 2, rr * 2, col);
                return;
            }
            s.FillCircle(c.x, c.y, D(r), col);
            if (hl && r >= 3)
            {
                var h = P(x - r * 0.35f, y - r * 0.38f);
                s.FillCircle(h.x, h.y, D(r * 0.3f), FD.Shade(col, 1.35f));
            }
        }

        void EllRect(float x0, float y0, float w, float h, Color32 col)
        {
            var a = P(x0, y0);
            s.FillEllipse(a.x, a.y, D(w), D(h), col);
        }

        public void Ellipse(float x, float y, float w, float h, Color32 col, float o = float.NaN, bool hl = true)
        {
            o = OL(o);
            if (o > 0) EllRect(x - w / 2 - o, y - h / 2 - o, w + 2 * o, h + 2 * o, Olc(col));
            if (shade3d && hl && w > 3 && h > 3)
            {
                var a = P(x - w / 2, y - h / 2);
                s.FillEllipseShaded(a.x, a.y, D(w), D(h), col);
                return;
            }
            EllRect(x - w / 2, y - h / 2, w, h, col);
            if (hl && w > 5 && h > 5) EllRect(x - w * 0.3f, y - h * 0.36f, w * 0.3f, h * 0.22f, FD.Shade(col, 1.3f));
        }

        public void Poly(IList<Vector2> pts, Color32 col, float o = float.NaN)
        {
            o = OL(o);
            var P_ = new List<Vector2>(pts.Count);
            foreach (var q in pts) P_.Add(P(q));
            s.FillPoly(P_, col);
            if (o > 0)
            {
                var oc = Olc(col);
                float w = D(o * 1.4f);
                s.Polyline(P_, true, w, oc);
                foreach (var q in P_) s.FillCircle(q.x, q.y, Mathf.Max(0.5f, w / 2), oc);
            }
        }

        void Stroke(IList<Vector2> pts, float width, Color32 col)
        {
            buf.Clear();
            foreach (var q in pts) buf.Add(P(q));
            s.Polyline(buf, false, width, col);
            foreach (var q in buf) s.FillCircle(q.x, q.y, width / 2, col);
        }

        public void Curve(IList<Vector2> pts, float w, Color32 col, float o = float.NaN)
        {
            o = OL(o);
            if (o > 0) Stroke(pts, D(w + 2 * o), Olc(col));
            Stroke(pts, D(w), col);
        }

        public void Line(Vector2 a, Vector2 b, float w, Color32 col, float o = float.NaN)
        {
            Curve(new[] { a, b }, w, col, o);
        }

        public void Line(float x0, float y0, float x1, float y1, float w, Color32 col, float o = float.NaN)
        {
            Line(new Vector2(x0, y0), new Vector2(x1, y1), w, col, o);
        }

        /// <summary>Blatt vom Stiel (base) zur Spitze (tip): spitz zulaufend, optional gebogen und mit Mittelader.</summary>
        public void Leaf(Vector2 b, Vector2 tip, float width, Color32 col, float o = float.NaN, bool vein = true, float bend = 0)
        {
            float dx = tip.x - b.x, dy = tip.y - b.y;
            float L = Mathf.Sqrt(dx * dx + dy * dy);
            if (L < 1e-6f) L = 1;
            float nx = -dy / L, ny = dx / L;
            var left = new List<Vector2>();
            var right = new List<Vector2>();
            var mid = new List<Vector2>();
            const int n = 12;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float wdt = Mathf.Pow(Mathf.Sin(Mathf.PI * t), 0.75f) * width / 2;
                float off = Mathf.Sin(Mathf.PI * t) * bend;
                float px = b.x + dx * t + nx * off, py = b.y + dy * t + ny * off;
                mid.Add(new Vector2(px, py));
                left.Add(new Vector2(px + nx * wdt, py + ny * wdt));
                right.Add(new Vector2(px - nx * wdt, py - ny * wdt));
            }
            var outline = new List<Vector2>(left);
            for (int i = right.Count - 1; i >= 0; i--) outline.Add(right[i]);
            var half = new List<Vector2>();
            foreach (var q in mid) half.Add(P(q));
            for (int i = right.Count - 1; i >= 0; i--) half.Add(P(right[i]));
            if (shade3d)
            {
                // Verlauf: am Stiel dunkler, zur Spitze heller; die eine Blatthälfte liegt im Schatten
                o = OL(o);
                var pb = P(b);
                var pt = P(tip);
                Vector2 ax = pt - pb;
                float l2 = Mathf.Max(1e-3f, ax.sqrMagnitude);
                Color32 Grad(float x, float y, float dark)
                {
                    float u = Mathf.Clamp01(((x - pb.x) * ax.x + (y - pb.y) * ax.y) / l2);
                    return FD.Shade(col, (0.82f + 0.36f * u) * dark);
                }
                var P_ = new List<Vector2>(outline.Count);
                foreach (var q in outline) P_.Add(P(q));
                s.FillPolyF(P_, (x, y) => Grad(x, y, 1f));
                s.FillPolyF(half, (x, y) => Grad(x, y, 0.84f));
                if (o > 0)
                {
                    var oc = Olc(col);
                    float w = D(o * 1.4f);
                    s.Polyline(P_, true, w, oc);
                    foreach (var q in P_) s.FillCircle(q.x, q.y, Mathf.Max(0.5f, w / 2), oc);
                }
            }
            else
            {
                Poly(outline, col, o);
                s.FillPoly(half, FD.Shade(col, 0.84f));
            }
            if (vein)
            {
                var v = new List<Vector2>();
                for (int i = 0; i < mid.Count - 1; i++) v.Add(P(mid[i]));
                s.Polyline(v, false, Mathf.Max(1, D(0.6f)), FD.Shade(col, 1.25f));
            }
        }
    }
}
