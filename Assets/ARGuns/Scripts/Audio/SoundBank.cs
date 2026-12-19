using System.Collections.Generic;
using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Suoni del gioco. Usa le registrazioni vere CC0 in Resources/Sounds (vedi ThirdParty/NOTICE.md e
    /// Tools/sounds); se un file manca, ripiega su un suono sintetizzato via codice.
    /// Le serie con più variazioni (es. Shot_Pistol_0..4) vengono scelte a caso.
    /// </summary>
    public static class SoundBank
    {
        const int Rate = 44100;
        static AudioClip pistol, smg, shotgun, assault, lmg, marksman, reload, empty, explosion, flashBang, ring, hit, kill, hurt, swap, thr, pump, shell;
        static readonly Dictionary<string, AudioClip[]> sets = new();

        /// <summary>Tutte le variazioni "nome_0", "nome_1"... oppure il singolo file "nome".</summary>
        static AudioClip[] Set(string name)
        {
            if (sets.TryGetValue(name, out var cached)) return cached;
            var list = new List<AudioClip>();
            for (int i = 0; i < 16; i++)
            {
                var c = Resources.Load<AudioClip>("Sounds/" + name + "_" + i);
                if (!c) break;
                list.Add(c);
            }
            if (list.Count == 0)
            {
                var single = Resources.Load<AudioClip>("Sounds/" + name);
                if (single) list.Add(single);
            }
            var arr = list.ToArray();
            sets[name] = arr;
            return arr;
        }

        static AudioClip Pick(string name, AudioClip fallback)
        {
            var s = Set(name);
            return s.Length > 0 ? s[Random.Range(0, s.Length)] : fallback;
        }

        static AudioClip SynthShot(WeaponType t) => t switch
        {
            WeaponType.Pistol => pistol ??= Gunshot("Pistol", 0.35f, 0.055f, 0.55f, 140f, 0.5f),
            WeaponType.Smg => smg ??= Gunshot("Smg", 0.18f, 0.03f, 0.6f, 150f, 0.4f),
            WeaponType.Shotgun => shotgun ??= Gunshot("Shotgun", 0.7f, 0.14f, 0.3f, 60f, 1f),
            WeaponType.Assault => assault ??= Gunshot("Assault", 0.28f, 0.045f, 0.45f, 110f, 0.6f),
            WeaponType.Lmg => lmg ??= Gunshot("Lmg", 0.32f, 0.06f, 0.35f, 90f, 0.75f),
            _ => marksman ??= Gunshot("Marksman", 0.75f, 0.12f, 0.3f, 75f, 0.85f),
        };

        /// <summary>Sparo vero dell'arma, una variazione a caso.</summary>
        public static AudioClip Shot(WeaponType t) => Pick("Shot_" + t, SynthShot(t));

        static bool PistolReload(WeaponType t) => t == WeaponType.Pistol || t == WeaponType.Smg;
        public static AudioClip ReloadOut(WeaponType t) => Pick(PistolReload(t) ? "ReloadOut_Pistol" : "ReloadOut_Rifle", Reload);
        public static AudioClip ReloadIn(WeaponType t) => Pick(PistolReload(t) ? "ReloadIn_Pistol" : "ReloadIn_Rifle", null);
        public static AudioClip Reload => reload ??= Clicks("Reload", new[] { 0.0f, 0.35f, 0.5f }, 0.7f);
        public static AudioClip Empty => Set("Click").Length > 0 ? Set("Click")[0] : empty ??= Clicks("Empty", new[] { 0.0f }, 0.1f);
        public static AudioClip Pump => Pick("Pump", pump ??= Clicks("Pump", new[] { 0.0f, 0.16f }, 0.3f));
        public static AudioClip Shell => Pick("ShellInsert", shell ??= Clicks("Shell", new[] { 0.0f }, 0.12f));
        public static AudioClip Swap => Set("Click").Length > 2 ? Set("Click")[2] : swap ??= Clicks("Swap", new[] { 0.0f, 0.12f }, 0.25f);
        public static AudioClip Aim => Set("Click").Length > 4 ? Set("Click")[4] : Swap;
        public static AudioClip Casing => Pick("Casing", null);
        public static AudioClip Bounce => Pick("Bounce", null);
        public static AudioClip Spoon => Pick("Spoon", null);
        public static AudioClip Explosion => Pick("Explosion", explosion ??= Gunshot("Explosion", 1.6f, 0.45f, 0.08f, 45f, 1f));
        public static AudioClip FlashBang => Pick("FlashBang", flashBang ??= Gunshot("FlashBang", 0.6f, 0.08f, 0.6f, 90f, 0.8f));
        public static AudioClip Ring => ring ??= Tone("Ring", 3.5f, 3600f, 0.25f, 0.9f); // fischio nelle orecchie
        public static AudioClip HitTick => Pick("HitTick", hit ??= Tone("Hit", 0.06f, 2200f, 0.5f, 25f));
        public static AudioClip HeadTick => Pick("HeadTick", HitTick);
        public static AudioClip KillTick => Pick("KillTick", kill ??= Tone("Kill", 0.18f, 1500f, 0.5f, 10f));
        public static AudioClip Hurt => hurt ??= Gunshot("Hurt", 0.25f, 0.08f, 0.05f, 60f, 0.7f);
        public static AudioClip Throw => Pick("Throw", thr ??= Whoosh("Throw", 0.25f));
        public static AudioClip UiClick => Pick("UiClick", null);
        public static AudioClip UiCountdown => Pick("UiCountdown", null);
        public static AudioClip UiGo => Pick("UiGo", null);
        public static AudioClip Victory => Pick("Victory", null);
        public static AudioClip Defeat => Pick("Defeat", null);

        /// <param name="decay">costante di tempo del decadimento (s)</param>
        /// <param name="brightness">0 = rumore molto filtrato (cupo), 1 = rumore pieno</param>
        /// <param name="thumpHz">frequenza del colpo basso</param>
        static AudioClip Gunshot(string name, float length, float decay, float brightness, float thumpHz, float thumpGain)
        {
            int n = (int)(length * Rate);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0, a = Mathf.Lerp(0.02f, 0.9f, brightness);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2 - 1);
                lp += a * (noise - lp);
                float env = Mathf.Exp(-t / decay);
                float attack = Mathf.Clamp01(t / 0.002f);
                float thump = Mathf.Sin(2 * Mathf.PI * thumpHz * t * (1f - t * 0.5f)) * Mathf.Exp(-t / (decay * 1.5f)) * thumpGain;
                data[i] = Mathf.Clamp((lp * 1.6f + thump) * env * attack, -1f, 1f);
            }
            return Make(name, data);
        }

        static AudioClip Clicks(string name, float[] times, float length)
        {
            int n = (int)(length * Rate);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            foreach (float start in times)
            {
                int s = (int)(start * Rate);
                for (int i = 0; i < (int)(0.03f * Rate) && s + i < n; i++)
                {
                    float t = i / (float)Rate;
                    float v = ((float)(rng.NextDouble() * 2 - 1) * 0.5f + Mathf.Sin(2 * Mathf.PI * 1800f * t) * 0.5f) * Mathf.Exp(-t / 0.006f);
                    data[s + i] += v * 0.8f;
                }
            }
            return Make(name, data);
        }

        static AudioClip Tone(string name, float length, float hz, float gain, float decayRate)
        {
            int n = (int)(length * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                data[i] = Mathf.Sin(2 * Mathf.PI * hz * t) * gain * Mathf.Exp(-t * decayRate) * Mathf.Clamp01(t / 0.005f);
            }
            return Make(name, data);
        }

        static AudioClip Whoosh(string name, float length)
        {
            int n = (int)(length * Rate);
            var data = new float[n];
            var rng = new System.Random(7);
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += 0.08f * ((float)(rng.NextDouble() * 2 - 1) - lp);
                data[i] = lp * Mathf.Sin(Mathf.PI * t / length) * 1.5f;
            }
            return Make(name, data);
        }

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
