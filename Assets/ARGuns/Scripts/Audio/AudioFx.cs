using UnityEngine;

namespace ARGuns
{
    /// <summary>Riproduce i suoni del giocatore locale (2D) e quelli nel mondo AR (3D).</summary>
    public class AudioFx : MonoBehaviour
    {
        static AudioFx instance;
        AudioSource source2D;
        AudioSource ringSource;
        int lastHealth = GameConfig.MaxHealth;

        void Awake()
        {
            instance = this;
            source2D = gameObject.AddComponent<AudioSource>();
            source2D.playOnAwake = false;
            source2D.spatialBlend = 0;
            ringSource = gameObject.AddComponent<AudioSource>();
            ringSource.playOnAwake = false;
            ringSource.spatialBlend = 0;
        }

        void Start()
        {
            var wc = WeaponController.Instance;
            wc.Fired += () =>
            {
                Play(SoundBank.Shot(wc.Current), 0.9f);
                if (wc.Current == WeaponType.Shotgun) StartCoroutine(PlayLater(SoundBank.Pump, 0.7f, 0.18f));
            };
            wc.ShellLoaded += () => Play(SoundBank.Shell, 0.8f);
            wc.DryFire += () => Play(SoundBank.Empty, 0.8f);
            wc.ReloadStarted += () => { if (!wc.ShellByShell) Play(SoundBank.Reload, 0.8f); };
            wc.Switched += () => Play(SoundBank.Swap, 0.6f);
            PlayerNet.LocalHitConfirmed += (head, kill) => Play(kill ? SoundBank.KillTick : SoundBank.HitTick, head ? 1f : 0.7f);
            PlayerNet.LocalFlashed += intensity =>
            {
                ringSource.clip = SoundBank.Ring;
                ringSource.volume = Mathf.Clamp01(intensity);
                ringSource.Play();
            };
            PlayerNet.GrenadeThrown += (type, o, v, floor, thrower) =>
            {
                if (PlayerNet.Local && PlayerNet.Local.OwnerClientId == thrower) Play(SoundBank.Throw, 0.8f);
            };
        }

        void Update()
        {
            var me = PlayerNet.Local;
            if (!me) { lastHealth = GameConfig.MaxHealth; return; }
            int hp = me.Health.Value;
            if (hp < lastHealth) Play(SoundBank.Hurt, 1f);
            lastHealth = hp;
        }

        System.Collections.IEnumerator PlayLater(AudioClip clip, float volume, float delay)
        {
            yield return new WaitForSeconds(delay);
            Play(clip, volume);
        }

        public static void Play(AudioClip clip, float volume)
        {
            if (instance) instance.source2D.PlayOneShot(clip, volume);
        }

        /// <summary>Suono posizionato nel mondo AR (es. spari dell'avversario, esplosioni).</summary>
        public static void PlayAt(AudioClip clip, Vector3 worldPos, float volume)
        {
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
