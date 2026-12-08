// Sonnenfeld Farm – ein 2D-Farming-Spiel (C#-Port des Python/pygame-Spiels farming.py).
//
// Ziel: Besitze alle 64 Felder, schalte den ganzen Skilltree frei, ernte alle 20 Sorten,
// ernte 25 mutierte Pflanzen – und hol dir dann den Goldenen Glücksstern (doppeltes Geld)!
//
// Steuerung
//   Linksklick / Ziehen   Werkzeug auf Feld anwenden (Gießen: Maustaste gedrückt halten)
//   Klick auf die Pumpe   Gießkanne auffüllen
//   1-7                   Werkzeug wählen (Säen, Gießen, Düngen, Sichel, Licht, Kaufen, Hacke)
//   Mausrad / 5           Lichtmodul wechseln (Lampe, Segel, Netz, Entfernen)
//   V                     Alles verkaufen
//   H                     Hilfe ein/aus
//   O                     Einstellungen
//   F11 / F3              Vollbild / FPS-Zähler
//   E                     (Test) Ereignis sofort auslösen
//   ESC                   Speichern & zum Titelbildschirm
//
// Aufbau: FarmGame.cs = Zustand, Spiellogik und Eingabe; FarmGame.Draw.cs = Zeichnen.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using static Sonnenfeld.FD;

namespace Sonnenfeld
{
    public partial class FarmGame : MonoBehaviour
    {
        // ------------------------------------------------------------ Einstellungen
        sealed class Settings
        {
            public bool fullscreen = true;     // die fertige App startet im Vollbild
            public int res;
            public float music = 0.5f;
            public int fps = 120;
            public bool showFps;
        }

        Settings settings;
        string settingsFile, saveFile;
        FarmMusic music;
        bool draggingSlider;
        float fpsSmooth = 60f;

        // ------------------------------------------------------------ Spielstand
        int money;
        float moneyDisp;
        int level, xp;
        HashSet<string> skills = new HashSet<string>();
        int skillPoints;
        Dictionary<string, int> farmUpg = new Dictionary<string, int>();
        Dictionary<string, int> upg = new Dictionary<string, int>();
        int canMax;
        float pumpTotal = PUMP_TIME;
        float can, pumping, pumpHint, canTilt, streamHold;
        float hoeSwing, fertTimer;              // Animationen von Hacke und Dünger (1 -> 0)
        Vector2 hoeAt, fertAt;
        bool pouring, emptyWarned;
        int lightChoice = 1;
        float sprayAngle;
        float sowTimer, bagTilt, swing;
        Dictionary<InvKey, int> inventory = new Dictionary<InvKey, int>();
        Tile[,] tiles = new Tile[GRID_N, GRID_N];
        float clock;
        int day;
        float eventTimer;
        string evName;                         // laufendes Ereignis oder null
        float eventLeft;
        int tool, seed, tab;
        readonly List<(string text, Color32 col)> log = new List<(string, Color32)>();
        // Statistik / Ziele
        int harvests, mutHarvests;
        HashSet<int> harvestedKinds = new HashSet<int>();
        HashSet<int> unlockedPlants = new HashSet<int> { 0 };   // im Samen-Shop mit Geld freigeschaltete Sorten
        long earned;
        float playtime;
        int eventsSeen;
        bool won;
        int wonDay;
        float wonTime;

        // ------------------------------------------------------------ Effekte
        List<Particle> parts = new List<Particle>();
        List<Vector4> drops = new List<Vector4>();          // x, y, Tempo, Aufschlag-Höhe
        List<Vector4> flakes = new List<Vector4>();         // x, y, Tempo, Phase (w); Boden in flakeGround
        List<float> flakeGround = new List<float>();
        List<Floater> floats = new List<Floater>();
        List<Flyer> flyers = new List<Flyer>();
        List<Vector3> locusts = new List<Vector3>();
        Vector2 swarm;
        float flash;
        Bolt bolt;
        float strikeTimer, locustTimer;
        int locustEaten;                        // so viele Pflanzen hat der aktuelle Schwarm schon gefressen
        const int LOCUST_MAX = 3;               // mehr frisst ein Schwarm nie
        Announce announce;
        float autosave;
        bool mouseDown;
        Vector2Int? lastTile;
        float[] tabPulse = new float[TABS.Length];
        float moneyPulse, levelPulse, rocketTimer;

        // ------------------------------------------------------------ Anzeige / Deko
        string mode = "title";                 // "title", "game", "settings" oder "win"
        string prevMode = "title";
        bool showHelp;
        float confirmNew;
        bool hasSave;
        float t;                               // laufende Zeit (für Animationen)
        Vector2 mouse;
        Vector2 lastMouseScreen;
        readonly System.Random rng = new System.Random();
        readonly System.Random deco = new System.Random(4711);
        readonly List<Vector4> stars = new List<Vector4>();      // x, y, Phase, Größe
        readonly List<float[]> clouds = new List<float[]>();     // x, y, Form, Tempo, Sichtbarkeits-Schwelle
        readonly List<Vector3> fireflies = new List<Vector3>();
        readonly List<(Vector3 p, Color32 c)> butterflies = new List<(Vector3, Color32)>();
        Color lookTop, lookBot, lookTint;
        float lookDark, lookCover;
        bool ready;

        // ================================================================ Start
        void Awake()
        {
            Application.runInBackground = true;
            settingsFile = Path.Combine(Application.persistentDataPath, "einstellungen.json");
            saveFile = Path.Combine(Application.persistentDataPath, "spielstand.json");
            settings = LoadSettings();
            ApplyDisplay();
        }

        void Start()
        {
            Gx.Init();
            Gx.Layout();
            // Grafik-Qualität: auf großen Bildschirmen doppelt so fein zeichnen
            int maxH = Mathf.Max(Screen.height, Screen.currentResolution.height);
            // Stufe = wie oft größer als 800 Pixel (1080p/1440p -> 2, 4K -> 3)
            Art.Build(Mathf.Clamp(Mathf.CeilToInt(maxH / 800f), 1, 3));
            music = new FarmMusic(gameObject);
            music.SetVolume(settings.music);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }

            for (int i = 0; i < 90; i++)
                stars.Add(new Vector4(rng.Next(W), rng.Next(0, HORIZON), Rnd(0, 6.28f), rng.Next(3) == 2 ? 2 : 1));
            var order = Enumerable.Range(0, 10).OrderBy(_ => rng.Next()).ToArray();
            for (int i = 0; i < 10; i++)
                clouds.Add(new[] { Rnd(-100, W), Rnd(4, 62), i, Rnd(6, 16), order[i] / 10f });
            for (int i = 0; i < 26; i++)
                fireflies.Add(new Vector3(Rnd(0, PANEL_X), Rnd(HORIZON, H), Rnd(0, 6.28f)));
            var bcols = new[] { C(255, 200, 80), C(255, 255, 255), C(240, 140, 200), C(140, 190, 255) };
            for (int i = 0; i < 4; i++)
                butterflies.Add((new Vector3(Rnd(0, PANEL_X), Rnd(HORIZON + 40, H - 80), Rnd(0, 6.28f)), bcols[rng.Next(4)]));
            var look = WEATHER_LOOK[""];
            lookTop = look.top; lookBot = look.bot; lookTint = look.tint;
            lookDark = look.dark; lookCover = look.cover;

            NewGame();
            hasSave = Load();
            mode = "title";
            prevMode = "title";
            // nach einem Skript-Neuladen im Editor direkt weiterspielen
            if (PlayerPrefs.GetInt(RESUME_KEY, 0) == 1)
            {
                PlayerPrefs.DeleteKey(RESUME_KEY);
                if (hasSave) mode = "game";
            }
            ready = true;
        }

        // ---------------------------------------------------------------- Skript-Neuladen im Editor
        // Ändert man Skripte, während das Spiel läuft, lädt Unity den Code neu: dabei gehen Grafiken und
        // Spielzustand verloren. Deshalb vorher speichern und danach die Szene neu starten.
        const string RESUME_KEY = "FarmSpiel_resume";
#if UNITY_EDITOR
        void OnEnable() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
        void OnDisable() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= BeforeReload;

        void BeforeReload()
        {
            if (!ready) return;
            if (mode == "game" || mode == "settings") { Save(); PlayerPrefs.SetInt(RESUME_KEY, 1); }
            PlayerPrefs.Save();
        }
#endif

        /// <summary>true, wenn nach einem Neuladen des Codes die Grafiken fehlen -> Szene neu starten.</summary>
        bool LostAfterReload()
        {
            if (!ready || Art.white != null) return false;
            ready = false;
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
            return true;
        }

        // ================================================================ Einstellungen & Anzeige
        Settings LoadSettings()
        {
            var st = new Settings();
            try
            {
                if (File.Exists(settingsFile))
                {
                    var d = (Dictionary<string, object>)Json.Parse(File.ReadAllText(settingsFile));
                    st.fullscreen = Json.Bool(Json.Get(d, "fullscreen") ?? false);
                    st.res = Mathf.Clamp(Json.Int(Json.Get(d, "res") ?? 0.0), 0, RESOLUTIONS.Length - 1);
                    st.music = Mathf.Clamp01(Json.Float(Json.Get(d, "music") ?? 0.5));
                    int fps = Json.Int(Json.Get(d, "fps") ?? 120.0);
                    if (Array.IndexOf(FPS_OPTIONS, fps) >= 0) st.fps = fps;
                    st.showFps = Json.Bool(Json.Get(d, "show_fps") ?? false);
                }
            }
            catch (Exception) { }
            return st;
        }

        void SaveSettings()
        {
            try
            {
                var d = new Dictionary<string, object>
                {
                    { "fullscreen", settings.fullscreen }, { "res", settings.res }, { "music", (double)settings.music },
                    { "fps", settings.fps }, { "show_fps", settings.showFps },
                };
                File.WriteAllText(settingsFile, Json.Write(d));
            }
            catch (Exception) { }
        }

