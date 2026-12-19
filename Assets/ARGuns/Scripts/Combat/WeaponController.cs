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
        public void AddGrenades(int n) { for (int i = 0; i < grenades.Length; i++) grenades[i] += n; }

        public event Action Fired;
        public event Action DryFire;
        public event Action ReloadStarted;
        public event Action ShellLoaded;
        public event Action Switched;
        public event Action ReloadFinished;

        /// <summary>Rinculo del mirino in gradi (x = destra, y = su): sale a ogni colpo e torna al centro da solo.</summary>
        public Vector2 RecoilOffset { get; private set; }
        int burstShots;
        float lastShotAt = -10f;
        // Fucile d'assalto: deviazione laterale sempre uguale (destra, poi sinistra, poi destra), impari a controllarla.
        static readonly float[] AssaultPattern = { 0.05f, 0.12f, 0.18f, 0.12f, 0f, -0.15f, -0.26f, -0.3f, -0.2f, -0.05f, 0.12f, 0.25f, 0.3f, 0.2f };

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
            RecoilOffset = Vector2.zero;
            Aiming = false;
            AimAmount = 0;
            // Nuova vita: arma principale dell'equipaggiamento in mano.
            Loadout.ApplyForNewLife();
            if (Current != Loadout.Active)
            {
                Current = Loadout.Active;
                Switched?.Invoke();
            }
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
                    if (reloadEnd == 0) ReloadFinished?.Invoke();
                }
                else
                {
                    ammo[(int)Current] = cw.MagSize;
                    reloadEnd = 0;
                    ReloadFinished?.Invoke();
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
            // Il mirino torna al centro poco dopo l'ultimo colpo.
            if (Time.time - lastShotAt > Mathf.Min(0.12f, w.FireInterval * 1.3f))
                RecoilOffset = Vector2.Lerp(RecoilOffset, Vector2.zero, 1f - Mathf.Exp(-Time.deltaTime * 7f));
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
                Vector2 r = RecoilOffset;
                dir = Quaternion.AngleAxis(r.x, t.up) * Quaternion.AngleAxis(-r.y, t.right) * t.forward;
                zone = BodyDetection.QueryDeviated(r, cam);
            }
            else
            {
                Vector2 dev = UnityEngine.Random.insideUnitCircle * CurrentSpread + RecoilOffset;
                dir = Quaternion.AngleAxis(dev.x, t.up) * Quaternion.AngleAxis(-dev.y, t.right) * t.forward;
                zone = BodyDetection.QueryDeviated(dev, cam);
            }
            me.ShootRpc((byte)Current, space.WorldToSharedPoint(t.position), space.WorldToSharedDir(dir), (byte)zone);

            ammo[(int)Current]--;
            bloom = Mathf.Min(w.BloomMax, bloom + w.BloomPerShot);
            AddRecoil(w);
            nextFire = Time.time + w.FireInterval;
            Fired?.Invoke();
            if (ammo[(int)Current] == 0) Reload();
        }

        void AddRecoil(WeaponData w)
        {
            if (Time.time - lastShotAt > Mathf.Max(0.35f, w.FireInterval * 1.5f)) burstShots = 0;
            float rnd(float a) => UnityEngine.Random.Range(-a, a);
            float climb = 1f + burstShots * 0.05f; // a raffica sale sempre di più
            Vector2 k; float max;
            switch (Current)
            {
                case WeaponType.Pistol: k = new Vector2(rnd(0.3f), 1.1f); max = 4f; break;
                case WeaponType.Smg: k = new Vector2(rnd(0.25f), 0.3f * climb); max = 4f; break;
                case WeaponType.Shotgun: k = new Vector2(rnd(0.5f), 2.4f); max = 4f; break;
                case WeaponType.Assault: k = new Vector2(AssaultPattern[burstShots % AssaultPattern.Length], 0.42f * climb); max = 5f; break;
                case WeaponType.Lmg:
                    // Mitragliatrice: caotica, ogni tanto uno strattone laterale.
                    k = new Vector2(rnd(0.45f) + (UnityEngine.Random.value < 0.15f ? rnd(0.9f) : 0f), 0.35f * climb + rnd(0.15f));
                    max = 6f; break;
                default: k = new Vector2(rnd(0.35f), 1.8f); max = 4f; break;
            }
            k *= Mathf.Lerp(1f, 0.7f, AimAmount); // mirando il rinculo è più contenuto
            var r = RecoilOffset + k;
            r.y = Mathf.Clamp(r.y, -1f, max);
            r.x = Mathf.Clamp(r.x, -max * 0.6f, max * 0.6f);
            RecoilOffset = r;
            burstShots++;
            lastShotAt = Time.time;
        }

        public void Reload()
        {
            if (Reloading || ammo[(int)Current] == WeaponData.Get(Current).MagSize) return;
            reloadEnd = Time.time + CurrentReloadStep;
            ReloadStarted?.Invoke();
        }

        /// <summary>Passa dall'arma principale alla pistola e viceversa.</summary>
        public void SwapWeapon() => Select(Current == WeaponType.Pistol ? Loadout.Active : WeaponType.Pistol);

        /// <summary>Arma a cui passeresti con SwapWeapon.</summary>
        public WeaponType OtherWeapon => Current == WeaponType.Pistol ? Loadout.Active : WeaponType.Pistol;

        public void Select(WeaponType t)
        {
            if (t == Current) return;
            if (t != WeaponType.Pistol && t != Loadout.Active) return; // solo armi dell'equipaggiamento
            Current = t;
            reloadEnd = 0;          // cambiare arma annulla la ricarica
            AimAmount = 0;
            bloom = 0;
            RecoilOffset = Vector2.zero;
            var w = WeaponData.Get(t);
            drawEnd = Time.time + w.DrawTime; // tempo per estrarre l'arma (la mitragliatrice è lenta)
            nextFire = Mathf.Max(nextFire, drawEnd);
            Switched?.Invoke();
        }

        public float DrawProgress => WeaponData.Get(Current).DrawTime <= 0 ? 1f
            : Mathf.Clamp01(1f - (drawEnd - Time.time) / WeaponData.Get(Current).DrawTime);

        /// <summary>Punto di partenza e velocità del lancio, nello spazio condiviso (usati anche dall'anteprima).</summary>
        public bool GetThrow(out Vector3 sharedOrigin, out Vector3 sharedVelocity)
        {
            sharedOrigin = sharedVelocity = Vector3.zero;
            var space = SharedSpace.Instance;
            var camera = Camera.main;
            if (!space || !space.IsCalibrated || !camera) return false;
            var cam = camera.transform;
            Vector3 dir = (cam.forward + Vector3.up * GrenadeData.ThrowUpBias).normalized;
            Vector3 origin = cam.position + cam.forward * 0.2f;
            sharedOrigin = space.WorldToSharedPoint(origin);
            sharedVelocity = space.WorldToSharedDir(dir * GrenadeData.ThrowSpeed);
            return true;
        }

        public void ThrowGrenade(GrenadeType t)
        {
            if (!CanAct(out var me) || grenades[(int)t] <= 0) return;
            if (!GetThrow(out var origin, out var velocity)) return;
            grenades[(int)t]--;
            me.ThrowGrenadeRpc((byte)t, origin, velocity);
        }
    }
}
