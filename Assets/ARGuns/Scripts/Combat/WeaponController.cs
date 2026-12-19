using System;
using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Stato locale delle armi del giocatore: munizioni (infinite, si ricarica il caricatore), ricarica,
    /// cadenza, mira tenendo premuto, dispersione dinamica (raffica + movimento), granate.
    /// Il risultato dei colpi lo decide il server (vedi PlayerNet.ShootRpc).
    /// </summary>
    public class WeaponController : MonoBehaviour
    {
        public static WeaponController Instance { get; private set; }

        public WeaponType Current { get; private set; } = WeaponType.Assault;
        /// <summary>Mira attiva (pulsante tenuto premuto, non in ricarica né mentre estrai l'arma).</summary>
        public bool Aiming { get; private set; }
        /// <summary>0 = arma al fianco, 1 = completamente in mira (segue AdsTime).</summary>
        public float AimAmount { get; private set; }
        /// <summary>Dispersione attuale in gradi: base (fianco/mira) + raffica + movimento.</summary>
        public float CurrentSpread { get; private set; }
        /// <summary>Velocità del telefono in m/s (filtrata).</summary>
        public float MoveSpeed { get; private set; }
        public float CurrentZoom => Mathf.Lerp(1f, WeaponData.Get(Current).AdsZoom, AimAmount);
        public bool Reloading => reloadEnd > 0;
        /// <summary>0..1 della ricarica (per il pompa: del colpo che sta inserendo).</summary>
        public float ReloadProgress => Reloading ? Mathf.Clamp01(1f - (reloadEnd - Time.time) / CurrentReloadStep) : 0;
        /// <summary>Il pompa si ricarica un colpo alla volta (e si può sparare in mezzo).</summary>
        public bool ShellByShell => WeaponData.Get(Current).Pellets > 1;
        float CurrentReloadStep => ShellByShell ? ShellTime(WeaponData.Get(Current)) : WeaponData.Get(Current).ReloadTime;
        static float ShellTime(WeaponData w) => w.ReloadTime / w.MagSize;
        public int Ammo => ammo[(int)Current];
        public int GrenadeCount(GrenadeType t) => grenades[(int)t];

        public event Action Fired;
        public event Action DryFire;
        public event Action ReloadStarted;
        public event Action ShellLoaded;
        public event Action Switched;

        /// <summary>Impostati dall'HUD.</summary>
        public bool TriggerHeld { get; set; }
        public bool AimHeld { get; set; }
        bool triggerPressed;

        readonly int[] ammo = new int[WeaponData.Count];
        readonly int[] grenades = new int[2];
        float reloadEnd;
        float nextFire;
        float drawEnd;
        float bloom;
        Vector3 lastCamPos;
        bool hasLastCamPos;
        bool wasAlive;

        void Awake()
        {
            Instance = this;
            RefillAll();
        }

        public void PressTrigger() => triggerPressed = true;

        void RefillAll()
        {
            for (int i = 0; i < ammo.Length; i++) ammo[i] = WeaponData.Catalog[i].MagSize;
            for (int i = 0; i < grenades.Length; i++) grenades[i] = GrenadeData.Catalog[i].PerLife;
            reloadEnd = 0;
            bloom = 0;
            Aiming = false;
            AimAmount = 0;
        }

        bool CanAct(out PlayerNet me)
        {
            me = PlayerNet.Local;
            return me && me.Alive.Value && SharedSpace.Instance && SharedSpace.Instance.IsCalibrated && Camera.main;
        }

        void Update()
        {
            var me = PlayerNet.Local;
            bool alive = me && me.Alive.Value;
            if (alive && !wasAlive) RefillAll(); // respawn
            wasAlive = alive;

            if (Reloading && Time.time >= reloadEnd)
            {
                var cw = WeaponData.Get(Current);
                if (ShellByShell)
                {
                    ammo[(int)Current]++;
                    ShellLoaded?.Invoke();
                    reloadEnd = ammo[(int)Current] < cw.MagSize ? Time.time + ShellTime(cw) : 0;
                }
                else
                {
                    ammo[(int)Current] = cw.MagSize;
                    reloadEnd = 0;
                }
            }

            bool pressed = triggerPressed;
            triggerPressed = false;
            var w = WeaponData.Get(Current);
            UpdateAimAndSpread(w, alive);
            if (!CanAct(out me)) return;

            bool wantsFire = w.Automatic ? TriggerHeld : pressed;
            // Pompa: sparare interrompe la ricarica se c'è almeno un colpo.
            if (wantsFire && Reloading && ShellByShell && ammo[(int)Current] > 0) reloadEnd = 0;
            if (!wantsFire || Time.time < nextFire || Reloading) return;

            if (ammo[(int)Current] <= 0)
            {
                DryFire?.Invoke();
                Reload();
                return;
            }
            Fire(me, w);
        }

        void UpdateAimAndSpread(WeaponData w, bool alive)
        {
            // Velocità del telefono: allarga la dispersione quando ti muovi.
            var cam = Camera.main;
            if (cam && Time.deltaTime > 0)
            {
                Vector3 p = cam.transform.position;
                float speed = hasLastCamPos ? (p - lastCamPos).magnitude / Time.deltaTime : 0f;
                lastCamPos = p;
                hasLastCamPos = true;
                MoveSpeed = Mathf.Lerp(MoveSpeed, Mathf.Min(speed, 4f), 1f - Mathf.Exp(-Time.deltaTime * 6f));
            }

            Aiming = AimHeld && alive && !Reloading && Time.time >= drawEnd;
            float aimRate = 1f / Mathf.Max(0.05f, w.AdsTime);
            AimAmount = Mathf.MoveTowards(AimAmount, Aiming ? 1f : 0f, Time.deltaTime * aimRate);

            bloom = Mathf.MoveTowards(bloom, 0f, Time.deltaTime * w.BloomRecovery);
            float moving = Mathf.Max(0f, MoveSpeed - 0.15f); // ignora il tremolio della mano
            CurrentSpread = Mathf.Lerp(w.HipSpread, w.AdsSpread, AimAmount) + bloom + moving * w.MoveSpread;
        }

        void Fire(PlayerNet me, WeaponData w)
        {
            var cam = Camera.main;
            var t = cam.transform;
            var space = SharedSpace.Instance;
            BodyZone zone;
            Vector3 dir;
            if (w.Pellets > 1)
            {
                // Pompa: la rosa di pallini copre il cerchio del mirino, conta il centro; il danno dipende dalla distanza.
                dir = t.forward;
                zone = BodyDetection.Query();
            }
            else
            {
                Vector2 dev = UnityEngine.Random.insideUnitCircle * CurrentSpread;
                dir = Quaternion.AngleAxis(dev.x, t.up) * Quaternion.AngleAxis(-dev.y, t.right) * t.forward;
                zone = BodyDetection.QueryDeviated(dev, cam);
            }
            me.ShootRpc((byte)Current, space.WorldToSharedPoint(t.position), space.WorldToSharedDir(dir), (byte)zone);

            ammo[(int)Current]--;
            bloom = Mathf.Min(w.BloomMax, bloom + w.BloomPerShot);
            nextFire = Time.time + w.FireInterval;
            Fired?.Invoke();
            if (ammo[(int)Current] == 0) Reload();
        }

        public void Reload()
        {
            if (Reloading || ammo[(int)Current] == WeaponData.Get(Current).MagSize) return;
            reloadEnd = Time.time + CurrentReloadStep;
            ReloadStarted?.Invoke();
        }

        public void Select(WeaponType t)
        {
            if (t == Current) return;
            Current = t;
            reloadEnd = 0;          // cambiare arma annulla la ricarica
            AimAmount = 0;
            bloom = 0;
            var w = WeaponData.Get(t);
            drawEnd = Time.time + w.DrawTime; // tempo per estrarre l'arma (la mitragliatrice è lenta)
            nextFire = Mathf.Max(nextFire, drawEnd);
            Switched?.Invoke();
        }

        public float DrawProgress => WeaponData.Get(Current).DrawTime <= 0 ? 1f
            : Mathf.Clamp01(1f - (drawEnd - Time.time) / WeaponData.Get(Current).DrawTime);

        public void ThrowGrenade(GrenadeType t)
        {
            if (!CanAct(out var me) || grenades[(int)t] <= 0) return;
            grenades[(int)t]--;
            var cam = Camera.main.transform;
            Vector3 dir = (cam.forward + Vector3.up * GrenadeData.ThrowUpBias).normalized;
            Vector3 origin = cam.position + cam.forward * 0.2f;
            var space = SharedSpace.Instance;
            me.ThrowGrenadeRpc((byte)t, space.WorldToSharedPoint(origin), space.WorldToSharedDir(dir * GrenadeData.ThrowSpeed));
        }
    }
}
