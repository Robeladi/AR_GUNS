using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Vibrazioni del telefono. Su Android usa il Vibrator di sistema con durata e intensità diverse
    /// (VibrationEffect, Android 8+); sui telefoni senza controllo dell'intensità varia solo la durata.
    /// Su iPhone Unity offre solo una vibrazione fissa: la usiamo solo per gli eventi importanti.
    /// </summary>
    public static class Haptics
    {
        public static bool Enabled = true;

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static AndroidJavaClass effectClass;
        static int sdk;
        static bool ready, failed;

        static bool Init()
        {
            if (ready) return true;
            if (failed) return false;
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                sdk = version.GetStatic<int>("SDK_INT");
                if (sdk >= 26) effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                ready = vibrator != null;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Vibrazione non disponibile: " + e.Message);
            }
            failed = !ready;
            return ready;
        }

        static void OneShot(int ms, int amplitude)
        {
            if (!Enabled || !Init()) return;
            try
            {
                if (sdk >= 26)
                {
                    using var eff = effectClass.CallStatic<AndroidJavaObject>("createOneShot", (long)ms, Mathf.Clamp(amplitude, 1, 255));
                    vibrator.Call("vibrate", eff);
                }
                else Handheld.Vibrate(); // Android molto vecchio: vibrazione fissa (aggiunge anche il permesso VIBRATE)
            }
            catch (System.Exception) { failed = true; ready = false; }
        }

        static void Pattern(long[] timings, int[] amplitudes)
        {
            if (!Enabled || !Init()) return;
            try
            {
                if (sdk >= 26)
                {
                    using var eff = effectClass.CallStatic<AndroidJavaObject>("createWaveform", timings, amplitudes, -1);
                    vibrator.Call("vibrate", eff);
                }
                else Handheld.Vibrate();
            }
            catch (System.Exception) { failed = true; ready = false; }
        }
#else
        static void OneShot(int ms, int amplitude)
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (Enabled && amplitude >= 200 && ms >= 80) Handheld.Vibrate();
#endif
        }

        static void Pattern(long[] timings, int[] amplitudes)
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (Enabled && amplitudes.Length > 0 && amplitudes[amplitudes.Length - 1] >= 200) Handheld.Vibrate();
#endif
        }
#endif

        static readonly long[] reloadTimings = { 0, 18, 70, 28 };
        static readonly int[] reloadAmps = { 0, 110, 0, 170 };

        /// <summary>Colpo sparato: secco per pistola/SMG, forte per pompa e precisione, ritmato per la mitragliatrice.</summary>
        public static void Shot(WeaponType t)
        {
            switch (t)
            {
                case WeaponType.Pistol: OneShot(22, 150); break;
                case WeaponType.Smg: OneShot(14, 110); break;
                case WeaponType.Shotgun: OneShot(85, 255); break;
                case WeaponType.Assault: OneShot(24, 165); break;
                case WeaponType.Lmg: OneShot(40, 200); break; // a 600 colpi/min diventa un battito regolare
                default: OneShot(70, 235); break;            // fucile di precisione
            }
        }

        /// <summary>Sei stato colpito: più forte se il danno è alto.</summary>
        public static void Hurt(int damage) => OneShot(Mathf.RoundToInt(Mathf.Lerp(70, 160, damage / 60f)), Mathf.RoundToInt(Mathf.Lerp(150, 255, damage / 60f)));

        /// <summary>Esplosione vicina: intensity 0..1 in base alla distanza.</summary>
        public static void Explosion(float intensity)
        {
            if (intensity <= 0.05f) return;
            int amp = Mathf.RoundToInt(Mathf.Lerp(60, 255, intensity));
            Pattern(new long[] { 0, 120, 30, Mathf.RoundToInt(Mathf.Lerp(80, 260, intensity)) }, new[] { 0, amp, 0, amp / 2 });
        }

        /// <summary>Ricarica completata: doppio tocco leggero.</summary>
        public static void ReloadDone() => Pattern(reloadTimings, reloadAmps);
    }
}
