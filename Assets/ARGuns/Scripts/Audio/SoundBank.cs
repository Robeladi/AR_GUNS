using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Suoni sintetizzati via codice (rumore filtrato + toni), così il prototipo non ha bisogno di file audio.
    /// Si possono sostituire in seguito con registrazioni vere.
    /// </summary>
    public static class SoundBank
    {
        const int Rate = 44100;
        static AudioClip pistol, smg, shotgun, assault, lmg, marksman, reload, empty, explosion, flashBang, ring, hit, kill, hurt, swap, thr, pump, shell;

        public static AudioClip Shot(WeaponType t) => t switch
        {
            WeaponType.Pistol => pistol ??= Gunshot("Pistol", 0.35f, 0.055f, 0.55f, 140f, 0.5f),
            WeaponType.Smg => smg ??= Gunshot("Smg", 0.18f, 0.03f, 0.6f, 150f, 0.4f),
            WeaponType.Shotgun => shotgun ??= Gunshot("Shotgun", 0.7f, 0.14f, 0.3f, 60f, 1f),
            WeaponType.Assault => assault ??= Gunshot("Assault", 0.28f, 0.045f, 0.45f, 110f, 0.6f),
            WeaponType.Lmg => lmg ??= Gunshot("Lmg", 0.32f, 0.06f, 0.35f, 90f, 0.75f),
            _ => marksman ??= Gunshot("Marksman", 0.75f, 0.12f, 0.3f, 75f, 0.85f),
        };

        public static AudioClip Reload => reload ??= Clicks("Reload", new[] { 0.0f, 0.35f, 0.5f }, 0.7f);
        public static AudioClip Empty => empty ??= Clicks("Empty", new[] { 0.0f }, 0.1f);
        public static AudioClip Pump => pump ??= Clicks("Pump", new[] { 0.0f, 0.16f }, 0.3f);
        public static AudioClip Shell => shell ??= Clicks("Shell", new[] { 0.0f }, 0.12f);
        public static AudioClip Swap => swap ??= Clicks("Swap", new[] { 0.0f, 0.12f }, 0.25f);
        public static AudioClip Explosion => explosion ??= Gunshot("Explosion", 1.6f, 0.45f, 0.08f, 45f, 1f);
        public static AudioClip FlashBang => flashBang ??= Gunshot("FlashBang", 0.6f, 0.08f, 0.6f, 90f, 0.8f);
        public static AudioClip Ring => ring ??= Tone("Ring", 3.5f, 3600f, 0.25f, 0.9f);
        public static AudioClip HitTick => hit ??= Tone("Hit", 0.06f, 2200f, 0.5f, 25f);
        public static AudioClip KillTick => kill ??= Tone("Kill", 0.18f, 1500f, 0.5f, 10f);
        public static AudioClip Hurt => hurt ??= Gunshot("Hurt", 0.25f, 0.08f, 0.05f, 60f, 0.7f);
        public static AudioClip Throw => thr ??= Whoosh("Throw", 0.25f);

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
