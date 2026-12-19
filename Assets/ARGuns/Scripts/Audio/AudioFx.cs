using System.Collections;
using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Suoni del giocatore locale (2D, forti) e suoni nel mondo AR (3D: esplosioni, rimbalzi, droni).
    /// Gli spari degli altri giocatori NON vengono riprodotti qui: li senti dal loro telefono, nella
    /// direzione reale da cui arrivano.
    /// </summary>
    public class AudioFx : MonoBehaviour
    {
        const int ShotVoices = 6;
        static AudioFx instance;
        AudioSource source2D;
        AudioSource ringSource;
        AudioSource[] shotPool;
        int nextShot;
        int lastHealth = GameConfig.MaxHealth;
        bool wasAiming;
        int reloadToken;

        void Awake()
        {
            instance = this;
            source2D = New2D();
            ringSource = New2D();
            shotPool = new AudioSource[ShotVoices];
            for (int i = 0; i < ShotVoices; i++) shotPool[i] = New2D();
        }

        AudioSource New2D()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0;
            return s;
        }

        void Start()
        {
            var wc = WeaponController.Instance;
            wc.Fired += () =>
            {
                reloadToken++; // uno sparo interrompe la ricarica (pompa): niente "caricatore inserito" in ritardo
                PlayShot(SoundBank.Shot(wc.Current));
                if (wc.Current == WeaponType.Shotgun) StartCoroutine(PlayLater(SoundBank.Pump, 0.8f, 0.18f));
            };
            wc.ShellLoaded += () => Play(SoundBank.Shell, 0.8f);
            wc.DryFire += () => Play(SoundBank.Empty, 0.9f);
            wc.ReloadStarted += () =>
            {
                if (wc.ShellByShell) return; // la pompa suona cartuccia per cartuccia
                var w = WeaponData.Get(wc.Current);
                Play(SoundBank.ReloadOut(wc.Current), 0.85f);
                StartCoroutine(ReloadIn(wc, wc.Current, w.ReloadTime * 0.7f, ++reloadToken));
            };
            wc.Switched += () => { reloadToken++; Play(SoundBank.Swap, 0.7f); };
            PlayerNet.LocalHitConfirmed += (head, kill) =>
            {
                if (kill) Play(SoundBank.KillTick, 1f);
                else if (head) Play(SoundBank.HeadTick, 1f);
                else Play(SoundBank.HitTick, 0.8f);
            };
            PlayerNet.LocalFlashed += intensity =>
            {
                ringSource.clip = SoundBank.Ring;
                ringSource.volume = Mathf.Clamp01(intensity);
                ringSource.Play();
            };
            PlayerNet.GrenadeThrown += (type, o, v, floor, thrower) =>
            {
                if (!PlayerNet.Local || PlayerNet.Local.OwnerClientId != thrower) return;
                Play(SoundBank.Spoon, 0.6f);                        // leva/sicura
                StartCoroutine(PlayLater(SoundBank.Throw, 0.8f, 0.08f)); // lancio
            };
        }

        void Update()
        {
            var wc = WeaponController.Instance;
            if (wc)
            {
                if (wc.Aiming && !wasAiming) Play(SoundBank.Aim, 0.45f);
                wasAiming = wc.Aiming;
            }
            var me = PlayerNet.Local;
            if (!me) { lastHealth = GameConfig.MaxHealth; return; }
            int hp = me.Health.Value;
            if (hp < lastHealth) Play(SoundBank.Hurt, 1f);
            lastHealth = hp;
        }

        IEnumerator ReloadIn(WeaponController wc, WeaponType weapon, float delay, int token)
        {
            yield return new WaitForSeconds(delay);
            if (token == reloadToken && wc.Reloading && wc.Current == weapon)
                Play(SoundBank.ReloadIn(weapon), 0.9f);
        }

        IEnumerator PlayLater(AudioClip clip, float volume, float delay)
        {
            yield return new WaitForSeconds(delay);
            Play(clip, volume);
        }

        void PlayShot(AudioClip clip)
        {
            if (!clip) return;
            // Più voci: le raffiche non si tagliano a vicenda. Leggera variazione di tono a ogni colpo.
            var src = shotPool[nextShot];
            nextShot = (nextShot + 1) % ShotVoices;
            src.pitch = Random.Range(0.95f, 1.05f);
            src.clip = clip;
            src.volume = 1f;
            src.Play();
        }

        public static void Play(AudioClip clip, float volume)
        {
            if (instance && clip) instance.source2D.PlayOneShot(clip, volume);
        }

        /// <summary>Tintinnio del bossolo che tocca terra, poco dopo l'espulsione.</summary>
        public static void CasingDrop(bool shotgunShell)
        {
            if (instance) instance.StartCoroutine(instance.PlayLater(SoundBank.Casing, shotgunShell ? 0.25f : 0.35f, Random.Range(0.4f, 0.55f)));
        }

        /// <summary>Suono posizionato nel mondo AR (esplosioni, rimbalzi delle granate, droni).</summary>
        public static void PlayAt(AudioClip clip, Vector3 worldPos, float volume)
        {
            if (!clip) return;
            var go = new GameObject("Sfx3D");
            go.transform.position = worldPos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1f;
            src.maxDistance = 60f;
            src.Play();
            Destroy(go, clip.length + 0.1f);
        }
    }
}
