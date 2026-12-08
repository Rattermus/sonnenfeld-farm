// Sonnenfeld Farm – Spieldaten und Spielregeln (Port von farming.py)
// Pflanzen, Mutationen, Ereignisse, Skills, Ausbau, Werkzeuge und kleine Hilfsfunktionen.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Sonnenfeld
{
    public sealed class PlantInfo
    {
        public string id, name, light;
        public int cost, price, time, level;
        public float thirst;
        public Color32 color;

        public PlantInfo(string id, string name, int cost, int price, int time, string light, float thirst, int level, Color32 color)
        {
            this.id = id; this.name = name; this.cost = cost; this.price = price; this.time = time;
            this.light = light; this.thirst = thirst; this.level = level; this.color = color;
        }
    }

    public sealed class EventInfo
    {
        public string name, icon, desc, mut;
        public int weight;
        public float light, growth, drain, mutRate;
        public bool water;
        public Color32 color;
    }

    public sealed class LookInfo
    {
        public Color32 top, bot, tint;
        public float dark, cover;
        public LookInfo(Color32 top, Color32 bot, Color32 tint, float dark, float cover)
        { this.top = top; this.bot = bot; this.tint = tint; this.dark = dark; this.cover = cover; }
    }

    public sealed class SkillInfo
    {
        public string id, name, desc, icon;
        public int br, row, side, cost;
        public string[] req;
    }

    public sealed class UpgradeInfo
    {
        public string id, name, icon, desc;
        public int max;
        public float baseCost, growth;
    }

    public static class FD
    {
        // ------------------------------------------------------------ Layout
        // Das Spiel rechnet intern in 1422 x 800 und wird auf die Bildschirmgröße skaliert.
        public const int W = 1422, H = 800;
        public const int TILE = 72;
        public const int SPRITE_H = TILE + 26;
        public const int GRID_N = 8;
        public const int GRID_W = GRID_N * TILE;
        public const int GRID_X = 160, GRID_Y = 128;
        public static readonly Rect GRID_RECT = new Rect(GRID_X, GRID_Y, GRID_W, GRID_W);
        public const int HORIZON = 108;
        public const int PANEL_X = GRID_X + GRID_W + 44;
        public const int PANEL_Y = 100;
        public const int PANEL_W = W - PANEL_X - 16;
        public const int PANEL_H = H - PANEL_Y - 14;
        public const int TOOLBAR_Y = GRID_Y + GRID_W + 28;
        public const int TOOLBAR_H = 58;
        public static readonly Rect PUMP_RECT = new Rect(GRID_X - 124, GRID_Y + 240, 72, 100);
        public static readonly Vector2 SPRINKLER_POS = new Vector2(GRID_X + GRID_W / 2, GRID_Y + GRID_W / 2);

        // ------------------------------------------------------------ Spielregeln
        public const float DAY_LENGTH = 240f;
        public const float EVENT_INTERVAL = 90f;
        public const float EVENT_DURATION = 40f;
        public const float EVENT_HOLD = 30f;
        public const int START_MONEY = 60;
        public const int FERT_COST = 8;
        public const int FERT_COST_KOMPOST = 0;     // mit dem Skill "Kompost" ist Dünger gratis
        public const float POUR_RATE = 85f;
        public const float WATER_DRAIN = 1.45f;
        public const float DRY_DEATH = 45f;
        public const int TILE_BASE_COST = 40;
        public const float TILE_COST_GROWTH = 1.09f;
        public const int STAR_COST = 3000000;        // Goldener Glücksstern über der Pumpe (Spielziel, doppeltes Geld)
        public const float GOLDEN_CHANCE = 0.02f;
        public const float SAIL_LIGHT = 55f;
        public const float PUMP_TIME = 1.2f;

        public static readonly int[] FPS_OPTIONS = { 60, 120, 144 };
        // Auflösungen: Reihenfolge = Index in den Einstellungen; angezeigt wird nach RES_ORDER
        public static readonly (int w, int h, string label)[] RESOLUTIONS =
            { (1422, 800, "1422 x 800"), (1920, 1080, "1080p"), (2560, 1440, "1440p"), (1920, 1200, "1920 x 1200") };
        public static readonly int[] RES_ORDER = { 0, 1, 3, 2 };

        // Licht 0-100: welcher Bereich ist für welche Licht-Vorliebe perfekt?
        public static readonly Dictionary<string, Vector2> LIGHT_RANGES = new Dictionary<string, Vector2>
        {
            { "Sonne", new Vector2(65, 100) }, { "Halbschatten", new Vector2(35, 75) }, { "Schatten", new Vector2(0, 40) },
        };
        public static readonly string[] LIGHT_MODE_NAME = { "normal", "Lampe", "Schattennetz", "Sonnensegel" };
        public static readonly Dictionary<string, string> LIGHT_ICONS = new Dictionary<string, string>
        {
            { "Sonne", "sun" }, { "Halbschatten", "calm" }, { "Schatten", "moon" },
        };

        // ------------------------------------------------------------ Pflanzen
        public static readonly PlantInfo[] PLANTS =
        {
            new PlantInfo("weizen", "Weizen", 5, 12, 30, "Sonne", 1.0f, 1, C(232, 198, 90)),
            new PlantInfo("mais", "Mais", 12, 30, 45, "Sonne", 1.1f, 2, C(250, 215, 60)),
            new PlantInfo("karotte", "Karotte", 18, 42, 55, "Halbschatten", 1.0f, 3, C(240, 130, 40)),
            new PlantInfo("salat", "Salat", 25, 60, 60, "Halbschatten", 1.3f, 4, C(130, 215, 95)),
            new PlantInfo("kartoffel", "Kartoffel", 35, 85, 75, "Sonne", 0.9f, 5, C(196, 156, 100)),
            new PlantInfo("tomate", "Tomate", 50, 125, 90, "Sonne", 1.2f, 6, C(230, 50, 50)),
            new PlantInfo("erdbeere", "Erdbeere", 70, 175, 100, "Halbschatten", 1.2f, 7, C(225, 40, 80)),
            new PlantInfo("kuerbis", "Kürbis", 110, 280, 130, "Sonne", 1.3f, 8, C(240, 140, 25)),
            new PlantInfo("melone", "Wassermelone", 170, 440, 160, "Sonne", 1.6f, 9, C(60, 170, 70)),
            new PlantInfo("mondblume", "Mondblume", 260, 700, 190, "Schatten", 0.8f, 10, C(168, 150, 255)),
            new PlantInfo("drachenfrucht", "Drachenfrucht", 360, 980, 210, "Sonne", 0.7f, 11, C(238, 62, 146)),
            new PlantInfo("sternorchidee", "Sternorchidee", 520, 1500, 240, "Halbschatten", 1.2f, 12, C(255, 112, 196)),
            // Endspiel-Pflanzen: kleinerer Gewinn pro Ernte, damit man nicht in einer Runde Millionen macht
            new PlantInfo("sonnenblume", "Sonnenblume", 700, 1650, 260, "Sonne", 1.1f, 13, C(255, 198, 40)),
            new PlantInfo("blaubeere", "Blaubeere", 900, 2100, 280, "Halbschatten", 1.2f, 14, C(84, 104, 214)),
            new PlantInfo("lavendel", "Lavendel", 1150, 2650, 300, "Sonne", 0.6f, 15, C(164, 124, 226)),
            new PlantInfo("leuchtpilz", "Leuchtpilz", 1450, 3350, 320, "Schatten", 1.0f, 16, C(96, 230, 214)),
            new PlantInfo("ananas", "Ananas", 1850, 4250, 340, "Sonne", 0.8f, 17, C(246, 196, 56)),
            new PlantInfo("weintraube", "Weintraube", 2350, 5400, 360, "Halbschatten", 1.3f, 18, C(136, 64, 160)),
            new PlantInfo("kristallrose", "Kristallrose", 3000, 6900, 380, "Schatten", 1.4f, 19, C(150, 222, 255)),
            new PlantInfo("goldlotus", "Goldlotus", 3800, 8700, 400, "Halbschatten", 1.5f, 20, C(255, 170, 64)),
        };

        /// <summary>Preis, um eine Pflanze im Samen-Shop freizuschalten (Weizen ist von Anfang an frei).</summary>
        public static int PlantUnlockCost(int kind) => kind == 0 ? 0 : RoundTens(PLANTS[kind].cost * 12);

        /// <summary>
        /// Erfahrung pro Ernte: günstige Pflanzen wie bisher (Preis/3), teure deutlich weniger,
        /// damit man die besten Pflanzen nicht im Eiltempo erreicht.
        /// </summary>
        public static int HarvestXp(int kind)
        {
            double price = PLANTS[kind].price;
            double xp = price <= 60 ? price / 3.0 : 20 * Math.Pow(price / 60.0, 0.42);
            return Math.Max(1, (int)Math.Round(xp));
        }

        // ------------------------------------------------------------ Mutationen (Preis-Multiplikator, Farbe; Regenbogen = wechselnde Farbe)
        public static readonly string[] MUTATION_NAMES = { "Nass", "Sonnengeküsst", "Gefroren", "Elektrisiert", "Golden", "Regenbogen" };
        public static readonly Dictionary<string, float> MUT_MULT = new Dictionary<string, float>
        {
            { "Nass", 2.0f }, { "Sonnengeküsst", 2.5f }, { "Gefroren", 3.0f }, { "Elektrisiert", 5.0f }, { "Golden", 8.0f }, { "Regenbogen", 10.0f },
        };
        public static readonly Dictionary<string, Color32> MUT_COLOR = new Dictionary<string, Color32>
        {
            { "Nass", C(90, 170, 255) }, { "Sonnengeküsst", C(255, 150, 50) }, { "Gefroren", C(170, 235, 255) },
            { "Elektrisiert", C(255, 240, 70) }, { "Golden", C(255, 210, 0) },
        };

        // ------------------------------------------------------------ Wetter-Ereignisse
        public static readonly EventInfo[] EVENT_LIST =
        {
            Ev("Regen", 26, -35, 1.15f, 0.0f, true, C(130, 180, 255), "rain", "Alles wird gegossen · Chance auf Mutation 'Nass' (x2)", "Nass", 0.006f),
            Ev("Gewitter", 18, -45, 1.0f, 0.0f, true, C(190, 170, 255), "storm", "Blitze! Zerstören Pflanzen oder machen sie 'Elektrisiert' (x5)", "Nass", 0.003f),
            Ev("Hitzewelle", 14, 30, 1.0f, 2.2f, false, C(255, 150, 70), "heat", "Pflanzen trocknen schnell aus · Chance auf 'Sonnengeküsst' (x2.5)", "Sonnengeküsst", 0.005f),
            Ev("Frost", 12, -10, 0.4f, 0.5f, false, C(180, 230, 255), "frost", "Wachstum stark verlangsamt · Chance auf 'Gefroren' (x3)", "Gefroren", 0.006f),
            Ev("Sonniger Tag", 14, 20, 1.5f, 1.2f, false, C(255, 222, 90), "sunny", "Alles wächst 50% schneller", "Sonnengeküsst", 0.0015f),
            Ev("Heuschrecken", 10, 0, 1.0f, 1.0f, false, C(190, 220, 90), "locust", "Ein Schwarm frisst deine Pflanzen! (Vogelscheuche hilft)", null, 0f),
            Ev("Regenbogen", 6, 5, 1.3f, 1.0f, false, C(255, 140, 230), "rainbow", "Selten! Chance auf Mutation 'Regenbogen' (x10)", "Regenbogen", 0.004f),
        };
        public static readonly Dictionary<string, EventInfo> EVENTS = new Dictionary<string, EventInfo>();

        // Aussehen des Himmels je Wetter ("" = kein Ereignis)
        public static readonly Dictionary<string, LookInfo> WEATHER_LOOK = new Dictionary<string, LookInfo>
        {
            { "", new LookInfo(C(92, 162, 236), C(198, 230, 250), C(255, 255, 255), 0.0f, 0.35f) },
            { "Regen", new LookInfo(C(112, 128, 152), C(168, 180, 196), C(196, 204, 222), 0.55f, 1.0f) },
            { "Gewitter", new LookInfo(C(64, 68, 96), C(122, 126, 148), C(150, 152, 186), 1.0f, 1.0f) },
            { "Hitzewelle", new LookInfo(C(110, 170, 236), C(252, 222, 168), C(255, 232, 196), 0.0f, 0.08f) },
            { "Frost", new LookInfo(C(150, 184, 226), C(228, 240, 252), C(214, 232, 255), 0.2f, 0.7f) },
            { "Sonniger Tag", new LookInfo(C(76, 158, 242), C(206, 236, 255), C(255, 252, 236), 0.0f, 0.12f) },
            { "Heuschrecken", new LookInfo(C(140, 164, 150), C(214, 218, 176), C(232, 236, 208), 0.3f, 0.5f) },
            { "Regenbogen", new LookInfo(C(100, 170, 240), C(206, 232, 250), C(255, 250, 252), 0.1f, 0.45f) },
        };

        // ------------------------------------------------------------ Skilltree
        public static readonly (string name, Color32 col)[] SKILL_BRANCHES =
        {
            ("Wasser", C(110, 180, 255)), ("Licht", C(255, 226, 110)), ("Wachstum", C(130, 226, 110)), ("Handel", C(255, 170, 80)),
            ("Ernte", C(236, 196, 96)), ("Wetter", C(176, 156, 255)), ("Technik", C(150, 200, 214)), ("Wissen", C(236, 140, 206)),
        };
        public const int SKILL_PAGE_SIZE = 4;          // Kategorien pro Seite im Skilltree

        public static readonly SkillInfo[] SKILLS =
        {
            Sk("kanne1", "Große Kanne", "Die Gießkanne reicht für 6 statt 3 Pflanzen", "can", 0, 0, 0, 1),
            Sk("brause1", "Brause", "Gießt 5 Felder auf einmal (Kreuzform)", "drop", 0, 1, -1, 1, "kanne1"),
            Sk("kanne2", "Riesenkanne", "Die Gießkanne reicht für 10 Pflanzen", "can", 0, 1, 1, 1, "kanne1"),
            Sk("brause2", "Breitbrause", "Gießt 9 Felder auf einmal (3x3)", "drop", 0, 2, -1, 2, "brause1"),
            Sk("sprinkler1", "Sprinkler", "Sprinkler in der Feldmitte bewässert alles leicht", "sprinkler", 0, 2, 1, 2, "kanne2"),
            Sk("sprinkler2", "Sprinkler II", "Der Sprinkler gießt doppelt so viel", "sprinkler", 0, 3, 0, 2, "brause2", "sprinkler1"),
            Sk("licht", "Lichttechnik", "Lampen (+40 Licht) & Schattennetze (-40 Licht)", "bulb", 1, 0, 0, 1),
            Sk("lampe1", "Helle Lampe", "Lampen geben +60 Licht", "bulb", 1, 1, -1, 1, "licht"),
            Sk("netz1", "Dichtes Netz", "Schattennetze nehmen -60 Licht", "moon", 1, 1, 1, 1, "licht"),
            // Licht hat 6 Reihen: das Sonnensegel sitzt direkt unter Heller Lampe und Dichtem Netz
            Sk("segel", "Sonnensegel", "Segel geben immer perfekten Halbschatten – Tag, Nacht, jedes Wetter", "sail", 1, 2, 0, 2, "lampe1", "netz1"),
            Sk("lampe2", "Sonnenlampe", "Lampen geben +80 Licht – wie die Mittagssonne", "sun", 1, 3, -1, 2, "lampe1"),
            Sk("schutznetz", "Schutznetz", "Netze schützen vor Hitze und Pflanzen darunter trocknen 30% langsamer aus", "storm", 1, 3, 1, 2, "netz1"),
            Sk("vollspektrum", "Vollspektrum", "Pflanzen unter Lampen wachsen 25% schneller", "sunny", 1, 4, 0, 2, "lampe2", "schutznetz"),
            Sk("erde1", "Bessere Erde", "+20% Wachstum", "soil", 2, 0, 0, 1),
            Sk("erde2", "Gute Erde", "Nochmal +20% Wachstum (gesamt +40%)", "soil", 2, 1, -1, 1, "erde1"),
            Sk("duenger1", "Superdünger", "Dünger wirkt x1,8 für 60 Sekunden", "fert", 2, 1, 1, 1, "erde1"),
            Sk("erde3", "Schwarzerde", "Nochmal +20% Wachstum (gesamt +60%)", "soil", 2, 2, -1, 2, "erde2"),
            Sk("duenger2", "Wunderdünger", "Dünger wirkt x2,2 für 80 Sekunden", "fert", 2, 2, 1, 2, "duenger1"),
            Sk("kompost", "Kompost", "Dünger ist gratis (statt " + FERT_COST + " $)", "seedbag", 2, 3, 0, 2, "erde3", "duenger2"),
            Sk("markt1", "Marktstand", "+15% Verkaufspreis", "coins", 3, 0, 0, 1),
            Sk("markt2", "Händler", "Nochmal +15% Verkaufspreis (gesamt +30%)", "coins", 3, 1, -1, 2, "markt1"),
            Sk("scheuche", "Vogelscheuche", "Verjagt die meisten Heuschrecken", "scarecrow", 3, 1, 1, 1, "markt1"),
            Sk("markt3", "Großhandel", "Nochmal +15% Verkaufspreis (gesamt +45%)", "coins", 3, 2, -1, 2, "markt2"),
            Sk("blitz", "Blitzableiter", "Blitze zerstören keine Pflanzen mehr", "storm", 3, 2, 1, 2, "scheuche"),
            Sk("glueck", "Glücksklee", "Mutationen 50% häufiger, Golden 4% statt 2%", "clover", 3, 3, 0, 2, "markt3", "blitz"),
            // 5. Reihe
            Sk("kanne3", "Mega-Kanne", "Die Gießkanne reicht für 15 Pflanzen", "can", 0, 4, -1, 2, "sprinkler2"),
            Sk("tropf", "Tröpfchen", "Alle Pflanzen verlieren 25% weniger Wasser", "drop", 0, 4, 1, 2, "sprinkler2"),
            Sk("photosynthese", "Photosynthese", "Pflanzen mit perfektem Licht wachsen 15% schneller", "sun", 1, 5, -1, 2, "vollspektrum"),
            Sk("nachtbluete", "Nachtblüte", "Schatten-Pflanzen wachsen nachts 30% schneller", "moon", 1, 5, 1, 2, "vollspektrum"),
            Sk("erde4", "Zaubererde", "Nochmal +20% Wachstum (gesamt +80%)", "soil", 2, 4, -1, 2, "kompost"),
            Sk("duenger3", "Turbodünger", "Dünger wirkt x2,6 für 100 Sekunden", "fert", 2, 4, 1, 2, "kompost"),
            Sk("markt4", "Exporteur", "Nochmal +15% Verkaufspreis (gesamt +60%)", "coins", 3, 4, -1, 2, "glueck"),
            Sk("magnet", "Mutationsmagnet", "Mutationen nochmal 50% häufiger, Golden 6%", "flask", 3, 4, 1, 2, "glueck"),

            // ---- Seite 2 ----
            // Ernte
            Sk("ernte1", "Fleißige Hände", "+10% Erfahrung pro Ernte", "sickle", 4, 0, 0, 1),
            Sk("doppel1", "Doppelernte", "10% Chance, dass du doppelt erntest", "cart", 4, 1, -1, 1, "ernte1"),
            Sk("nachsaat", "Nachsaat", "25% Chance, dass du beim Ernten das Saatgut zurückbekommst", "sowbag", 4, 1, 1, 1, "ernte1"),
            Sk("doppel2", "Reiche Ernte", "Doppelernte-Chance 20%", "cart", 4, 2, -1, 2, "doppel1"),
            Sk("ernte2", "Erntedank", "Nochmal +15% Erfahrung pro Ernte", "sickle", 4, 2, 1, 2, "nachsaat"),
            Sk("meister", "Meisterbauer", "Nochmal +20% Erfahrung pro Ernte", "medal", 4, 3, 0, 2, "doppel2", "ernte2"),
            Sk("doppel3", "Füllhorn", "Doppelernte-Chance 30%", "cart", 4, 4, -1, 2, "meister"),
            Sk("autosaat", "Auto-Saat", "Nach der Ernte wird dieselbe Sorte automatisch neu gesät (im Samen-Reiter an/aus)", "sowbag", 4, 4, 1, 2, "meister"),
            // Wetter
            Sk("frostschutz", "Frostschutz", "Frost bremst das Wachstum nur noch auf 70% statt 40%", "frost", 5, 0, 0, 1),
            Sk("hitzeschild", "Hitzeschild", "Hitzewellen trocknen nur noch x1,4 statt x2,2 aus", "heat", 5, 1, -1, 1, "frostschutz"),
            Sk("regenmacher", "Regenmacher", "Regen kommt doppelt so oft", "rain", 5, 1, 1, 1, "frostschutz"),
            Sk("sonnenkult", "Sonnenanbeter", "Sonnige Tage: Pflanzen wachsen 90% statt 50% schneller", "sunny", 5, 2, -1, 2, "hitzeschild"),
            Sk("sturmjaeger", "Sturmjäger", "Bei Gewitter schlagen Blitze doppelt so oft ein", "storm", 5, 2, 1, 2, "regenmacher"),
            Sk("regenbogenjaeger", "Regenbogenjäger", "Regenbogen kommt 3x so oft", "rainbow", 5, 3, 0, 2, "sonnenkult", "sturmjaeger"),
            Sk("wetterglueck", "Wetterglück", "Wetter-Mutationen doppelt so häufig", "clover", 5, 4, -1, 2, "regenbogenjaeger"),
            Sk("wetterwechsel", "Wetterwechsel", "Ereignisse kommen alle 60 statt 90 Sekunden", "cloud", 5, 4, 1, 2, "regenbogenjaeger"),
            // Technik
            Sk("pumpe1", "Schnelle Pumpe", "Pumpen geht 50% schneller", "motor", 6, 0, 0, 1),
            Sk("strahl", "Starker Strahl", "Gießen geht 50% schneller", "can", 6, 1, -1, 1, "pumpe1"),
            Sk("vermessung1", "Feldvermesser", "Neue Felder 15% günstiger", "field", 6, 1, 1, 1, "pumpe1"),
            Sk("pumpe2", "Motorpumpe", "Pumpen geht nochmal doppelt so schnell", "motor", 6, 2, -1, 2, "strahl"),
            Sk("vermessung2", "Landvermesser", "Neue Felder nochmal 15% günstiger", "field", 6, 2, 1, 2, "vermessung1"),
            Sk("regentonne", "Regentonne", "Bei Regen und Gewitter füllt sich die Gießkanne von selbst", "drop", 6, 3, 0, 2, "pumpe2", "vermessung2"),
            Sk("langzeit", "Langzeitdünger", "Dünger wirkt 50% länger", "fert", 6, 4, -1, 2, "regentonne"),
            Sk("solar", "Solarlampen", "Pflanzen unter Lampen wachsen nochmal 20% schneller", "bulb", 6, 4, 1, 2, "regentonne"),
            // Wissen
            Sk("saat1", "Saatgutkunde", "Samen 15% günstiger", "seedbag", 7, 0, 0, 1),
            Sk("botanik", "Botanik", "Neue Pflanzen freischalten kostet 25% weniger", "book", 7, 1, -1, 1, "saat1"),
            Sk("saat2", "Saatgutbank", "Samen nochmal 15% günstiger", "seedbag", 7, 1, 1, 1, "saat1"),
            Sk("lehre", "Lehrbuch", "+15% Erfahrung pro Ernte", "book", 7, 2, -1, 2, "botanik"),
            Sk("genetik", "Genetik", "Mutationen sind 20% mehr wert", "flask", 7, 2, 1, 2, "saat2"),
            Sk("forschung", "Forschung", "Alle Pflanzen wachsen 10% schneller", "star", 7, 3, 0, 2, "lehre", "genetik"),
            Sk("weisheit", "Weisheit", "Gibt sofort 3 Skillpunkte zurück", "trophy", 7, 4, -1, 2, "forschung"),
            Sk("kreuzung", "Kreuzung", "Mutierte Pflanzen geben doppelte Erfahrung", "rainbow", 7, 4, 1, 2, "forschung"),
        };
        public static readonly Dictionary<string, SkillInfo> SKILL_BY_ID = new Dictionary<string, SkillInfo>();

        // Umrechnung alter Spielstände (Upgrade-Stufen -> Skills)
        public static readonly Dictionary<string, string[]> OLD_UPGRADE_MAP = new Dictionary<string, string[]>
        {
            { "kanne", new[] { "brause1", "brause2" } }, { "erde", new[] { "erde1", "erde2", "erde3" } },
            { "duenger", new[] { "duenger1", "duenger2" } }, { "sprinkler", new[] { "sprinkler1", "sprinkler2" } },
            { "licht", new[] { "licht" } }, { "markt", new[] { "markt1", "markt2", "markt3" } },
            { "blitz", new[] { "blitz" } }, { "scheuche", new[] { "scheuche" } },
        };

        public static readonly (float mult, float dur)[] FERT_LEVELS = { (1.5f, 45f), (1.8f, 60f), (2.2f, 80f), (2.6f, 100f) };
        public static readonly float[] SPRINKLER = { 0f, 1.1f, 2.2f };
        public static readonly int[] CAN_SIZES = { 3, 6, 10, 15 };
        // Licht-Werkzeug: (Modus, Name, Symbol) – in dieser Reihenfolge wechselt das Mausrad
        public static readonly (int mode, string label, string icon)[] LIGHT_CHOICES =
            { (1, "Lampe", "bulb"), (3, "Segel", "sail"), (2, "Netz", "moon"), (0, "Entfernen", "cross") };

        // Werkzeuge am Mauszeiger (nur Optik)
        public const float BAG_SIZE = 46f;
        public const float BAG_MOUTH = BAG_SIZE * 9.5f / 32f;
        public const float SOW_HOLD = 0.35f;
        public static readonly Color32[] SEED_COLS = { C(238, 208, 140), C(214, 176, 104), C(246, 226, 170) };
        public const float SICKLE_SIZE = 52f;
        public static readonly Vector2 SICKLE_GRIP = new Vector2(-9f * SICKLE_SIZE / 32f, 12f * SICKLE_SIZE / 32f);
        public const float SICKLE_REACH = 45f;
        public static readonly float SICKLE_TIP = Mathf.Atan2(-15.85f, 22.63f);
        public const float SWING_ANGLE = 72f;
        public const float SWING_TIME = 0.42f;

        // ------------------------------------------------------------ Ausbau (mit Geld gekauft)
        public static readonly UpgradeInfo[] FARM_UPGRADES =
        {
            Up("guete", "Gütesiegel", "medal", 10, 1500, 1.8f, "+8% Verkaufswert für alle Pflanzen pro Stufe"),
            Up("labor", "Mutationslabor", "flask", 5, 5000, 2.2f, "Mutations-Boni wirken pro Stufe 15% stärker"),
            Up("motor", "Motorpumpe", "motor", 2, 1500, 5.0f, "Die Pumpe füllt die Kanne doppelt / dreifach so schnell"),
            Up("saat", "Großeinkauf", "cart", 3, 1500, 3.0f, "Samen kosten pro Stufe 10% weniger"),
            Up("almanach", "Bauern-Almanach", "book", 5, 1500, 2.5f, "+20% Erfahrung (XP) pro Stufe – bis zu +100%"),
        };
        public static readonly Dictionary<string, UpgradeInfo> FARM_UPG_BY_ID = new Dictionary<string, UpgradeInfo>();

        // ------------------------------------------------------------ Werkzeuge und Reiter
        public static readonly (string name, string icon, string desc)[] TOOLS =
        {
            ("Säen", "seedbag", "Pflanzt den gewählten Samen (Auswahl rechts im Shop)"),
            ("Gießen", "can", "Maustaste gedrückt halten – die Kanne neigt sich und gießt. Auffüllen an der Pumpe!"),
            ("Düngen", "fert", "Lässt Pflanzen eine Zeit lang schneller wachsen"),
            ("Sichel", "sickle", "Erntet reife Pflanzen und entfernt abgestorbene"),
            ("Licht", "bulb", "Lampe / Netz setzen oder entfernen – Mausrad oder Taste 5 wechselt. Halten zum Ziehen"),
            ("Kaufen", "field", "Kauft angrenzende Felder – gedrückt halten und ziehen kauft mehrere"),
            ("Hacke", "hoe", "Entfernt Pflanzen (nicht reife) – gedrückt halten zum Ziehen"),
        };
        public const int T_SOW = 0, T_WATER = 1, T_FERT = 2, T_HARVEST = 3, T_LIGHT = 4, T_BUY = 5, T_HOE = 6;
        public static int N_TOOLS => TOOLS.Length;

        public static readonly (string name, string icon)[] TABS =
            { ("Samen", "seedbag"), ("Skills", "star"), ("Lager", "box"), ("Ausbau", "coins"), ("Ziele", "trophy") };
        public const int TAB_SEEDS = 0, TAB_SKILLS = 1, TAB_INV = 2, TAB_SHOP = 3, TAB_GOALS = 4;

        // ------------------------------------------------------------ Farben
        public static readonly Color32 C_TEXT = C(248, 240, 222);
        public static readonly Color32 C_DIM = C(186, 172, 150);
        public static readonly Color32 C_GOLD = C(255, 208, 70);
        public static readonly Color32 C_GOOD = C(120, 226, 110);
        public static readonly Color32 C_BAD = C(255, 110, 96);
        public static readonly Color32 C_BLUE = C(110, 180, 255);
        public static readonly (Color32 top, Color32 bot) C_ROW = (C(86, 68, 50), C(70, 55, 41));
        public static readonly (Color32 top, Color32 bot) C_ROW_HOVER = (C(104, 84, 60), C(84, 66, 48));
        public static readonly (Color32 top, Color32 bot) C_ROW_SEL = (C(122, 96, 56), C(96, 74, 44));

        static FD()
        {
            foreach (var e in EVENT_LIST) EVENTS[e.name] = e;
            foreach (var s in SKILLS) SKILL_BY_ID[s.id] = s;
            foreach (var u in FARM_UPGRADES) FARM_UPG_BY_ID[u.id] = u;
        }

        static EventInfo Ev(string name, int weight, float light, float growth, float drain, bool water, Color32 color,
                            string icon, string desc, string mut, float rate)
        {
            return new EventInfo
            {
                name = name, weight = weight, light = light, growth = growth, drain = drain, water = water,
                color = color, icon = icon, desc = desc, mut = mut, mutRate = rate,
            };
        }

        static SkillInfo Sk(string id, string name, string desc, string icon, int br, int row, int side, int cost, params string[] req)
        {
            return new SkillInfo { id = id, name = name, desc = desc, icon = icon, br = br, row = row, side = side, cost = cost, req = req };
        }

        static UpgradeInfo Up(string id, string name, string icon, int max, float baseCost, float growth, string desc)
        {
            return new UpgradeInfo { id = id, name = name, icon = icon, max = max, baseCost = baseCost, growth = growth, desc = desc };
        }

        // ------------------------------------------------------------ Hilfsfunktionen
        public static Color32 C(int r, int g, int b, int a = 255) => new Color32((byte)r, (byte)g, (byte)b, (byte)a);

        /// <summary>1 Punkt zum Start, 1 pro Level-Aufstieg, +1 Bonus alle 5 Level; ab Level 21 je 3 Punkte pro Level.</summary>
        public static int TotalSkillPoints(int level) => 1 + (level - 1) + level / 5 + 2 * Math.Max(0, level - 20);

        /// <summary>Erfahrungspunkte für den nächsten Level-Aufstieg (ab Level 20 deutlich steiler).</summary>
        public static int XpNeed(int level) => (int)(25 * Math.Pow(level, 1.38) * (level > 20 ? 1 + (level - 20) * 0.2 : 1));

        /// <summary>Wachstums-Faktor bei Licht L: perfekt x1, bis 20 daneben x0,55, sonst x0,2.</summary>
        public static float LightFactor(string pref, float L, out string word)
        {
            var r = LIGHT_RANGES[pref];
            if (L >= r.x && L <= r.y) { word = "perfekt"; return 1f; }
            float d = L < r.x ? r.x - L : L - r.y;
            if (d <= 20) { word = "geht so"; return 0.55f; }
            word = "schlecht";
            return 0.2f;
        }

        /// <summary>Geldbetrag mit Tausenderpunkten, z. B. 12.500 $.</summary>
        public static string FmtMoney(double v)
        {
            long n = (long)v;
            return n.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", ".") + " $";
        }

        /// <summary>Sekunden als Text h:mm:ss.</summary>
        public static string FmtTime(double sec)
        {
            long s = (long)sec;
            return $"{s / 3600}:{s % 3600 / 60:00}:{s % 60:00}";
        }

        /// <summary>Regenbogenfarbe, die mit der Zeit t durch alle Farbtöne wandert.</summary>
        public static Color32 Rainbow(float t, float offset = 0f)
        {
            float h = Mathf.Repeat(t * 120f + offset, 360f) / 360f;
            return (Color32)Color.HSVToRGB(h, 0.65f, 1f);
        }

        /// <summary>Anzeigefarbe einer Mutation (Regenbogen wechselt ständig die Farbe).</summary>
        public static Color32 MutColor(string name, float t)
        {
            return MUT_COLOR.TryGetValue(name, out var c) ? c : Rainbow(t);
        }

        public static Color32 Shade(Color32 c, float f)
        {
            if (f <= 1f) return C((int)(c.r * f), (int)(c.g * f), (int)(c.b * f), c.a);
            f -= 1f;
            return C((int)(c.r + (255 - c.r) * f), (int)(c.g + (255 - c.g) * f), (int)(c.b + (255 - c.b) * f), c.a);
        }

        public static Color32 Mix(Color32 a, Color32 b, float t)
        {
            t = Mathf.Clamp01(t);
            return C((int)(a.r + (b.r - a.r) * t), (int)(a.g + (b.g - a.g) * t), (int)(a.b + (b.b - a.b) * t));
        }

        public static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        /// <summary>Python-artiges Runden auf Zehner (round(x, -1)).</summary>
        public static int RoundTens(double x) => (int)(Math.Round(x / 10.0, MidpointRounding.ToEven) * 10);
    }
}
