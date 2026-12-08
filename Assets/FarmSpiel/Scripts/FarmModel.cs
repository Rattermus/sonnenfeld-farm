// Sonnenfeld Farm – Objekte auf dem Feld: Pflanze, Feld, Partikel und kleine Effekt-Objekte.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sonnenfeld
{
    /// <summary>Eine Pflanze auf einem Feld: Sorte, Wachstum, Wasser, Dünger und Mutationen.</summary>
    public sealed class Plant
    {
        public int kind;                       // Sorte (Index in PLANTS)
        public float growth;                   // 0 = gerade gesät, 1 = reif
        public float water = 40f;              // Wasserstand in %
        public float fert;                     // restliche Dünger-Wirkzeit in Sekunden
        public float fertMult = 1f;            // so viel schneller wächst sie gedüngt
        public List<string> mutations = new List<string>();
        public float dry;                      // so lange ist sie schon ohne Wasser (s)
        public bool dead, burnt;
        public bool struck;                    // wurde schon einmal vom Blitz getroffen (kein zweites Mal)
        public float pop = 0.45f;              // Restzeit der kleinen "Plopp"-Animation
        public float phase;                    // Versatz fürs Wiegen im Wind

        public Plant(int kind, System.Random rng)
        {
            this.kind = kind;
            phase = (float)(rng.NextDouble() * 6.28);
        }

        public bool Ripe => growth >= 1f && !dead;

        /// <summary>Wachstumsstufe 0-4 für die Grafik (0 = Keimling, 4 = reif).</summary>
        public int Stage
        {
            get
            {
                if (growth >= 1f) return 4;
                if (growth >= 0.7f) return 3;
                if (growth >= 0.4f) return 2;
                if (growth >= 0.15f) return 1;
                return 0;
            }
        }

        public Dictionary<string, object> ToDict()
        {
            return new Dictionary<string, object>
            {
                { "k", kind }, { "g", (double)growth }, { "w", (double)water }, { "f", (double)fert }, { "fm", (double)fertMult },
                { "m", new List<object>(mutations) }, { "d", (double)dry }, { "dead", dead }, { "b", burnt }, { "s", struck },
            };
        }

        public static Plant FromDict(Dictionary<string, object> d, System.Random rng)
        {
            var p = new Plant(Json.Int(d["k"]), rng)
            {
                growth = Json.Float(d["g"]), water = Json.Float(d["w"]), fert = Json.Float(d["f"]), fertMult = Json.Float(d["fm"]),
                dry = Json.Float(d["d"]), dead = Json.Bool(d["dead"]), burnt = Json.Bool(d["b"]), pop = 0f,
            };
            if (d.TryGetValue("s", out var sv)) p.struck = Json.Bool(sv);
            if (p.kind < 0 || p.kind >= FD.PLANTS.Length) throw new FormatException("Unbekannte Pflanzensorte");
            foreach (var m in (List<object>)d["m"])
                if (m is string s && FD.MUT_MULT.ContainsKey(s)) p.mutations.Add(s);
            return p;
        }
    }

    /// <summary>Ein Feld im 8x8-Raster: gekauft?, Pflanze, Licht-Modul und Nässe des Bodens.</summary>
    public sealed class Tile
    {
        public bool owned;
        public Plant plant;
        public int lightMode;                  // 0 nichts, 1 Lampe, 2 Schattennetz, 3 Sonnensegel
        public float wet;                      // Nässe 0-100 (nur Optik)
        public int var;                        // Aussehens-Variante des Bodens (0-3)
        public float anim;                     // Restzeit der Kauf-Animation

        public Tile(int var) { this.var = var; }
    }

    public enum PK { Dot, Drop, Spark, Rocket, Leaf, Ring, Smoke, Seed }

    /// <summary>Ein kleiner Effekt (Funke, Tropfen, Blatt, Rauch …), der fliegt und verblasst.</summary>
    public sealed class Particle
    {
        public float x, y, vx, vy, life, max, size, g, drag, rot, vr;
        public Color32 col;
        public PK kind;

        public Particle(float x, float y, float vx, float vy, float life, float size, Color32 col, PK kind,
                        float g, float drag, System.Random rng)
        {
            this.x = x; this.y = y; this.vx = vx; this.vy = vy;
            this.life = max = life;
            this.size = size; this.col = col; this.kind = kind; this.g = g; this.drag = drag;
            rot = (float)(rng.NextDouble() * 6.28);
            vr = (float)(rng.NextDouble() * 12 - 6);
        }
    }

    /// <summary>Text, der kurz über einer Stelle aufsteigt und verblasst.</summary>
    public sealed class Floater
    {
        public float x, y, life;
        public string text;
        public Color32 col;
    }

    /// <summary>Symbol, das auf einer Bogenbahn zu einem Reiter (oder zum Geldfeld) fliegt.</summary>
    public sealed class Flyer
    {
        public int plantKind = -1;             // Pflanzen-Symbol (oder -1 = Münze)
        public Vector2 a, b;
        public float t, dur;
        public int tab;                        // Ziel-Reiter oder -1 = Geldfeld
    }

    /// <summary>Banner (Ereignis, Level, Skill), das hereingleitet und ausblendet.</summary>
    public sealed class Announce
    {
        public string title, sub, icon;
        public Color32 col;
        public float life, max;
    }

    /// <summary>Blitzstrahl: Zickzack-Hauptlinie, zwei Seitenäste, Restzeit.</summary>
    public sealed class Bolt
    {
        public List<Vector2> main;
        public List<List<Vector2>> forks;
        public float life;
    }

    /// <summary>Lager-Schlüssel: Sorte + sortierte Mutationen.</summary>
    public readonly struct InvKey : IEquatable<InvKey>
    {
        public readonly int kind;
        public readonly string muts;           // Mutationen mit '|' verbunden (sortiert), "" = keine

        public InvKey(int kind, IEnumerable<string> mutations)
        {
            this.kind = kind;
            var l = new List<string>(mutations);
            l.Sort(string.CompareOrdinal);
            muts = string.Join("|", l);
        }

        public string[] Mutations => muts.Length == 0 ? Array.Empty<string>() : muts.Split('|');
        public bool Equals(InvKey o) => kind == o.kind && muts == o.muts;
        public override bool Equals(object obj) => obj is InvKey k && Equals(k);
        public override int GetHashCode() => kind * 397 ^ muts.GetHashCode();
    }
}
