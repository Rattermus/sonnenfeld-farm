// Generative Hintergrundmusik (Port von musik.py).
// Alle Klänge werden beim Start berechnet (keine Audiodateien). Ein kleiner Sequenzer spielt daraus eine ruhige,
// sich ständig verändernde Melodie: tagsüber in Dur (C – Am – F – G), nachts verträumter (Am – F – C – G).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sonnenfeld
{
    public sealed class FarmMusic
    {
        const int RATE = 22050;
        const float STEP = 0.36f;          // Dauer einer Achtelnote in Sekunden

        static readonly (string name, int bass, int[] tones)[] DAY_PROG =
        {
            ("C", 48, new[] { 60, 64, 67 }), ("Am", 45, new[] { 57, 60, 64 }), ("F", 41, new[] { 53, 57, 60 }), ("G", 43, new[] { 55, 59, 62 }),
        };
        static readonly (string name, int bass, int[] tones)[] NIGHT_PROG =
        {
            ("Am", 45, new[] { 57, 60, 64 }), ("F", 41, new[] { 53, 57, 60 }), ("C", 48, new[] { 60, 64, 67 }), ("G", 43, new[] { 55, 59, 62 }),
        };
        static readonly int[] PENTA = { 72, 74, 76, 79, 81, 84, 86 };

        public bool ok;
        float volume = 0.5f;
        readonly AudioSource src;
        readonly Dictionary<string, AudioClip> sounds = new Dictionary<string, AudioClip>();
        readonly System.Random rng = new System.Random();
        float timer;
        int step, bar;
        bool night;
        (string name, int bass, int[] tones)[] prog = DAY_PROG;
        int lastMel = 76;

        static float Freq(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

        public FarmMusic(GameObject host)
        {
            try
            {
                src = host.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                foreach (var (name, root, tones) in DAY_PROG)
                {
                    var fs = new float[tones.Length];
                    for (int i = 0; i < tones.Length; i++) fs[i] = Freq(tones[i]);
                    sounds["pad " + name] = Clip("pad " + name, Pad(fs, STEP * 8 + 1.2f), 0.55f);
                    sounds["bass " + name] = Clip("bass " + name, Bass(Freq(root), 1.5f), 0.75f);
                }
                var notes = new SortedSet<int>(PENTA);
                foreach (var (_, _, tones) in DAY_PROG)
                    foreach (int m in tones) notes.Add(m + 12);
                foreach (int m in notes)
                    sounds["pluck " + m] = Clip("pluck " + m, Pluck(Freq(m), 1.3f), 0.6f);
                ok = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Musik nicht verfügbar: " + e.Message);
                ok = false;
            }
        }

        // ------------------------------------------------------------ Synthese
        static AudioClip Clip(string name, float[] samples, float gain)
        {
            float peak = 1e-6f;
            foreach (float v in samples) peak = Mathf.Max(peak, Mathf.Abs(v));
            float k = 0.976f * gain / peak;     // 32000 / 32768 wie im Original
            for (int i = 0; i < samples.Length; i++) samples[i] *= k;
            var clip = AudioClip.Create(name, samples.Length, 1, RATE, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>Gezupfter Ton (wie eine Harfe): kurzer Anschlag, die Obertöne verklingen schneller.</summary>
        static float[] Pluck(float f, float dur)
        {
            int n = (int)(RATE * dur);
            var o = new float[n];
            double w = 2 * Math.PI * f / RATE;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)RATE;
                double a = Math.Min(1.0, t / 0.004);
                o[i] = (float)(a * (Math.Sin(w * i) * Math.Exp(-t * 3.2)
                                    + 0.35 * Math.Sin(2 * w * i) * Math.Exp(-t * 6.0)
                                    + 0.12 * Math.Sin(3 * w * i) * Math.Exp(-t * 9.0)));
            }
            return o;
        }

        /// <summary>Weicher Akkord-Klang: langsam ein- und ausblenden, leicht verstimmte Zweittöne, sanftes Tremolo.</summary>
        static float[] Pad(float[] freqs, float dur)
        {
            int n = (int)(RATE * dur);
            var o = new float[n];
            const double att = 0.9, rel = 1.4;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)RATE;
                double env = Math.Min(1.0, Math.Min(t / att, Math.Max(0.0, (dur - t) / rel)));
                double trem = 0.85 + 0.15 * Math.Sin(t * 2.4);
                double v = 0;
                foreach (float f in freqs)
                {
                    double w1 = 2 * Math.PI * f / RATE, w2 = 2 * Math.PI * f * 1.004 / RATE;
                    v += Math.Sin(w1 * i) + 0.5 * Math.Sin(w2 * i);
                }
                o[i] = (float)(v * env * trem);
            }
            return o;
        }

        /// <summary>Bass-Ton: Grundton plus etwas Oktave, klingt langsam ab.</summary>
        static float[] Bass(float f, float dur)
        {
            int n = (int)(RATE * dur);
            var o = new float[n];
            double w = 2 * Math.PI * f / RATE;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)RATE;
                double a = Math.Min(1.0, t / 0.01);
                o[i] = (float)(a * Math.Exp(-t * 2.0) * (Math.Sin(w * i) + 0.3 * Math.Sin(2 * w * i)));
            }
            return o;
        }

        // ------------------------------------------------------------ Steuerung
        public void SetVolume(float v) => volume = Mathf.Clamp01(v);

        public void Stop()
        {
            if (src != null) src.Stop();
        }

        void Play(string key, float vol)
        {
            if (!ok || volume <= 0.001f || !sounds.TryGetValue(key, out var clip)) return;
            src.PlayOneShot(clip, vol * volume);
        }

        /// <summary>Einmal pro Bild aufrufen: spielt alle Achtelnoten, die inzwischen fällig sind.</summary>
        public void Update(float dt, bool isNight)
        {
            if (!ok) return;
            timer -= dt;
            while (timer <= 0)
            {
                timer += STEP;
                Tick(isNight);
            }
        }

        void Tick(bool isNight)
        {
            if (step == 0 && bar % 4 == 0)
            {
                night = isNight;
                prog = isNight ? NIGHT_PROG : DAY_PROG;
            }
            var (name, _, tones) = prog[bar % 4];
            if (step == 0)
            {
                Play("pad " + name, isNight ? 0.30f : 0.26f);
                Play("bass " + name, 0.42f);
            }
            int s = step;
            float density = night ? 0.45f : 0.65f;
            if (s % 2 == 0 || rng.NextDouble() < density * 0.4f)
            {
                int m = tones[(s / 2 + bar) % 3] + 12;
                if (rng.NextDouble() < (night ? 0.55 : 0.75))
                    Play("pluck " + m, s % 2 == 0 ? 0.22f : 0.15f);
            }
            if (s == 4 && rng.NextDouble() < 0.6) Play("bass " + name, 0.30f);
            if (s % 2 == 1 && rng.NextDouble() < density * 0.55f)
            {
                int i = Array.IndexOf(PENTA, lastMel);
                if (i < 0) i = 2;
                int[] steps = { -2, -1, -1, 0, 1, 1, 2 };
                i = Mathf.Clamp(i + steps[rng.Next(steps.Length)], 0, PENTA.Length - 1);
                lastMel = PENTA[i];
                Play("pluck " + lastMel, !night ? 0.24f : 0.18f);
            }
            step++;
            if (step >= 8)
            {
                step = 0;
                bar++;
            }
        }
    }
}