        /// <summary>Fenster bzw. Vollbild in der gewählten Auflösung; Bildrate setzen.</summary>
        void ApplyDisplay()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = settings.fps;
#if !UNITY_EDITOR
            var (rw, rh, _) = RESOLUTIONS[settings.res];
            int dw = Display.main.systemWidth, dh = Display.main.systemHeight;
            if (settings.fullscreen)
            {
                // randloses Vollbild in Monitorauflösung: Alt+Tab ist sofort und flackerfrei
                Screen.SetResolution(dw, dh, FullScreenMode.FullScreenWindow);
            }
            else
            {
                // Platz lassen für Titelleiste und Taskleiste (auch bei Windows-Skalierung 125-150 %)
                float k = Mathf.Min(1f, (dw - 40f) / rw, (dh - 160f) / rh);
                Screen.SetResolution((int)(rw * k), (int)(rh * k), FullScreenMode.Windowed);
            }
#endif
        }

        void ChangeSetting(string key, object value)
        {
            switch (key)
            {
                case "fullscreen": settings.fullscreen = (bool)value; ApplyDisplay(); break;
                case "res": settings.res = (int)value; ApplyDisplay(); break;
                case "fps": settings.fps = (int)value; ApplyDisplay(); break;
                case "show_fps": settings.showFps = (bool)value; break;
                case "music": settings.music = (float)value; music?.SetVolume(settings.music); break;
            }
            SaveSettings();
        }

        // ================================================================ Zustand
        /// <summary>Alles auf Anfang: Startgeld, die mittleren 3x3 Felder gehören dir, leeres Lager.</summary>
        void NewGame()
        {
            money = START_MONEY;
            moneyDisp = START_MONEY;
            level = 1;
            xp = 0;
            skills = new HashSet<string>();
            skillPoints = TotalSkillPoints(1);
            farmUpg = FARM_UPGRADES.ToDictionary(u => u.id, u => 0);
            pumpTotal = PUMP_TIME;
            RecomputeUpgrades();
            can = canMax;
            pumping = 0;
            pumpHint = 0;
            canTilt = 0;
            pouring = false;
            emptyWarned = false;
            lightChoice = 1;
            sprayAngle = 0;
            sowTimer = 0;
            bagTilt = 0;
            swing = 0;
            hoeSwing = 0;
            fertTimer = 0;
            unlockedPlants = new HashSet<int> { 0 };
            autoSowOn = true;
            inventory = new Dictionary<InvKey, int>();
            for (int r = 0; r < GRID_N; r++)
                for (int c = 0; c < GRID_N; c++)
                    tiles[r, c] = new Tile(rng.Next(4));
            for (int r = 2; r < 5; r++)
                for (int c = 2; c < 5; c++)
                    tiles[r, c].owned = true;
            clock = DAY_LENGTH * 0.12f;
            day = 1;
            eventTimer = EVENT_INTERVAL;
            evName = null;
            eventLeft = 0;
            tool = T_SOW;
            seed = 0;
            tab = 0;
            log.Clear();
            harvests = 0;
            mutHarvests = 0;
            harvestedKinds = new HashSet<int>();
            earned = 0;
            playtime = 0;
            eventsSeen = 0;
            won = false;
            wonDay = 0;
            wonTime = 0;
            parts.Clear();
            drops.Clear();
            flakes.Clear();
            flakeGround.Clear();
            floats.Clear();
            flyers.Clear();
            locusts.Clear();
            for (int i = 0; i < 34; i++) locusts.Add(new Vector3(Rnd(0, 6.28f), Rnd(10, 80), Rnd(1.5f, 3)));
            swarm = new Vector2(GRID_X + GRID_W / 2f, GRID_Y + GRID_W / 2f);
            flash = 0;
            bolt = null;
            strikeTimer = 3;
            locustTimer = 5;
            announce = null;
            autosave = 30;
            mouseDown = false;
            lastTile = null;
            tabPulse = new float[TABS.Length];
            moneyPulse = 0;
            levelPulse = 0;
            rocketTimer = 0;
            Msg("Willkommen auf deiner Farm! Pflanze Weizen und gieße ihn.", C_GOLD);
        }

        /// <summary>Spielstand als JSON speichern (gleiches Format wie das Python-Spiel).</summary>
        void Save()
        {
            var tileRows = new List<object>();
            for (int r = 0; r < GRID_N; r++)
            {
                var row = new List<object>();
                for (int c = 0; c < GRID_N; c++)
                {
                    var tl = tiles[r, c];
                    row.Add(new Dictionary<string, object>
                    {
                        { "o", tl.owned }, { "l", tl.lightMode }, { "v", tl.var }, { "p", tl.plant?.ToDict() },
                    });
                }
                tileRows.Add(row);
            }
            var inv = new List<object>();
            foreach (var kv in inventory)
                inv.Add(new List<object> { kv.Key.kind, new List<object>(kv.Key.Mutations), kv.Value });
            var sortedSkills = skills.ToList();
            sortedSkills.Sort(string.CompareOrdinal);
            var kinds = harvestedKinds.ToList();
            kinds.Sort();
            var data = new Dictionary<string, object>
            {
                { "version", 3 }, { "money", money }, { "level", level }, { "xp", xp }, { "skills", sortedSkills.Cast<object>().ToList() },
                { "skill_points", skillPoints }, { "can", (double)can },
                { "farm_upg", farmUpg.ToDictionary(kv => kv.Key, kv => (object)kv.Value) },
                { "clock", (double)clock }, { "day", day }, { "event_timer", (double)eventTimer }, { "event", evName },
                { "event_left", (double)eventLeft }, { "seed", seed }, { "inventory", inv }, { "tiles", tileRows },
                {
                    "stats", new Dictionary<string, object>
                    {
                        { "harvests", harvests }, { "mut", mutHarvests }, { "kinds", kinds.Cast<object>().ToList() },
                        { "unlocked", unlockedPlants.OrderBy(k => k).Cast<object>().ToList() }, { "autosow", autoSowOn },
                        { "earned", earned }, { "playtime", (double)playtime }, { "events", eventsSeen },
                        { "won", won }, { "won_day", wonDay }, { "won_time", (double)wonTime },
                    }
                },
            };
            try
            {
                File.WriteAllText(saveFile, Json.Write(data));
                hasSave = true;
            }
            catch (Exception e)
            {
                Msg("Speichern fehlgeschlagen: " + e.Message, C_BAD);
            }
        }

        /// <summary>Spielstand laden (auch von älteren Versionen). Bei kaputter Datei beginnt ein neues Spiel.</summary>
        bool Load()
        {
            if (!File.Exists(saveFile)) return false;
            try
            {
                var d = (Dictionary<string, object>)Json.Parse(File.ReadAllText(saveFile));
                money = Json.Int(d["money"]);
                level = Json.Int(d["level"]);
                xp = Json.Int(d["xp"]);
                moneyDisp = money;
                if (d.ContainsKey("skills"))
                {
                    skills = new HashSet<string>(((List<object>)d["skills"]).OfType<string>().Where(s => SKILL_BY_ID.ContainsKey(s)));
                    skillPoints = Json.Int(Json.Get(d, "skill_points") ?? 0.0);
                    // neue Punkte-Regel (3 pro Level ab 21) auch für schon erreichte Level nachreichen
                    int earned = TotalSkillPoints(level) + (skills.Contains("weisheit") ? 3 : 0) - skills.Sum(s => SKILL_BY_ID[s].cost);
                    if (earned > skillPoints) skillPoints = earned;
                }
                else
                {
                    // alter Spielstand: gekaufte Upgrade-Stufen in Skills umwandeln
                    skills = new HashSet<string>();
                    if (Json.Get(d, "upgrades") is Dictionary<string, object> old)
                        foreach (var kv in old)
                            if (OLD_UPGRADE_MAP.TryGetValue(kv.Key, out var ids))
                                foreach (var id in ids.Take(Json.Int(kv.Value))) skills.Add(id);
                    var stack = new Stack<string>(skills);
                    while (stack.Count > 0)
                        foreach (var parent in SKILL_BY_ID[stack.Pop()].req)
                            if (skills.Add(parent)) stack.Push(parent);
                    int spent = skills.Sum(s => SKILL_BY_ID[s].cost);
                    skillPoints = Math.Max(0, TotalSkillPoints(level) - spent);
                }
                var fu = Json.Get(d, "farm_upg") as Dictionary<string, object> ?? new Dictionary<string, object>();
                farmUpg = FARM_UPGRADES.ToDictionary(u => u.id, u => Mathf.Clamp(Json.Int(Json.Get(fu, u.id) ?? 0.0), 0, u.max));
                // Sortenzucht gibt es nicht mehr: ausgegebenes Geld zurückerstatten
                int refund = 0;
                if (Json.Get(d, "breed") is List<object> breed)
                    for (int k = 0; k < Math.Min(breed.Count, PLANTS.Length); k++)
                    {
                        int lv = Mathf.Clamp(Json.Int(breed[k]), 0, 5);
                        for (int i = 0; i < lv; i++) refund += RoundTens(PLANTS[k].price * 25 * Math.Pow(1.9, i));
                    }
                RecomputeUpgrades();
                can = Mathf.Min(canMax, Json.Float(Json.Get(d, "can") ?? (double)canMax));
                clock = Json.Float(d["clock"]);
                day = Json.Int(d["day"]);
                eventTimer = Mathf.Min(EventInterval(), Json.Float(d["event_timer"]));
                evName = d["event"] is string en && EVENTS.ContainsKey(en) ? en : null;
                eventLeft = Json.Float(d["event_left"]);
                seed = Mathf.Clamp(Json.Int(Json.Get(d, "seed") ?? 0.0), 0, PLANTS.Length - 1);
                inventory = new Dictionary<InvKey, int>();
                foreach (List<object> e in (List<object>)d["inventory"])
                {
                    var key = new InvKey(Json.Int(e[0]), ((List<object>)e[1]).OfType<string>());
                    inventory[key] = (inventory.TryGetValue(key, out int n0) ? n0 : 0) + Json.Int(e[2]);
                }
                var rows = (List<object>)d["tiles"];
                for (int r = 0; r < rows.Count && r < GRID_N; r++)
                {
                    var row = (List<object>)rows[r];
                    for (int c = 0; c < row.Count && c < GRID_N; c++)
                    {
                        var td = (Dictionary<string, object>)row[c];
                        var tl = tiles[r, c];
                        tl.owned = Json.Bool(td["o"]);
                        tl.lightMode = Mathf.Clamp(Json.Int(td["l"]), 0, 3);
                        if (td.TryGetValue("v", out var v)) tl.var = Mathf.Clamp(Json.Int(v), 0, 3);
                        tl.plant = td["p"] is Dictionary<string, object> pd ? Plant.FromDict(pd, rng) : null;
                    }
                }
                var st = Json.Get(d, "stats") as Dictionary<string, object> ?? new Dictionary<string, object>();
                harvests = Json.Int(Json.Get(st, "harvests") ?? 0.0);
                mutHarvests = Json.Int(Json.Get(st, "mut") ?? 0.0);
                harvestedKinds = new HashSet<int>((Json.Get(st, "kinds") as List<object> ?? new List<object>()).Select(Json.Int));
                harvestedKinds.RemoveWhere(k => k < 0 || k >= PLANTS.Length);
                autoSowOn = !(Json.Get(st, "autosow") is bool aso) || aso;
                if (Json.Get(st, "unlocked") is List<object> ul)
                    unlockedPlants = new HashSet<int>(ul.Select(Json.Int).Where(k => k >= 0 && k < PLANTS.Length));
                else
                {
                    // älterer Spielstand: schon genutzte Sorten bleiben frei, der Rest wird mit Geld freigeschaltet
                    unlockedPlants = new HashSet<int>(harvestedKinds);
                    foreach (var tl in tiles) if (tl.plant != null) unlockedPlants.Add(tl.plant.kind);
                    unlockedPlants.Add(seed);
                }
                unlockedPlants.Add(0);
                if (!unlockedPlants.Contains(seed)) seed = 0;
                earned = (long)Json.Double(Json.Get(st, "earned") ?? 0.0);
                playtime = Json.Float(Json.Get(st, "playtime") ?? 0.0);
                eventsSeen = Json.Int(Json.Get(st, "events") ?? 0.0);
                won = Json.Bool(Json.Get(st, "won") ?? false);
                wonDay = Json.Int(Json.Get(st, "won_day") ?? 0.0);
                wonTime = Json.Float(Json.Get(st, "won_time") ?? 0.0);
                log.Clear();
                Msg($"Spielstand geladen – Tag {day}", C_GOLD);
                if (refund > 0)
                {
                    money += refund;
                    Msg($"Sortenzucht entfernt – {FmtMoney(refund)} zurückerstattet", C_GOLD);
                }
                return true;
            }
            catch (Exception e)
            {
                NewGame();
                Msg($"Spielstand defekt, neues Spiel ({e.Message})", C_BAD);
                return false;
            }
        }

        // ================================================================ Helfer
        float Rnd(float a, float b) => (float)(a + rng.NextDouble() * (b - a));
        static float Rnd(System.Random r, float a, float b) => (float)(a + r.NextDouble() * (b - a));
        T Pick<T>(IList<T> list) => list[rng.Next(list.Count)];

        void Msg(string text, Color32 color)
        {
            if (log.Count > 0 && log[log.Count - 1].text == text) return;
            log.Add((text, color));
            if (log.Count > 40) log.RemoveRange(0, log.Count - 40);
        }

        void Msg(string text) => Msg(text, C_TEXT);

        void FloatText(float x, float y, string text, Color32 color)
        {
            floats.Add(new Floater { x = x, y = y, text = text, col = color, life = 1.5f });
        }

        static Rect TileRect(int r, int c) => new Rect(GRID_X + c * TILE, GRID_Y + r * TILE, TILE, TILE);

        static bool TileAt(Vector2 pos, out int r, out int c)
        {
            float x = pos.x - GRID_X, y = pos.y - GRID_Y;
            if (x >= 0 && x < GRID_W && y >= 0 && y < GRID_W)
            {
                r = (int)(y / TILE);
                c = (int)(x / TILE);
                return true;
            }
            r = c = -1;
            return false;
        }

        /// <summary>Uhrzeit von 0 bis 24 (der Spieltag beginnt um 6 Uhr).</summary>
        float Hour() => Mathf.Repeat(6 + clock / DAY_LENGTH * 24, 24);

        /// <summary>Sonnenstand 0..1: zwischen 6 und 20 Uhr ein Bogen mit Höhepunkt am Mittag, nachts 0.</summary>
        float Daylight()
        {
            float h = Hour();
            return h >= 6 && h <= 20 ? Mathf.Sin(Mathf.PI * (h - 6) / 14) : 0f;
        }

        /// <summary>Licht ohne Module (0-100): Tageszeit plus Wetter.</summary>
        float AmbientLight()
        {
            float b = 8 + 92 * Daylight();
            if (evName != null) b += EVENTS[evName].light;
            return Mathf.Clamp(b, 0, 100);
        }

        /// <summary>Licht auf einem Feld mit Lampe oder Netz; das Sonnensegel gibt immer genau Halbschatten.</summary>
        float TileLight(Tile tile)
        {
            if (tile.lightMode == 3) return SAIL_LIGHT;
            return Mathf.Clamp(AmbientLight() + LightMod(tile.lightMode), 0, 100);
        }

        float LightMod(int m)
        {
            if (m == 1) return 40 + 20 * U("lampe");
            if (m == 2) return -(40 + 20 * U("netz"));
            return 0;
        }

        int U(string key) => upg.TryGetValue(key, out int v) ? v : 0;
        bool S(string id) => skills.Contains(id);
        int SN(params string[] ids) => ids.Count(skills.Contains);

        /// <summary>Erfahrungs-Multiplikator aus Skills (Ernte- und Wissen-Zweig) und Almanach.</summary>
        double XpMult(bool mutated) => (1 + 0.2 * FU("almanach"))
            * (1 + (S("ernte1") ? 0.10 : 0) + (S("ernte2") ? 0.15 : 0) + (S("meister") ? 0.20 : 0) + (S("lehre") ? 0.15 : 0))
            * (mutated && S("kreuzung") ? 2 : 1);

        /// <summary>Chance auf doppelte Ernte (Ernte-Zweig).</summary>
        double DoubleHarvestChance() => S("doppel3") ? 0.30 : S("doppel2") ? 0.20 : S("doppel1") ? 0.10 : 0;

        /// <summary>Freischaltpreis einer Pflanze mit Botanik-Skill.</summary>
        int UnlockPrice(int kind) => RoundTens(PlantUnlockCost(kind) * (S("botanik") ? 0.75 : 1.0));

        float EventInterval() => S("wetterwechsel") ? 60f : EVENT_INTERVAL;
        int FU(string key) => farmUpg.TryGetValue(key, out int v) ? v : 0;

        int OwnedCount()
        {
            int n = 0;
            foreach (var tl in tiles) if (tl.owned) n++;
            return n;
        }

        /// <summary>Preis des nächsten Feldes (jedes weitere Feld ist 9 % teurer).</summary>
        int TileCost() => (int)(TILE_BASE_COST * Math.Pow(TILE_COST_GROWTH, OwnedCount() - 9) * (1 - 0.15 * SN("vermessung1", "vermessung2")));

        bool AdjacentOwned(int r, int c)
        {
            foreach (var (dr, dc) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int rr = r + dr, cc = c + dc;
                if (rr >= 0 && rr < GRID_N && cc >= 0 && cc < GRID_N && tiles[rr, cc].owned) return true;
            }
            return false;
        }

        /// <summary>Verkaufspreis einer Ernte (Sorte + Mutationen); das Mutationslabor verstärkt die Boni.</summary>
        int SellValue(int kind, IEnumerable<string> muts)
        {
            float bonus = (1 + 0.15f * FU("labor")) * (S("genetik") ? 1.2f : 1f);
            float mm = 1f + muts.Sum(m => MUT_MULT[m] - 1f) * bonus;
            return (int)Math.Round(PlantValue(kind) * mm * (won ? 2 : 1));    // Glücksstern: doppeltes Geld
        }

        int SellValue(InvKey k) => SellValue(k.kind, k.Mutations);

        /// <summary>Grundpreis einer Sorte mit Marktstand-Skills und Gütesiegel.</summary>
        double PlantValue(int kind) => PLANTS[kind].price * (1 + 0.15 * U("markt")) * (1 + 0.08 * FU("guete"));

        int SeedCost(int kind) => Math.Max(1, (int)Math.Round(PLANTS[kind].cost * (1 - 0.1 * FU("saat")) * (1 - 0.15 * SN("saat1", "saat2"))));

        int FarmUpgCost(string uid)
        {
            var u = FARM_UPG_BY_ID[uid];
            return RoundTens(u.baseCost * Math.Pow(u.growth, FU(uid)));
        }

        bool BuyFarmUpg(string uid)
        {
            var u = FARM_UPG_BY_ID[uid];
            int lvl = FU(uid);
            if (lvl >= u.max)
            {
                Msg($"{u.name} ist schon auf der höchsten Stufe.", C_DIM);
                return false;
            }
            int cost = FarmUpgCost(uid);
            if (money < cost)
            {
                Msg($"{u.name} kostet {FmtMoney(cost)}.", C_BAD);
                return false;
            }
            money -= cost;
            farmUpg[uid] = lvl + 1;
            Msg($"Ausbau: {u.name} Stufe {lvl + 1}", C_GOOD);
            announce = new Announce { title = $"{u.name} {lvl + 1}", sub = u.desc, col = C_GOLD, icon = u.icon, life = 2.4f, max = 2.4f };
            return true;
        }

        /// <summary>Ist das die einzige noch lebende Pflanze auf dem Feld?</summary>
        bool IsLastLiving(Plant p)
        {
            if (p == null || p.dead) return false;
            for (int r = 0; r < GRID_N; r++)
                for (int c = 0; c < GRID_N; c++)
                {
                    var q = tiles[r, c].plant;
                    if (q != null && q != p && !q.dead) return false;
                }
            return true;
        }

        List<Vector2Int> LivingPlants()
        {
            var l = new List<Vector2Int>();
            for (int r = 0; r < GRID_N; r++)
                for (int c = 0; c < GRID_N; c++)
                    if (tiles[r, c].plant != null && !tiles[r, c].plant.dead) l.Add(new Vector2Int(r, c));
            return l;
        }

        /// <summary>Die fünf Ziele als (Name, Beschreibung, erreicht, nötig, Symbol).</summary>
        List<(string title, string desc, int v, int max, string icon)> Goals()
        {
            return new List<(string, string, int, int, string)>
            {
                ("Großgrundbesitzer", "Besitze alle 64 Felder", OwnedCount(), 64, "field"),
                ("Meisterbauer", "Schalte den ganzen Skilltree frei", skills.Count, SKILLS.Length, "star"),
                ("Sammler", $"Ernte jede der {PLANTS.Length} Pflanzensorten", harvestedKinds.Count, PLANTS.Length, "box"),
                ("Mutationsforscher", "Ernte 25 mutierte Pflanzen", Math.Min(mutHarvests, 25), 25, "rainbow"),
                ("Ausbaumeister", "Baue im Ausbau-Reiter alles voll aus", FARM_UPGRADES.Sum(u => FU(u.id)), FARM_UPGRADES.Sum(u => u.max), "medal"),
            };
        }

        bool GoalsDone() => Goals().All(g => g.v >= g.max);

        // ================================================================ Skilltree
        void RecomputeUpgrades()
        {
            int N(params string[] ids) => ids.Count(i => skills.Contains(i));
            upg = new Dictionary<string, int>
            {
                { "kanne", N("brause1", "brause2") }, { "erde", N("erde1", "erde2", "erde3", "erde4") },
                { "duenger", N("duenger1", "duenger2", "duenger3") }, { "sprinkler", N("sprinkler1", "sprinkler2") },
                { "licht", N("licht") }, { "markt", N("markt1", "markt2", "markt3", "markt4") }, { "blitz", N("blitz") },
                { "scheuche", N("scheuche") }, { "glueck", N("glueck", "magnet") }, { "lampe", N("lampe1", "lampe2") },
                { "netz", N("netz1") }, { "schutznetz", N("schutznetz") }, { "vollspektrum", N("vollspektrum") },
                { "kompost", N("kompost") }, { "segel", N("segel") }, { "tropf", N("tropf") },
                { "photosynthese", N("photosynthese") }, { "nachtbluete", N("nachtbluete") },
            };
            canMax = CAN_SIZES[N("kanne1", "kanne2", "kanne3")];
        }

        /// <summary>"owned", "ready" (freischaltbar), "open" (Voraussetzungen ok, zu wenig Punkte) oder "locked".</summary>
        string SkillState(string sid)
        {
            if (skills.Contains(sid)) return "owned";
            var sk = SKILL_BY_ID[sid];
            if (!sk.req.All(skills.Contains)) return "locked";
            return skillPoints >= sk.cost ? "ready" : "open";
        }

        void UnlockSkill(string sid)
        {
            var sk = SKILL_BY_ID[sid];
            string st = SkillState(sid);
            if (st == "owned") return;
            if (st == "locked")
            {
                var names = string.Join(", ", sk.req.Where(r => !skills.Contains(r)).Select(r => SKILL_BY_ID[r].name));
                Msg($"{sk.name} braucht zuerst: {names}", C_BAD);
                return;
            }
            if (st == "open")
            {
                Msg($"{sk.name} kostet {sk.cost} Skillpunkt(e) – du hast {skillPoints}.", C_BAD);
                return;
            }
            int oldMax = canMax;
            skillPoints -= sk.cost;
            skills.Add(sid);
            if (sid == "weisheit") skillPoints += 3;
            RecomputeUpgrades();
            if (canMax > oldMax) can += canMax - oldMax;
            Msg($"Skill freigeschaltet: {sk.name}", C_GOOD);
            var bc = SKILL_BRANCHES[sk.br].col;
            announce = new Announce { title = sk.name, sub = sk.desc, col = bc, icon = sk.icon, life = 2.8f, max = 2.8f };
            var p = SkillPos(sk);
            Burst(p.x, p.y, 30, () => Pick(new[] { C_GOLD, bc, C(255, 255, 230) }), 140, PK.Spark, 0.9f, 3);
        }

        int skillPage;                                   // welche Seite des Skilltrees angezeigt wird

        static int SkillPages => (SKILL_BRANCHES.Length + SKILL_PAGE_SIZE - 1) / SKILL_PAGE_SIZE;
        static bool OnSkillPage(SkillInfo sk, int page) => sk.br / SKILL_PAGE_SIZE == page;

        /// <summary>Knöpfe zum Umschalten der Skilltree-Seiten (rechts im Kopf).</summary>
        Rect SkillPageRect(int i)
        {
            float top = ContentY();
            const float w = 104;
            float right = PANEL_X + PANEL_W - 12 - 6;
            return new Rect(right - (SkillPages - i) * (w + 6), top + 4, w, 28);
        }

        static readonly Dictionary<int, int> branchRows = new Dictionary<int, int>();
        static int BranchRows(int br)
        {
            if (!branchRows.TryGetValue(br, out int n))
                branchRows[br] = n = SKILLS.Where(s => s.br == br).Max(s => s.row) + 1;
            return n;
        }

        Vector2 SkillPos(SkillInfo sk)
        {
            float top = ContentY();
            float bw = (PANEL_W - 24) / (float)SKILL_PAGE_SIZE;
            float x = PANEL_X + 12 + bw * (sk.br % SKILL_PAGE_SIZE + 0.5f) + sk.side * 38;
            // Zweige mit 6 Reihen (Licht) rücken enger zusammen und ohne Versatz, damit alles in die Spalte passt
            bool tall = BranchRows(sk.br) > 5;
            float y = tall ? top + 92 + sk.row * 68
                           : top + 100 + sk.row * 76 + (sk.side == 1 ? 18 : 0);
            return new Vector2((int)x, (int)y);
        }

        // ================================================================ Pumpe & Gießen
        void StartPump()
        {
            if (pumping > 0) return;
            if (can >= canMax)
            {
                Msg("Die Gießkanne ist schon voll.", C_DIM);
                return;
            }
            pumpTotal = PUMP_TIME / (1 + FU("motor")) / ((S("pumpe1") ? 1.5f : 1f) * (S("pumpe2") ? 2f : 1f));
            pumping = pumpTotal;
            tool = T_WATER;
        }

        int FertCost() => U("kompost") > 0 ? FERT_COST_KOMPOST : FERT_COST;

        /// <summary>Felder, die ein Guss trifft: 1, Kreuz (5) oder 3x3 (9) – je nach Brause-Skill.</summary>
        List<Vector2Int> WaterArea(int r, int c)
        {
            int lvl = U("kanne");
            var area = new List<Vector2Int>();
            if (lvl == 0) area.Add(new Vector2Int(0, 0));
            else if (lvl == 1)
                area.AddRange(new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) });
            else
                for (int a = -1; a <= 1; a++)
                    for (int b = -1; b <= 1; b++)
                        area.Add(new Vector2Int(a, b));
            var o = new List<Vector2Int>();
            foreach (var d in area)
            {
                int rr = r + d.x, cc = c + d.y;
                if (rr >= 0 && rr < GRID_N && cc >= 0 && cc < GRID_N) o.Add(new Vector2Int(rr, cc));
            }
            return o;
        }

        List<Vector2Int> PourTargets(int r, int c)
        {
            var o = new List<Vector2Int>();
            foreach (var rc in WaterArea(r, c))
            {
                var tl = tiles[rc.x, rc.y];
                var p = tl.plant;
                if (tl.owned && p != null && !p.dead && !p.Ripe && p.water < 98f) o.Add(rc);
            }
            return o;
        }

        static Vector2 SpoutTip(float mx, float my) => new Vector2(mx + 2, my - 30);

        Vector2 CanCenter(float mx, float my, float tilt)
        {
            float a = (14 + 46 * tilt) * Mathf.Deg2Rad;
            const float ox = 28f, oy = -12f;
            float rx = ox * Mathf.Cos(a) - oy * Mathf.Sin(a), ry = ox * Mathf.Sin(a) + oy * Mathf.Cos(a);
            var tip = SpoutTip(mx, my);
            return new Vector2(tip.x - rx, tip.y - ry);
        }

        /// <summary>Lage des Saatsacks: Mittelpunkt und Drehwinkel (Grad gegen den Uhrzeigersinn).</summary>
        (Vector2 c, float ang) BagPose(float mx, float my)
        {
            float tilt = Smooth(bagTilt);
            float ang = 12 + 88 * tilt + Mathf.Sin(t * 38) * 7 * tilt;
            return (new Vector2(mx + 24, my - 28), ang);
        }

        Vector4 BagMouth(float mx, float my)
        {
            var (c, ang) = BagPose(mx, my);
            float a = ang * Mathf.Deg2Rad;
            float dx = -Mathf.Sin(a), dy = -Mathf.Cos(a);
            return new Vector4(c.x + dx * BAG_MOUTH, c.y + dy * BAG_MOUTH, dx, dy);
        }

        const float HOE_TIME = 0.36f, HOE_HIT = 0.42f, FERT_TIME = 0.75f;

        /// <summary>Drehung der Hacke (Grad im Uhrzeigersinn) beim Fortschritt u (0..1): ausholen, zuschlagen, zurück.</summary>
        static float HoeAngle(float u)
        {
            if (u < 0.28f) return -50 * Smooth(u / 0.28f);
            if (u < HOE_HIT) return -50 + 78 * (1 - Mathf.Pow(1 - (u - 0.28f) / (HOE_HIT - 0.28f), 2));
            if (u < 0.62f) return 28 - 4 * Mathf.Sin((u - HOE_HIT) / 0.2f * Mathf.PI);
            return 28 * (1 - Smooth((u - 0.62f) / 0.38f));
        }

        /// <summary>Düngersack: Kippwinkel (Grad gegen den Uhrzeigersinn) und Öffnung, aus der die Körnchen fallen.</summary>
        float FertAngle()
        {
            float u = 1 - fertTimer;
            float tilt = u < 0.2f ? Smooth(u / 0.2f) : u > 0.8f ? 1 - Smooth((u - 0.8f) / 0.2f) : 1;
            return 10 + 95 * tilt + Mathf.Sin(t * 34) * 8 * tilt;
        }

        Vector2 FertMouth(float mx, float my)
        {
            float a = FertAngle() * Mathf.Deg2Rad;
            var c = new Vector2(mx + 22, my - 30);
            return new Vector2(c.x - Mathf.Sin(a) * 15, c.y - Mathf.Cos(a) * 15);
        }

        /// <summary>Drehung der Sichel (Grad im Uhrzeigersinn) beim Schwung-Fortschritt u (0..1).</summary>
        static float SickleAngle(float u)
        {
            if (u < 0.3f) return SWING_ANGLE * (1 - Mathf.Pow(1 - u / 0.3f, 3));
            return SWING_ANGLE * (1 - Smooth((u - 0.3f) / 0.7f));
        }

        void UpdateHandTools(float dt)
        {
            sowTimer = Mathf.Max(0, sowTimer - dt);
            float goal = sowTimer > 0 ? 1 : 0;
            bagTilt += (goal - bagTilt) * Mathf.Min(1, dt * 12);
            swing = Mathf.Max(0, swing - dt / SWING_TIME);
            // Hacke: ausholen, zuschlagen (Erdbrocken beim Aufschlag), zurück
            float hu0 = 1 - hoeSwing;
            hoeSwing = Mathf.Max(0, hoeSwing - dt / HOE_TIME);
            float hu1 = 1 - hoeSwing;
            if (hoeSwing < 1 && hu0 < HOE_HIT && hu1 >= HOE_HIT)
            {
                Burst(hoeAt.x, hoeAt.y, 12, () => Pick(new[] { C(140, 104, 66), C(112, 80, 50), C(160, 122, 80) }), 90, PK.Dot, 0.6f, 3, 260, up: 70);
                Burst(hoeAt.x, hoeAt.y, 5, C(200, 180, 150), 40, PK.Smoke, 0.5f, 6, 0, up: 10);
            }
            // Dünger: Sack kippt, grüne Körnchen rieseln heraus
            fertTimer = Mathf.Max(0, fertTimer - dt / FERT_TIME);
            if (fertTimer > 0.15f && fertTimer < 0.85f)
            {
                var m = FertMouth(mouse.x, mouse.y);
                int n = PerFrame(1.6f, dt, deco);
                for (int i = 0; i < n; i++)
                    parts.Add(new Particle(m.x + Rnd(deco, -3, 3), m.y + Rnd(deco, -2, 2), Rnd(deco, -25, 10), Rnd(deco, 20, 60),
                                           Rnd(deco, 0.3f, 0.45f), 2.4f, Pick(new[] { C(130, 230, 110), C(90, 200, 90), C(190, 250, 150) }),
                                           PK.Seed, 650, 0, deco));
            }
            if (bagTilt > 0.55f && tool == T_SOW)
            {
                var m = BagMouth(mouse.x, mouse.y);
                int n = PerFrame(1.8f, dt, deco);
                for (int i = 0; i < n; i++)
                {
                    float sp = Rnd(deco, 30, 75);
                    parts.Add(new Particle(m.x + Rnd(deco, -3, 3), m.y + Rnd(deco, -2, 2),
                                           m.z * sp + Rnd(deco, -12, 12), m.w * sp + Rnd(deco, -8, 12),
                                           Rnd(deco, 0.26f, 0.38f), 2.2f, SEED_COLS[deco.Next(SEED_COLS.Length)], PK.Seed, 700, 0, deco));
                }
            }
        }

        /// <summary>Kontinuierliches Gießen: Kanne neigt sich, Wasser fließt langsam.</summary>
        void Pour(float dt)
        {
            // Solange die Maus über dem Feld gedrückt bleibt, bleibt die Kanne geneigt. Vorher kippte sie bei jeder
            // vollen Pflanze zurück und gleich wieder vor (Wasser fiel knapp unter "voll") – das sah verbuggt aus.
            bool holding = mode == "game" && tool == T_WATER && mouseDown && !showHelp;
            var targets = new List<Vector2Int>();
            bool overField = TileAt(mouse, out int r, out int c);
            if (holding && overField) targets = PourTargets(r, c);
            if (holding && overField && targets.Count > 0 && can <= 0.001f)
            {
                if (!emptyWarned)
                {
                    Msg("Die Gießkanne ist leer! Fülle sie an der Pumpe links auf.", C_BAD);
                    emptyWarned = true;
                }
                pumpHint = 3;
            }
            bool tilted = holding && overField && can > 0.001f;
            bool isPouring = tilted && targets.Count > 0;
            pouring = isPouring;
            float goal = tilted ? 1 : 0;
            canTilt += (goal - canTilt) * Mathf.Min(1, dt * 7);
            // Wasserstrahl läuft kurz nach (sonst flackert er, wenn eine Pflanze gerade voll wird)
            streamHold = isPouring && canTilt >= 0.55f ? 0.3f : Mathf.Max(0, streamHold - dt);
            if (streamHold > 0 && canTilt >= 0.55f && !isPouring)
            {
                var tip0 = SpoutTip(mouse.x, mouse.y);
                int n0 = PerFrame(3 * streamHold / 0.3f, dt, rng);
                for (int i = 0; i < n0; i++)
                    AddP(tip0.x + Rnd(-2, 2), tip0.y, Rnd(-14, 14) + 10, Rnd(30, 80), 0.34f, 2.2f, C(140, 200, 255), PK.Drop, 520);
            }
            if (!isPouring || canTilt < 0.55f) return;
            emptyWarned = false;
            float flow = POUR_RATE * (S("strahl") ? 1.5f : 1f) * dt * Mathf.Min(1, (canTilt - 0.55f) / 0.35f);
            float budget = can * 100f;
            float used = 0;
            foreach (var rc in targets)
            {
                var tl = tiles[rc.x, rc.y];
                var p = tl.plant;
                float amt = Mathf.Min(100 - p.water, Mathf.Min(flow, budget - used));
                if (amt <= 0) continue;
                p.water += amt;
                p.dry = 0;
                used += amt;
                tl.wet = Mathf.Min(100, tl.wet + amt * 1.5f);
                if (Chance(0.25f, dt))
                {
                    var rct = TileRect(rc.x, rc.y);
                    AddP(rct.x + Rnd(14, TILE - 14), rct.y + Rnd(30, TILE - 14), 0, 0, 0.5f, 8, C(170, 215, 255), PK.Ring);
                }
            }
            can = Mathf.Max(0, can - used / 100f);
            var tip = SpoutTip(mouse.x, mouse.y);
            int n = PerFrame(3, dt, rng);
            for (int i = 0; i < n; i++)
                AddP(tip.x + Rnd(-2, 2), tip.y, Rnd(-14, 14) + 10, Rnd(30, 80), 0.34f, 2.2f, C(140, 200, 255), PK.Drop, 520);
            if (targets.Count > 1)
                foreach (var rc in targets)
                    if (Chance(0.3f, dt))
                    {
                        var rct = TileRect(rc.x, rc.y);
                        AddP(rct.x + Rnd(10, TILE - 10), rct.y - Rnd(0, 12), Rnd(-8, 8), Rnd(60, 120), 0.4f, 2.0f, C(140, 200, 255), PK.Drop, 500);
                    }
        }

        /// <summary>Sprinkler: bewässert alle eigenen Felder ein wenig und dreht sich.</summary>
        void SprinklerTick(float dt)
        {
            int lvl = U("sprinkler");
            if (lvl == 0) return;
            float rate = SPRINKLER[lvl];
            foreach (var tl in tiles)
            {
                if (!tl.owned) continue;
                tl.wet = Mathf.Min(100, tl.wet + rate * 2 * dt);
                var p = tl.plant;
                if (p != null && !p.dead && !p.Ripe) p.water = Mathf.Min(100, p.water + rate * dt);
            }
            sprayAngle = Mathf.Repeat(sprayAngle + dt * (1.2f + lvl * 0.5f), Mathf.PI * 2);
            var g = SprinklerGeom(lvl);
            for (int i = 0; i < g.n; i++)
            {
                int k = PerFrame(0.6f, dt, rng);
                for (int j = 0; j < k; j++)
                {
                    float a = sprayAngle + i * Mathf.PI * 2 / g.n - 0.75f + Rnd(-0.05f, 0.05f);
                    float d = g.reach * Rnd(0.85f, 1.05f);
                    float x = g.sx + Mathf.Cos(a) * d, y = g.sy + Mathf.Sin(a) * d * 0.42f;
                    AddP(x, y, Rnd(-22, 22), Rnd(-70, -30), 0.35f, 1.6f, C(190, 228, 255), PK.Dot, 320);
                }
            }
        }

        (float sx, float sy, float hubY, int n, float reach, float lift) SprinklerGeom(int lvl)
        {
            float sx = SPRINKLER_POS.x, sy = SPRINKLER_POS.y;
            float hubY = sy + 6 - Art.SPRINKLER_H + Art.SPRINKLER_HUB[lvl];
            return (sx, sy, hubY, lvl == 1 ? 2 : 3, lvl == 1 ? 96 : 128, lvl == 1 ? 26 : 34);
        }

        // ================================================================ Partikel
        static int PerFrame(float n, float dt, System.Random r)
        {
            float x = n * dt * 60f;
            int k = (int)x;
            return k + (r.NextDouble() < x - k ? 1 : 0);
        }

        bool Chance(float p, float dt) => rng.NextDouble() < p * dt * 60f;

        void AddP(float x, float y, float vx, float vy, float life, float size, Color32 col, PK kind, float g = 0, float drag = 0)
        {
            parts.Add(new Particle(x, y, vx, vy, life, size, col, kind, g, drag, rng));
        }

        void Burst(float x, float y, int n, Func<Color32> col, float speed = 80, PK kind = PK.Dot, float life = 0.8f,
                   float size = 3, float g = 0, float drag = 1.5f, float up = 0)
        {
            for (int i = 0; i < n; i++)
            {
                float a = Rnd(0, Mathf.PI * 2);
                float sp = Rnd(0.3f, 1f) * speed;
                AddP(x, y, Mathf.Cos(a) * sp, Mathf.Sin(a) * sp - up, Rnd(0.6f, 1f) * life, size * Rnd(0.7f, 1.2f), col(), kind, g, drag);
            }
        }

        void Burst(float x, float y, int n, Color32 col, float speed = 80, PK kind = PK.Dot, float life = 0.8f,
                   float size = 3, float g = 0, float drag = 1.5f, float up = 0)
        {
            Burst(x, y, n, () => col, speed, kind, life, size, g, drag, up);
        }

        // ================================================================ Aktionen
        void ApplyTool(int r, int c, int? toolOverride = null, bool dragging = false)
        {
            int tl_ = toolOverride ?? tool;
            var tile = tiles[r, c];
            var p = tile.plant;
            if (tl_ == T_BUY) BuyTile(r, c, dragging);
            else if (!tile.owned)
            {
                if (!dragging) Msg("Dieses Feld gehört dir noch nicht (Werkzeug 6: Kaufen).", C_DIM);
            }
            else if (tl_ == T_LIGHT) PlaceLight(r, c, dragging);
            else if (tl_ == T_HOE)
            {
                if (hoeSwing < 0.4f && (!dragging || p != null))
                {
                    hoeSwing = 1;
                    var hr = TileRect(r, c);
                    hoeAt = new Vector2(hr.center.x, hr.yMax - 16);
                }
                Hoe(r, c, dragging);
            }
            else if (tl_ == T_HARVEST) UseSickle(r, c, dragging);
            else if (p != null && (p.dead || p.Ripe))
            {
                if (!dragging)
                {
                    string what = p.dead ? "Abgestorbene Pflanzen entfernst" : "Ernten kannst";
                    Msg($"{what} du nur mit der Sichel (Taste 4).", C_DIM);
                }
            }
            else if (tl_ == T_SOW) Sow(r, c);
            else if (tl_ == T_FERT) Fertilize(r, c, dragging);
            // T_WATER: gegossen wird fortlaufend in Pour(), solange die Maus gedrückt ist
        }

        void BuyTile(int r, int c, bool dragging)
        {
            var tile = tiles[r, c];
            if (tile.owned) return;
            if (!AdjacentOwned(r, c))
            {
                if (!dragging) Msg("Du kannst nur Felder neben deinem Land kaufen.", C_BAD);
                return;
            }
            int cost = TileCost();
            if (money < cost)
            {
                Msg($"Nicht genug Geld – Feld kostet {FmtMoney(cost)}.", C_BAD);
                return;
            }
            money -= cost;
            tile.owned = true;
            tile.anim = 1;
            var rc = TileRect(r, c);
            FloatText(rc.center.x, rc.center.y, $"-{cost} $", C_GOLD);
            Burst(rc.center.x, rc.center.y, 26, () => Pick(new[] { C_GOLD, C(255, 240, 170) }), 140, PK.Spark, 0.9f, 3);
            Burst(rc.center.x, rc.center.y + 20, 14, C(150, 110, 70), 60, PK.Dot, 0.7f, 3, 60);
            Msg($"Neues Feld gekauft! ({OwnedCount()}/64)", C_GOOD);
        }

        void PlaceLight(int r, int c, bool dragging)
        {
            var tile = tiles[r, c];
            if (U("licht") == 0)
            {
                if (!dragging) Msg("Schalte zuerst den Skill 'Lichttechnik' frei.", C_BAD);
                return;
            }
            if (lightChoice == 3 && U("segel") == 0)
            {
                if (!dragging) Msg("Das Sonnensegel schaltest du im Skilltree frei (Licht-Ast, nach Schutznetz).", C_BAD);
                return;
            }
            if (tile.lightMode == lightChoice) return;
            tile.lightMode = lightChoice;
            var rc = TileRect(r, c);
            FloatText(rc.center.x, rc.center.y, LIGHT_MODE_NAME[tile.lightMode], C_GOLD);
            Burst(rc.center.x, rc.y + 10, 10, C(255, 230, 140), 60, PK.Spark, 0.6f, 2);
        }

        void Hoe(int r, int c, bool dragging)
        {
            var tile = tiles[r, c];
            var p = tile.plant;
            if (p == null) return;
            if (p.Ripe && !p.dead)
            {
                if (!dragging) Msg("Reife Pflanzen erntest du lieber mit der Sichel (Taste 4).", C_DIM);
                return;
            }
            string name = PLANTS[p.kind].name;
            tile.plant = null;
            var rc = TileRect(r, c);
            Burst(rc.center.x, rc.yMax - 18, 16, C(140, 104, 66), 80, PK.Dot, 0.7f, 3, 160, up: 60);
            Burst(rc.center.x, rc.yMax - 22, 6, C(90, 160, 70), 70, PK.Leaf, 0.8f, 3, 120, up: 40);
            FloatText(rc.center.x, rc.center.y, "weggehackt", C_DIM);
            if (!dragging) Msg($"{name} entfernt.", C_DIM);
        }

        void UseSickle(int r, int c, bool dragging)
        {
            if (swing < 0.6f) swing = 1;
            var tile = tiles[r, c];
            var p = tile.plant;
            if (p != null && p.dead)
            {
                tile.plant = null;
                var rc = TileRect(r, c);
                Burst(rc.center.x, rc.yMax - 16, 14, C(140, 110, 70), 70, PK.Dot, 0.7f, 3, 80);
                FloatText(rc.center.x, rc.center.y, "entfernt", C_DIM);
            }
            else if (p != null && p.Ripe) Harvest(r, c);
            else if (p != null && !dragging)
                Msg($"{PLANTS[p.kind].name} ist noch nicht reif ({(int)(p.growth * 100)}%).", C_DIM);
        }

        void Sow(int r, int c)
        {
            var tile = tiles[r, c];
            if (tile.plant != null) return;
            var info = PLANTS[seed];
            if (level < info.level)
            {
                Msg($"{info.name} gibt es erst ab Level {info.level}.", C_BAD);
                return;
            }
            if (!unlockedPlants.Contains(seed))
            {
                Msg($"{info.name} musst du erst im Samen-Shop freischalten ({FmtMoney(UnlockPrice(seed))}).", C_BAD);
                return;
            }
            int scost = SeedCost(seed);
            if (money < scost)
            {
                Msg($"Nicht genug Geld für {info.name}-Samen ({scost} $).", C_BAD);
                return;
            }
            money -= scost;
            tile.plant = new Plant(seed, rng);
            var rc = TileRect(r, c);
            FloatText(rc.center.x, rc.center.y - 6, $"-{scost} $", C_GOLD);
            Burst(rc.center.x, rc.yMax - 18, 12, C(150, 108, 66), 70, PK.Dot, 0.6f, 3, 120, up: 40);
            sowTimer = SOW_HOLD;
        }

        void Fertilize(int r, int c, bool dragging)
        {
            var p = tiles[r, c].plant;
            if (p == null) return;
            if (p.fert > 0)
            {
                if (!dragging) Msg("Diese Pflanze ist schon gedüngt.", C_DIM);
                return;
            }
            int cost = FertCost();
            if (cost > 0 && money < cost)
            {
                Msg($"Dünger kostet {cost} $.", C_BAD);
                return;
            }
            var (mult, dur) = FERT_LEVELS[U("duenger")];
            if (S("langzeit")) dur *= 1.5f;
            money -= cost;
            p.fert = dur;
            p.fertMult = mult;
            p.pop = 0.3f;
            fertTimer = 1;
            var rc = TileRect(r, c);
            FloatText(rc.center.x, rc.center.y, $"Dünger x{mult.ToString(System.Globalization.CultureInfo.InvariantCulture)}", C_GOOD);
            Burst(rc.center.x, rc.yMax - 20, 16, C(130, 255, 120), 60, PK.Spark, 0.9f, 2.5f, up: 50);
        }

        void Harvest(int r, int c)
        {
            var tile = tiles[r, c];
            var p = tile.plant;
            var info = PLANTS[p.kind];
            var key = new InvKey(p.kind, p.mutations);
            int count = rng.NextDouble() < DoubleHarvestChance() ? 2 : 1;          // Doppelernte
            inventory[key] = (inventory.TryGetValue(key, out int n) ? n : 0) + count;
            harvests++;
            harvestedKinds.Add(p.kind);
            if (p.mutations.Count > 0) mutHarvests++;
            tile.plant = null;
            var rc = TileRect(r, c);
            float cx = rc.center.x, by = rc.yMax - 24;
            Burst(cx, by, 12, () => Pick(new[] { C(90, 170, 70), C(130, 200, 90), C(70, 140, 60) }), 120, PK.Leaf, 1f, 4, 160, up: 90);
            Burst(cx, by, 14, info.color, 110, PK.Dot, 0.8f, 3, 200, up: 80);
            Burst(cx, by, 10, C(255, 240, 180), 90, PK.Spark, 0.6f, 3);
            if (p.mutations.Count > 0)
            {
                var muts = p.mutations.ToArray();
                Burst(cx, by, 24, () => MutColor(muts[rng.Next(muts.Length)], (float)rng.NextDouble() * 3), 150, PK.Spark, 1f, 3);
            }
            string label = $"+{count} {info.name}" + (p.mutations.Count > 0 ? " (mutiert!)" : "");
            FloatText(cx, rc.y + 6, label, p.mutations.Count == 0 && count == 1 ? C_GOOD : C_GOLD);
            var tabs = TabRects();
            flyers.Add(new Flyer { plantKind = p.kind, a = new Vector2(cx, by), b = tabs[TAB_INV].center, t = 0, dur = 0.75f, tab = TAB_INV });
            AddXp(Math.Max(1, (int)Math.Round(HarvestXp(p.kind) * XpMult(p.mutations.Count > 0))));
            // Nachsaat: Saatgut zurück
            if (S("nachsaat") && rng.NextDouble() < 0.25)
            {
                int back = SeedCost(p.kind);
                money += back;
                FloatText(cx, rc.y + 24, $"Saatgut zurück +{back} $", C_GOLD);
            }
            // Auto-Saat: dieselbe Sorte gleich wieder säen
            if (S("autosaat") && autoSowOn && unlockedPlants.Contains(p.kind) && money >= SeedCost(p.kind))
            {
                money -= SeedCost(p.kind);
                tile.plant = new Plant(p.kind, rng);
            }
        }

        /// <summary>Eine Pflanze im Samen-Shop mit Geld freischalten (Level muss erreicht sein).</summary>
        bool UnlockPlant(int kind)
        {
            var pl = PLANTS[kind];
            if (unlockedPlants.Contains(kind)) return true;
            if (level < pl.level)
            {
                Msg($"{pl.name} gibt es erst ab Level {pl.level}.", C_BAD);
                return false;
            }
            if (!PrevUnlocked(kind))
            {
                Msg($"Schalte zuerst {PLANTS[kind - 1].name} frei – Pflanzen kann man nicht überspringen.", C_BAD);
                return false;
            }
            int cost = UnlockPrice(kind);
            if (money < cost)
            {
                Msg($"{pl.name} freischalten kostet {FmtMoney(cost)}.", C_BAD);
                return false;
            }
            money -= cost;
            unlockedPlants.Add(kind);
            moneyPulse = 1;
            Msg($"Neue Pflanze freigeschaltet: {pl.name}", C_GOOD);
            announce = new Announce { title = pl.name, sub = "Freigeschaltet – jetzt kannst du sie pflanzen!", col = pl.color, icon = "seedbag", life = 2.6f, max = 2.6f };
            return true;
        }

        /// <summary>Pflanzen werden der Reihe nach freigeschaltet: die vorige Sorte muss schon frei sein.</summary>
        bool PrevUnlocked(int kind) => kind <= 0 || unlockedPlants.Contains(kind - 1);

        void AddXp(int amount)
        {
            xp += amount;
            while (xp >= XpNeed(level))
            {
                xp -= XpNeed(level);
                level++;
                levelPulse = 1;
                int pts = TotalSkillPoints(level) - TotalSkillPoints(level - 1);
                skillPoints += pts;
                tabPulse[TAB_SKILLS] = 1;
                Msg($"Level {level} erreicht! +{pts} Skillpunkt{(pts > 1 ? "e" : "")}", C_GOLD);
                var unlocked = PLANTS.Where(pl => pl.level == level).Select(pl => pl.name).ToList();
                foreach (var nm in unlocked) Msg($"{nm} kann jetzt im Samen-Shop freigeschaltet werden", C_GOOD);
                string sub = $"+{pts} Skillpunkt" + (pts > 1 ? "e" : "");
                sub += unlocked.Count > 0 ? $" · {unlocked[0]} im Samen-Shop freischaltbar" : " – ab in den Skilltree!";
                announce = new Announce { title = $"Level {level}!", sub = sub, col = C_GOLD, icon = "star", life = 3.5f, max = 3.5f };
                Burst(330, 48, 30, () => Pick(new[] { C_GOLD, C(255, 250, 200) }), 160, PK.Spark, 1f, 3);
            }
        }

        /// <summary>Eine Ernte-Art (key) oder das ganze Lager verkaufen; Münzen fliegen zum Geldfeld.</summary>
        void Sell(InvKey? key = null, Vector2? src = null)
        {
            var keys = key.HasValue ? new List<InvKey> { key.Value } : inventory.Keys.ToList();
            long total = 0;
            int count = 0;
            foreach (var k in keys)
            {
                if (!inventory.TryGetValue(k, out int n)) continue;
                inventory.Remove(k);
                total += (long)SellValue(k) * n;
                count += n;
            }
            if (count == 0) return;
            money += (int)total;
            earned += total;
            Msg($"{count} Ernte(n) verkauft für {FmtMoney(total)}", C_GOLD);
            var s = src ?? new Vector2(PANEL_X + PANEL_W / 2f, PANEL_Y + 500);
            for (int i = 0; i < Math.Min(14, 3 + count); i++)
            {
                var start = new Vector2(s.x + Rnd(-60, 60), s.y + Rnd(-10, 10));
                flyers.Add(new Flyer { plantKind = -1, a = start, b = new Vector2(46, 48), t = -i * 0.05f, dur = 0.7f, tab = -1 });
            }
        }

        void BuyStar()
        {
            if (won) return;
            if (!GoalsDone())
            {
                Msg("Erfülle zuerst alle fünf Ziele!", C_BAD);
                return;
            }
            if (money < STAR_COST)
            {
                Msg($"Der Goldene Glücksstern kostet {FmtMoney(STAR_COST)}.", C_BAD);
                return;
            }
            money -= STAR_COST;
            won = true;
            wonDay = day;
            wonTime = playtime;
            mode = "win";
            rocketTimer = 0;
            Msg("Der Goldene Glücksstern leuchtet über der Pumpe – ab jetzt doppeltes Geld!", C_GOLD);
            Save();
        }

        // ================================================================ Ereignisse
        void StartEvent(string name = null)
        {
            if (name == null)
            {
                int EvW(EventInfo e) => e.weight
                    * (e.name == "Regen" && S("regenmacher") ? 2 : 1)
                    * (e.name == "Regenbogen" && S("regenbogenjaeger") ? 3 : 1);
                int total = EVENT_LIST.Sum(EvW);
                int roll = rng.Next(total);
                foreach (var e in EVENT_LIST)
                {
                    if (roll < EvW(e)) { name = e.name; break; }
                    roll -= EvW(e);
                }
            }
            evName = name;
            eventLeft = EVENT_DURATION;
            eventsSeen++;
            strikeTimer = Rnd(1.5f, 3.5f);
            locustTimer = Rnd(3, 6);
            locustEaten = 0;
            var ev = EVENTS[name];
            announce = new Announce { title = name, sub = ev.desc, col = ev.color, icon = ev.icon, life = 4.5f, max = 4.5f };
            Msg($"Ereignis: {name}!", ev.color);
        }

        void Lightning()
        {
            // Jede Pflanze kann höchstens einmal vom Blitz getroffen werden
            var cands = LivingPlants().FindAll(v => !tiles[v.x, v.y].plant.struck);
            Vector2Int rc;
            if (cands.Count > 0) rc = Pick(cands);
            else
            {
                // keine Pflanze mehr übrig, die noch nicht getroffen wurde: Blitz schlägt auf ein freies Feld ein
                var owned = new List<Vector2Int>();
                for (int r = 0; r < GRID_N; r++)
                    for (int c = 0; c < GRID_N; c++)
                        if (tiles[r, c].owned && (tiles[r, c].plant == null || tiles[r, c].plant.dead)) owned.Add(new Vector2Int(r, c));
                if (owned.Count == 0) return;
                rc = Pick(owned);
            }
            var rect = TileRect(rc.x, rc.y);
            float tx = rect.center.x, ty = rect.yMax - 22;

            List<Vector2> Branch(float x0, float y0, float x1, float y1, int steps, float spread)
            {
                var pts = new List<Vector2>();
                for (int i = 0; i <= steps; i++)
                {
                    float f = i / (float)steps;
                    float off = i > 0 && i < steps ? Rnd(-spread, spread) : 0;
                    pts.Add(new Vector2(x0 + (x1 - x0) * f + off, y0 + (y1 - y0) * f));
                }
                return pts;
            }

            var main = Branch(tx + Rnd(-120, 120), 0, tx, ty, 12, 18);
            var forks = new List<List<Vector2>>();
            for (int k = 0; k < 2; k++)
            {
                int i = rng.Next(3, 9);
                var sp = main[i];
                forks.Add(Branch(sp.x, sp.y, sp.x + Rnd(-70, 70), sp.y + Rnd(40, 90), 5, 10));
            }
            bolt = new Bolt { main = main, forks = forks, life = 0.4f };
            flash = 0.4f;
            Burst(tx, ty, 30, () => Pick(new[] { C(255, 250, 200), C(255, 220, 100), C(200, 200, 255) }), 200, PK.Spark, 0.7f, 3);
            var p = tiles[rc.x, rc.y].plant;
            if (p != null && !p.dead && !p.struck)
            {
                p.struck = true;
                string name = PLANTS[p.kind].name;
                // die letzte lebende Pflanze verbrennt nie (sonst kann man festhängen)
                if (U("blitz") > 0 || rng.NextDouble() < 0.5 || IsLastLiving(p))
                {
                    if (!p.mutations.Contains("Elektrisiert"))
                    {
                        p.mutations.Add("Elektrisiert");
                        Msg($"Blitz! {name} ist jetzt elektrisiert (x5)!", MUT_COLOR["Elektrisiert"]);
                        FloatText(tx, rect.center.y, "Elektrisiert!", MUT_COLOR["Elektrisiert"]);
                    }
                }
                else
                {
                    p.dead = true;
                    p.burnt = true;
                    Msg($"Blitz! {name} ist verbrannt.", C_BAD);
                    FloatText(tx, rect.center.y, "verbrannt!", C_BAD);
                    Burst(tx, ty, 20, C(255, 140, 40), 120, PK.Spark, 0.8f, 2.5f, 150);
                }
            }
        }

        void LocustAttack()
        {
            if (locustEaten >= LOCUST_MAX) return;           // Schwarm ist satt
            var cands = LivingPlants();
            if (cands.Count == 0) return;
            var rc = Pick(cands);
            var rect = TileRect(rc.x, rc.y);
            swarm = rect.center;
            if (cands.Count <= 1)
            {
                // die letzte lebende Pflanze wird nie gefressen
                FloatText(rect.center.x, rect.center.y, "verschont!", C_GOOD);
                return;
            }
            if (U("scheuche") > 0 && rng.NextDouble() < 0.85)
            {
                FloatText(rect.center.x, rect.center.y, "verjagt!", C_GOOD);
                return;
            }
            string name = PLANTS[tiles[rc.x, rc.y].plant.kind].name;
            tiles[rc.x, rc.y].plant = null;
            locustEaten++;
            Burst(rect.center.x, rect.yMax - 24, 18, C(90, 160, 70), 120, PK.Leaf, 1f, 4, 120, up: 60);
            Msg($"Heuschrecken haben {name} gefressen!", C_BAD);
            FloatText(rect.center.x, rect.center.y, "gefressen!", C_BAD);
        }

        // ================================================================ Update
        void UpdateWorld(float dt)
        {
            playtime += dt;
            pumpHint = Mathf.Max(0, pumpHint - dt);
            UpdatePump(dt);
            UpdateClock(dt);
            var ev = UpdateEvent(dt);
            float growthEv = ev?.growth ?? 1f;
            float drainEv = ev?.drain ?? 1f;
            if (evName == "Frost" && S("frostschutz")) growthEv = 0.7f;
            if (evName == "Sonniger Tag" && S("sonnenkult")) growthEv = 1.9f;
            if (evName == "Hitzewelle" && S("hitzeschild")) drainEv = 1.4f;
            if (ev != null && ev.water && S("regentonne") && can < canMax) can = canMax;     // Regentonne füllt die Kanne
            float soil = (1 + 0.2f * U("erde")) * (S("forschung") ? 1.1f : 1f);
            Pour(dt);
            UpdateHandTools(dt);
            SprinklerTick(dt);
            int shield = U("schutznetz");
            float vollsp = U("vollspektrum") > 0 ? 1.25f : 1f;
            for (int r = 0; r < GRID_N; r++)
                for (int c = 0; c < GRID_N; c++)
                    UpdateTile(r, c, dt, ev, growthEv, drainEv, soil, shield, vollsp);
            // Notfall: keine Pflanze, nichts im Lager und kein Geld für Weizen -> Startgeld, damit man nie festhängt
            if (money < SeedCost(0) && inventory.Count == 0 && LivingPlants().Count == 0)
            {
                money = SeedCost(0) * 4;
                Msg($"Die Nachbarn helfen aus: {money} $ für neues Saatgut!", C_GOOD);
            }
            autosave -= dt;
            if (autosave <= 0)
            {
                autosave = 30;
                Save();
            }
        }

        void UpdatePump(float dt)
        {
            if (pumping <= 0) return;
            pumping -= dt;
            float sx = PUMP_RECT.x + 56, sy = PUMP_RECT.y + 64;
            int n = PerFrame(3, dt, rng);
            for (int i = 0; i < n; i++)
                AddP(sx + Rnd(-2, 2), sy, Rnd(-6, 6), Rnd(40, 90), 0.25f, 2.2f, C(120, 190, 255), PK.Drop, 600);
            if (pumping <= 0)
            {
                pumping = 0;
                can = canMax;
                FloatText(PUMP_RECT.center.x, PUMP_RECT.y - 6, "Kanne voll!", C_BLUE);
                Burst(sx, sy + 12, 14, C(150, 210, 255), 80, PK.Dot, 0.5f, 2.5f, 300, up: 60);
            }
        }

        void UpdateClock(float dt)
        {
            clock += dt;
            if (clock >= DAY_LENGTH)
            {
                clock -= DAY_LENGTH;
                day++;
                Msg($"Ein neuer Tag beginnt – Tag {day}", C_DIM);
            }
        }

        /// <summary>Wie viele Sekunden der Countdown zum nächsten Ereignis noch angehalten bleibt (0 = er läuft).</summary>
        float EventHold()
        {
            if (evName == null) return 0;
            return Mathf.Max(0, eventLeft - (EVENT_DURATION - EVENT_HOLD));
        }

        EventInfo UpdateEvent(float dt)
        {
            if (EventHold() <= 0) eventTimer -= dt;
            if (eventTimer <= 0)
            {
                eventTimer = EventInterval();
                StartEvent();
            }
            if (evName == null) return null;
            var ev = EVENTS[evName];
            eventLeft -= dt;
            if (evName == "Gewitter")
            {
                strikeTimer -= dt;
                if (strikeTimer <= 0)
                {
                    strikeTimer = Rnd(3, 6) * (S("sturmjaeger") ? 0.5f : 1f);
                    Lightning();
                }
            }
            if (evName == "Heuschrecken")
            {
                locustTimer -= dt;
                if (locustTimer <= 0)
                {
                    locustTimer = Rnd(6, 11);
                    LocustAttack();
                }
            }
            if (eventLeft <= 0)
            {
                Msg($"{evName} ist vorbei.", C_DIM);
                evName = null;
                return null;
            }
            return ev;
        }

        void UpdateTile(int r, int c, float dt, EventInfo ev, float growthEv, float drainEv, float soil, int shield, float vollsp)
        {
            var tile = tiles[r, c];
            tile.anim = Mathf.Max(0, tile.anim - dt);
            if (ev != null && ev.water && tile.owned) tile.wet = 100;
            tile.wet = Mathf.Max(0, tile.wet - dt * 1.2f);
            var p = tile.plant;
            if (p == null) return;
            p.pop = Mathf.Max(0, p.pop - dt);
            var rect = TileRect(r, c);
            if (p.dead)
            {
                if (p.burnt && rng.NextDouble() < dt * 3)
                    AddP(rect.center.x + Rnd(-8, 8), rect.yMax - 30, Rnd(-5, 5), -25, 1.6f, 5, C(90, 90, 90), PK.Smoke);
                return;
            }
            var info = PLANTS[p.kind];
            if (ev != null && ev.water) p.water = 100;
            if (p.growth < 1)
            {
                if (p.water > 0)
                {
                    float lf = LightFactor(info.light, TileLight(tile), out _);
                    float fm = p.fert > 0 ? p.fertMult : 1f;
                    float boost = tile.lightMode == 1 ? vollsp * (S("solar") ? 1.2f : 1f) : 1f;
                    if (lf >= 1 && U("photosynthese") > 0) boost *= 1.15f;
                    if (info.light == "Schatten" && U("nachtbluete") > 0 && Daylight() < 0.25f) boost *= 1.3f;
                    p.growth += dt / info.time * lf * fm * soil * growthEv * boost;
                    if (p.growth >= 1) PlantRipened(p, info, rect);
                }
                float drEv = drainEv;
                if (shield > 0 && tile.lightMode == 2) drEv = Mathf.Min(drainEv, 1f) * 0.7f;
                if (U("tropf") > 0) drEv *= 0.75f;
                p.water = Mathf.Max(0, p.water - dt * WATER_DRAIN * info.thirst * drEv);
                if (p.water <= 0)
                {
                    p.dry += dt;
                    if (p.dry > DRY_DEATH && IsLastLiving(p))
                        p.dry = DRY_DEATH;              // die letzte Pflanze hält durch, bis sie Wasser bekommt
                    else if (p.dry > DRY_DEATH)
                    {
                        p.dead = true;
                        Msg($"{info.name} ist vertrocknet!", C_BAD);
                    }
                }
                else p.dry = 0;
                if (p.fert > 0 && rng.NextDouble() < dt * 2)
                    AddP(rect.center.x + Rnd(-16, 16), rect.yMax - 18, 0, -30, 0.9f, 2, C(120, 255, 120), PK.Spark);
            }
            p.fert = Mathf.Max(0, p.fert - dt);
            if (ev != null && ev.mut != null)
            {
                float rate = ev.mutRate * Mathf.Pow(1.5f, U("glueck")) * (S("wetterglueck") ? 2f : 1f);
                if (!p.mutations.Contains(ev.mut) && rng.NextDouble() < rate * dt)
                {
                    p.mutations.Add(ev.mut);
                    p.pop = 0.35f;
                    var col = MutColor(ev.mut, t);
                    FloatText(rect.center.x, rect.center.y, $"{ev.mut}!", col);
                    Burst(rect.center.x, rect.center.y, 20, col, 120, PK.Spark, 0.9f, 3);
                }
            }
            if (p.mutations.Count > 0 && rng.NextDouble() < dt * 1.6)
            {
                string m = Pick(p.mutations);
                AddP(rect.x + Rnd(10, TILE - 10), rect.y + Rnd(4, TILE - 20), 0, -14, 0.8f, 2.4f, MutColor(m, t + (float)rng.NextDouble()), PK.Spark);
            }
            if (p.Ripe && rng.NextDouble() < dt * 0.8)
                AddP(rect.x + Rnd(14, TILE - 14), rect.y + Rnd(0, TILE - 30), 0, -10, 0.7f, 2, C(255, 245, 190), PK.Spark);
        }

        void PlantRipened(Plant p, PlantInfo info, Rect rect)
        {
            p.growth = 1;
            p.pop = 0.45f;
            float gold = GOLDEN_CHANCE * (1 + U("glueck"));
            if (rng.NextDouble() < gold && !p.mutations.Contains("Golden"))
            {
                p.mutations.Add("Golden");
                Msg($"Wow! Eine goldene {info.name} (x8)!", C_GOLD);
                FloatText(rect.center.x, rect.center.y, "GOLDEN!", C_GOLD);
                Burst(rect.center.x, rect.center.y, 30, C_GOLD, 150, PK.Spark, 1f, 3);
            }
            else
            {
                FloatText(rect.center.x, rect.y + 10, "Reif!", C_GOOD);
                Burst(rect.center.x, rect.yMax - 30, 10, C(255, 240, 160), 70, PK.Spark, 0.7f, 2.5f);
            }
        }

        /// <summary>Alles Optische weiterrechnen (läuft immer, auch im Titelmenü).</summary>
        void UpdateFx(float dt)
        {
            t += dt;
            var tgt = WEATHER_LOOK[evName ?? ""];
            float k = Mathf.Min(1, dt * 1.2f);
            lookTop = Color.Lerp(lookTop, tgt.top, k);
            lookBot = Color.Lerp(lookBot, tgt.bot, k);
            lookTint = Color.Lerp(lookTint, tgt.tint, k);
            lookDark += (tgt.dark - lookDark) * k;
            lookCover += (tgt.cover - lookCover) * k;
            UpdateHudAnim(dt);
            UpdateParticles(dt);
            UpdateWeather(dt);
            UpdateNature(dt);
            flash = Mathf.Max(0, flash - dt);
            if (bolt != null)
            {
                bolt.life -= dt;
                if (bolt.life <= 0) bolt = null;
            }
            if (announce != null)
            {
                announce.life -= dt;
                if (announce.life <= 0) announce = null;
            }
            if (mode == "win")
            {
                rocketTimer -= dt;
                if (rocketTimer <= 0)
                {
                    rocketTimer = Rnd(0.25f, 0.6f);
                    AddP(Rnd(150, W - 150), H, Rnd(-40, 40), Rnd(-620, -480), Rnd(0.9f, 1.3f), 3, C(255, 230, 180), PK.Rocket, 300, 0);
                }
            }
        }

        void UpdateHudAnim(float dt)
        {
            moneyDisp += (money - moneyDisp) * Mathf.Min(1, dt * 6);
            if (Mathf.Abs(money - moneyDisp) < 0.5f) moneyDisp = money;
            moneyPulse = Mathf.Max(0, moneyPulse - dt * 3);
            levelPulse = Mathf.Max(0, levelPulse - dt);
            for (int i = 0; i < tabPulse.Length; i++) tabPulse[i] = Mathf.Max(0, tabPulse[i] - dt * 3);
            confirmNew = Mathf.Max(0, confirmNew - dt);
            foreach (var f in floats)
            {
                f.y -= 30 * dt;
                f.life -= dt;
            }
            floats.RemoveAll(f => f.life <= 0);
            foreach (var fl in flyers)
            {
                fl.t += dt;
                if (fl.t >= fl.dur)
                {
                    if (fl.tab >= 0) tabPulse[fl.tab] = 1;
                    else moneyPulse = 1;
                }
            }
            flyers.RemoveAll(f => f.t >= f.dur);
        }

        void UpdateParticles(float dt)
        {
            var alive = new List<Particle>(parts.Count + 16);
            var rockets = new List<Particle>();
            foreach (var p in parts)
            {
                p.life -= dt;
                if (p.life <= 0)
                {
                    if (p.kind == PK.Rocket) rockets.Add(p);
                    continue;
                }
                p.vx -= p.vx * p.drag * dt;
                p.vy -= p.vy * p.drag * dt;
                p.vy += p.g * dt;
                p.x += p.vx * dt;
                p.y += p.vy * dt;
                p.rot += p.vr * dt;
                if (p.kind == PK.Rocket && Chance(0.7f, dt))
                    alive.Add(new Particle(p.x, p.y, Rnd(-15, 15), 30, 0.4f, 2, C(255, 220, 150), PK.Spark, 0, 0, rng));
                alive.Add(p);
            }
            parts = alive;
            foreach (var p in rockets)
            {
                var col = Pick(new[] { C(255, 90, 90), C(255, 210, 80), C(120, 220, 255), C(190, 120, 255), C(120, 255, 140) });
                Burst(p.x, p.y, 60, () => Mix(col, C(255, 255, 255), (float)rng.NextDouble() * 0.4f), 220, PK.Spark, 1.6f, 3, 60, 1.2f);
            }
            if (parts.Count > 900) parts.RemoveRange(0, parts.Count - 900);
        }

        void UpdateWeather(float dt)
        {
            if ((evName == "Regen" || evName == "Gewitter") && mode != "title")
            {
                int n = PerFrame(evName == "Regen" ? 7 : 12, dt, rng);
                for (int i = 0; i < n; i++)
                {
                    float gy = Rnd(HORIZON + 10, H);
                    drops.Add(new Vector4(Rnd(-40, PANEL_X + 80), Rnd(-60, 0), Rnd(700, 900), gy));
                }
            }
            var kept = new List<Vector4>(drops.Count);
            foreach (var d0 in drops)
            {
                var d = d0;
                d.y += d.z * dt;
                d.x -= d.z * 0.15f * dt;
                if (d.y < d.w) kept.Add(d);
                else if (rng.NextDouble() < 0.12) AddP(d.x, d.w, 0, 0, 0.25f, 4, C(150, 180, 220), PK.Ring);
            }
            drops = kept;
            if (evName == "Frost" && Chance(0.8f, dt))
            {
                flakes.Add(new Vector4(Rnd(0, PANEL_X), -5, Rnd(25, 55), Rnd(0, 6)));
                flakeGround.Add(Rnd(HORIZON + 20, H));
            }
            for (int i = flakes.Count - 1; i >= 0; i--)
            {
                var f = flakes[i];
                f.y += f.z * dt;
                f.x += Mathf.Sin(t * 1.8f + f.w) * 18 * dt;
                if (f.y >= flakeGround[i])
                {
                    flakes.RemoveAt(i);
                    flakeGround.RemoveAt(i);
                }
                else flakes[i] = f;
            }
            if (evName == "Heuschrecken")
            {
                float tx = GRID_X + GRID_W / 2f + Mathf.Sin(t * 0.7f) * 220;
                float ty = GRID_Y + GRID_W / 2f + Mathf.Cos(t * 0.5f) * 220;
                swarm.x += (tx - swarm.x) * dt * 0.8f;
                swarm.y += (ty - swarm.y) * dt * 0.8f;
            }
            if (evName == "Gewitter" && rng.NextDouble() < dt * 2)
                AddP(-10, Rnd(HORIZON, H - 100), Rnd(160, 260), Rnd(-20, 40), 4, 4,
                     Pick(new[] { C(90, 160, 70), C(140, 180, 70), C(190, 160, 70) }), PK.Leaf);
        }

        void UpdateNature(float dt)
        {
            foreach (var c in clouds)
            {
                c[0] += c[3] * dt * (1 + 3 * lookDark);
                if (c[0] > W + 40)
                {
                    c[0] = -230;
                    c[1] = Rnd(4, 62);
                }
            }
            for (int i = 0; i < fireflies.Count; i++)
            {
                var ff = fireflies[i];
                ff.z += dt;
                ff.x += Mathf.Sin(ff.z * 0.7f) * 14 * dt;
                ff.y += Mathf.Cos(ff.z * 0.9f) * 10 * dt;
                fireflies[i] = ff;
            }
            for (int i = 0; i < butterflies.Count; i++)
            {
                var (b, col) = butterflies[i];
                b.z += dt;
                b.x += Mathf.Cos(b.z * 0.5f) * 30 * dt;
                b.y += Mathf.Sin(b.z * 0.8f) * 20 * dt;
                if (b.x < 0 || b.x > PANEL_X - 20) b.x = Rnd(40, PANEL_X - 60);
                b.y = Mathf.Clamp(b.y, HORIZON + 30, H - 90);
                butterflies[i] = (b, col);
            }
        }

        // ================================================================ Eingabe: Layout der Knöpfe
        Rect[] ToolRects()
        {
            const int gap = 6;
            int bw = (GRID_W + 20 - (N_TOOLS - 1) * gap) / N_TOOLS;
            var r = new Rect[N_TOOLS];
            for (int i = 0; i < N_TOOLS; i++) r[i] = new Rect(GRID_X - 10 + i * (bw + gap), TOOLBAR_Y, bw, TOOLBAR_H);
            return r;
        }

        Rect[] TabRects()
        {
            int nt = TABS.Length;
            int tw = (PANEL_W - 24 - (nt - 1) * 5) / nt;
            var r = new Rect[nt];
            for (int i = 0; i < nt; i++) r[i] = new Rect(PANEL_X + 12 + i * (tw + 5), PANEL_Y + 12, tw, 38);
            return r;
        }

        static float ContentY() => PANEL_Y + 60;

        List<(Rect rc, int mode, string label, string icon)> LightChoiceRects()
        {
            float x = 14, y0 = PUMP_RECT.yMax + 66;
            var l = new List<(Rect, int, string, string)>();
            for (int i = 0; i < LIGHT_CHOICES.Length; i++)
                l.Add((new Rect(x, y0 + 28 + i * 50, GRID_X - 34, 44), LIGHT_CHOICES[i].mode, LIGHT_CHOICES[i].label, LIGHT_CHOICES[i].icon));
            return l;
        }

        void CycleLight(int d = 1)
        {
            var order = LIGHT_CHOICES.Select(l => l.mode).ToList();
            int i = order.IndexOf(lightChoice);
            lightChoice = order[((i + d) % order.Count + order.Count) % order.Count];
        }

        Rect[] SeedRows()
        {
            var r = new Rect[PLANTS.Length];
            for (int i = 0; i < PLANTS.Length; i++) r[i] = new Rect(PANEL_X + 12, SeedTop() + i * SEED_PITCH - seedScroll, PANEL_W - 24, 46);
            return r;
        }

        bool autoSowOn = true;                           // Auto-Saat-Skill an/aus (Schalter im Samen-Reiter)

        /// <summary>Oberkante der Samenliste: mit Auto-Saat-Skill sitzt darüber der Schalter.</summary>
        float SeedTop() => ContentY() + (S("autosaat") ? 44 : 0);

        Rect AutoSowRect() => new Rect(PANEL_X + 12, ContentY(), PANEL_W - 24, 36);

        // Samen-Liste: sichtbarer Bereich (bis über das Meldungs-Log) und Mausrad-Scrollen
        const float SEED_PITCH = 50f;
        float seedScroll, seedScrollTarget;

        Rect SeedListRect() => new Rect(PANEL_X + 12, SeedTop(), PANEL_W - 24, PANEL_Y + PANEL_H - 112 - 16 - SeedTop());

        float SeedScrollMax() => Mathf.Max(0, PLANTS.Length * SEED_PITCH - 4 - SeedListRect().height);

        void ScrollSeeds(float notches)
        {
            seedScrollTarget = Mathf.Clamp(seedScrollTarget - notches * SEED_PITCH, 0, SeedScrollMax());
        }

        void UpdateSeedScroll(float dt)
        {
            seedScrollTarget = Mathf.Clamp(seedScrollTarget, 0, SeedScrollMax());
            seedScroll = Mathf.Lerp(seedScroll, seedScrollTarget, 1 - Mathf.Exp(-dt * 16));
            if (Mathf.Abs(seedScroll - seedScrollTarget) < 0.1f) seedScroll = seedScrollTarget;
        }

        SkillInfo SkillAt(Vector2 pos)
        {
            foreach (var sk in SKILLS)
                if (OnSkillPage(sk, skillPage) && (pos - SkillPos(sk)).sqrMagnitude <= 27 * 27) return sk;
            return null;
        }

        List<(InvKey key, Rect rc)> InvRows()
        {
            var keys = inventory.Keys.OrderByDescending(k => SellValue(k)).Take(11).ToList();
            var l = new List<(InvKey, Rect)>();
            for (int i = 0; i < keys.Count; i++) l.Add((keys[i], new Rect(PANEL_X + 12, ContentY() + i * 38, PANEL_W - 24, 34)));
            return l;
        }

        static Rect SellAllRect() => new Rect(PANEL_X + 12, ContentY() + 11 * 38 + 14, PANEL_W - 24, 48);

        static Rect WindmillBtn()
        {
            return new Rect(PANEL_X + PANEL_W - 210, GoalBoxY() + 140, 186, 44);
        }

        List<(string label, string act, Rect rc)> TitleButtons()
        {
            var labels = new List<(string, string)>();
            if (hasSave)
            {
                labels.Add(("Weiterspielen", "continue"));
                labels.Add((confirmNew <= 0 ? "Neues Spiel" : "Wirklich? Nochmal klicken", "new"));
            }
            else labels.Add(("Spiel starten", "continue"));
            labels.Add(("Anleitung", "help"));
            labels.Add(("Einstellungen", "settings"));
            labels.Add(("Beenden", "quit"));
            float y0 = labels.Count <= 4 ? 380 : 356;
            var l = new List<(string, string, Rect)>();
            for (int i = 0; i < labels.Count; i++) l.Add((labels[i].Item1, labels[i].Item2, new Rect(W / 2f - 160, y0 + i * 62, 320, 52)));
            return l;
        }

        static List<(string label, string act, Rect rc)> WinButtons()
        {
            return new List<(string, string, Rect)>
            {
                ("Weiterspielen", "continue", new Rect(W / 2f + 40, 640, 240, 52)),
                ("Neues Spiel", "new", new Rect(W / 2f + 300, 640, 240, 52)),
            };
        }

        List<(string uid, Rect rc, Rect btn)> ShopLayout()
        {
            float y0 = ContentY();
            var l = new List<(string, Rect, Rect)>();
            for (int i = 0; i < FARM_UPGRADES.Length; i++)
            {
                var rc = new Rect(PANEL_X + 12, y0 + 32 + i * 84, PANEL_W - 24, 78);
                l.Add((FARM_UPGRADES[i].id, rc, new Rect(rc.xMax - 150, rc.yMax - 40, 138, 32)));
            }
            return l;
        }

        Rect[] GoalRows()
        {
            float y0 = ContentY();
            var r = new Rect[GOAL_COUNT];
            for (int i = 0; i < GOAL_COUNT; i++) r[i] = new Rect(PANEL_X + 12, y0 + 28 + i * GOAL_PITCH, PANEL_W - 24, GOAL_PITCH - 6);
            return r;
        }

        const int GOAL_COUNT = 5;
        const float GOAL_PITCH = 54;
        static float GoalBoxY() => ContentY() + 28 + GOAL_COUNT * GOAL_PITCH + 6;

        /// <summary>Positionen aller Knöpfe im Einstellungsmenü (gleich für Zeichnen und Klicken).</summary>
        (Rect box, List<(Rect rc, bool v, string lab)> modeRow, List<(Rect rc, int i, string lab)> resRow,
            List<(Rect rc, int v, string lab)> fpsRow, Rect showFps, Rect musicBar, Rect back) SettingsLayout()
        {
            var box = new Rect(W / 2f - 380, 104, 760, 556);
            float y = box.y + 100;
            var modeRow = new List<(Rect, bool, string)>
            {
                (new Rect(box.x + 260, y, 200, 46), false, "Fenster"), (new Rect(box.x + 480, y, 200, 46), true, "Vollbild"),
            };
            y += 80;
            var resRow = new List<(Rect, int, string)>();
            for (int k = 0; k < RES_ORDER.Length; k++)
            {
                int i = RES_ORDER[k];
                resRow.Add((new Rect(box.x + 40 + k * 172, y + 34, 162, 46), i, RESOLUTIONS[i].label));
            }
            y += 150;
            var fpsRow = new List<(Rect, int, string)>();
            for (int i = 0; i < FPS_OPTIONS.Length; i++)
                fpsRow.Add((new Rect(box.x + 260 + i * 118, y, 110, 46), FPS_OPTIONS[i], $"{FPS_OPTIONS[i]} FPS"));
            var showFps = new Rect(box.x + 260 + FPS_OPTIONS.Length * 118 + 12, y, 110, 46);
            y += 90;
            var musicBar = new Rect(box.x + 260, y + 10, 380, 18);
            var back = new Rect(box.center.x - 130, box.yMax + 24, 260, 52);
            return (box, modeRow, resRow, fpsRow, showFps, musicBar, back);
        }

        // ================================================================ Eingabe: Klicks
        void HandleClick(Vector2 pos, int button)
        {
            if (showHelp)
            {
                showHelp = false;
                return;
            }
            if (mode == "settings")
            {
                SettingsClick(pos);
                return;
            }
            if (mode == "title")
            {
                foreach (var (_, act, rc) in TitleButtons())
                    if (rc.Contains(pos))
                    {
                        TitleAction(act);
                        break;
                    }
                return;
            }
            if (mode == "win")
            {
                foreach (var (_, act, rc) in WinButtons())
                    if (rc.Contains(pos))
                    {
                        if (act == "continue") mode = "game";
                        else
                        {
                            NewGame();
                            mode = "game";
                            showHelp = true;
                        }
                    }
                return;
            }
            if (button != 1) return;
            if (PUMP_RECT.Contains(pos))
            {
                StartPump();
                return;
            }
            if (tool == T_LIGHT)
                foreach (var (rc, m, _, _) in LightChoiceRects())
                    if (rc.Contains(pos))
                    {
                        lightChoice = m;
                        return;
                    }
            if (TileAt(pos, out int r, out int c))
            {
                mouseDown = true;
                lastTile = new Vector2Int(r, c);
                ApplyTool(r, c);
                return;
            }
            var tools = ToolRects();
            for (int i = 0; i < tools.Length; i++)
                if (tools[i].Contains(pos))
                {
                    tool = i;
                    return;
                }
            var tabs = TabRects();
            for (int i = 0; i < tabs.Length; i++)
                if (tabs[i].Contains(pos))
                {
                    tab = i;
                    return;
                }
            ClickPanel(pos);
        }

        void ClickPanel(Vector2 pos)
        {
            if (tab == TAB_SEEDS)
            {
                if (S("autosaat") && AutoSowRect().Contains(pos))
                {
                    autoSowOn = !autoSowOn;
                    Msg(autoSowOn ? "Auto-Saat ist an – nach der Ernte wird automatisch neu gesät." : "Auto-Saat ist aus.", autoSowOn ? C_GOOD : C_DIM);
                    return;
                }
                var rows = SeedRows();
                if (!SeedListRect().Contains(pos)) return;
                for (int i = 0; i < rows.Length; i++)
                    if (rows[i].Contains(pos))
                    {
                        if (level < PLANTS[i].level) Msg($"{PLANTS[i].name} gibt es erst ab Level {PLANTS[i].level}.", C_BAD);
                        else if (unlockedPlants.Contains(i) || UnlockPlant(i))
                        {
                            seed = i;
                            tool = T_SOW;
                        }
                        return;
                    }
            }
            else if (tab == TAB_SKILLS)
            {
                for (int i = 0; i < SkillPages; i++)
                    if (SkillPageRect(i).Contains(pos)) { skillPage = i; return; }
                var sk = SkillAt(pos);
                if (sk != null) UnlockSkill(sk.id);
            }
            else if (tab == TAB_SHOP)
            {
                foreach (var (uid, rc, btn) in ShopLayout())
                    if (btn.Contains(pos) || rc.Contains(pos))
                    {
                        if (BuyFarmUpg(uid))
                        {
                            Burst(btn.center.x, btn.center.y, 18, () => Pick(new[] { C_GOLD, C(255, 250, 200) }), 110, PK.Spark, 0.7f, 3);
                            moneyPulse = 1;
                        }
                        return;
                    }
            }
            else if (tab == TAB_INV)
            {
                foreach (var (k, rc) in InvRows())
                    if (rc.Contains(pos))
                    {
                        Sell(k, rc.center);
                        return;
                    }
                if (SellAllRect().Contains(pos)) Sell(null, SellAllRect().center);
            }
            else if (WindmillBtn().Contains(pos)) BuyStar();
        }

        void TitleAction(string act)
        {
            switch (act)
            {
                case "continue":
                    mode = "game";
                    if (!hasSave) showHelp = true;
                    break;
                case "new":
                    if (confirmNew > 0)
                    {
                        NewGame();
                        mode = "game";
                        showHelp = true;
                        Save();
                    }
                    else confirmNew = 3;
                    break;
                case "help": showHelp = true; break;
                case "settings": OpenSettings(); break;
                case "quit": Quit(); break;
            }
        }

        void OpenSettings()
        {
            if (mode != "settings") prevMode = mode;
            mode = "settings";
            showHelp = false;
        }

        void CloseSettings()
        {
            draggingSlider = false;
            SaveSettings();
            mode = prevMode == "title" || prevMode == "game" || prevMode == "win" ? prevMode : "title";
        }

        void SettingsClick(Vector2 pos)
        {
            var L = SettingsLayout();
            foreach (var (rc, v, _) in L.modeRow) if (rc.Contains(pos)) { ChangeSetting("fullscreen", v); return; }
            foreach (var (rc, i, _) in L.resRow) if (rc.Contains(pos)) { ChangeSetting("res", i); return; }
            foreach (var (rc, v, _) in L.fpsRow) if (rc.Contains(pos)) { ChangeSetting("fps", v); return; }
            if (L.showFps.Contains(pos))
            {
                ChangeSetting("show_fps", !settings.showFps);
                return;
            }
            if (Gx.Inflate(L.musicBar, 20, 30).Contains(pos))
            {
                draggingSlider = true;
                SliderTo(pos);
                return;
            }
            if (L.back.Contains(pos)) CloseSettings();
        }

        void SliderTo(Vector2 pos)
        {
            var sl = SettingsLayout().musicBar;
            float v = Mathf.Clamp01((pos.x - sl.x) / sl.width);
            settings.music = Mathf.Round(v * 100) / 100f;
            music?.SetVolume(v);
        }

        void HandleDrag(Vector2 pos)
        {
            if (mode == "settings")
            {
                if (draggingSlider) SliderTo(pos);
                return;
            }
            if (!mouseDown || mode != "game") return;
            if (TileAt(pos, out int r, out int c))
            {
                var tl = new Vector2Int(r, c);
                if (lastTile != tl)
                {
                    lastTile = tl;
                    ApplyTool(r, c, null, true);
                }
            }
        }

        void OnFocusLost()
        {
            mouseDown = false;
            lastTile = null;
            draggingSlider = false;
            pouring = false;
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus) OnFocusLost();
        }

        // ================================================================ Eingabe: Tasten
        void HandleKey(Key key)
        {
            if (key == Key.F11) ChangeSetting("fullscreen", !settings.fullscreen);
            else if (key == Key.F3) ChangeSetting("show_fps", !settings.showFps);
            else if (showHelp) showHelp = false;
            else if (key == Key.Escape)
            {
                if (mode == "settings") CloseSettings();
                else if (mode == "game")
                {
                    Save();
                    mode = "title";
                }
                else if (mode == "win") mode = "game";
                else Quit();
            }
            else if (mode == "title" && (key == Key.Enter || key == Key.NumpadEnter)) TitleAction("continue");
            else if (mode == "game")
            {
                int digit = DigitOf(key);
                if (key == Key.H) showHelp = true;
                else if (digit >= 1 && digit <= N_TOOLS)
                {
                    int newTool = digit - 1;
                    if (newTool == T_LIGHT && tool == T_LIGHT) CycleLight();
                    tool = newTool;
                }
                else if (key == Key.O) OpenSettings();
                else if (key == Key.V) Sell(null, SellAllRect().center);
                else if (key == Key.E)
                {
                    eventTimer = EVENT_INTERVAL;
                    StartEvent();
                }
            }
        }

        static int DigitOf(Key k)
        {
            if (k >= Key.Digit1 && k <= Key.Digit9) return k - Key.Digit1 + 1;
            if (k >= Key.Numpad1 && k <= Key.Numpad9) return k - Key.Numpad1 + 1;
            return 0;
        }

        static readonly Key[] KEYS =
        {
            Key.F11, Key.F3, Key.Escape, Key.Enter, Key.NumpadEnter, Key.H, Key.O, Key.V, Key.E,
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7,
            Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7,
        };

        void Quit()
        {
            if (mode == "settings") mode = prevMode;
            SaveSettings();
            if (mode == "game" || mode == "win" || hasSave) Save();
            music?.Stop();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnApplicationQuit()
        {
            if (!ready) return;
            SaveSettings();
            if (mode == "game" || mode == "win") Save();
        }

        // ================================================================ Hauptschleife
        void Update()
        {
            if (!ready || LostAfterReload()) return;            Gx.Layout();
            float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);
            fpsSmooth += (1f / Mathf.Max(1e-4f, Time.unscaledDeltaTime) - fpsSmooth) * Mathf.Min(1f, dt * 4);

            var kb = Keyboard.current;
            if (kb != null)
                foreach (var k in KEYS)
                    if (kb[k].wasPressedThisFrame) HandleKey(k);

            var ms = Mouse.current;
            if (ms != null)
            {
                var sp = ms.position.ReadValue();
                mouse = Gx.ToGame(sp);
                if (ms.leftButton.wasPressedThisFrame) HandleClick(mouse, 1);
                if (ms.rightButton.wasPressedThisFrame) HandleClick(mouse, 3);
                if (sp != lastMouseScreen) HandleDrag(mouse);
                lastMouseScreen = sp;
                if (ms.leftButton.wasReleasedThisFrame)
                {
                    mouseDown = false;
                    lastTile = null;
                    if (draggingSlider)
                    {
                        draggingSlider = false;
                        SaveSettings();
                    }
                }
                float wheel = ms.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f && mode == "game")
                {
                    // über der Samen-Liste scrollt das Mausrad, sonst wechselt es beim Licht-Werkzeug die Auswahl
                    if (tab == TAB_SEEDS && SeedListRect().Contains(mouse)) ScrollSeeds(Mathf.Sign(wheel));
                    else if (tool == T_LIGHT) CycleLight(wheel > 0 ? -1 : 1);
                }
                if (mouseDown && !ms.leftButton.isPressed) OnFocusLost();
            }

            if (mode == "game" && !showHelp) UpdateWorld(dt);
            else canTilt *= Mathf.Max(0, 1 - dt * 7);
            UpdateFx(dt);
            UpdateSeedScroll(dt);
            music?.Update(dt, Daylight() < 0.15f);
        }
    }
}
