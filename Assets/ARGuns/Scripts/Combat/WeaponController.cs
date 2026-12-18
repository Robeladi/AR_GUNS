using System;
using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Stato locale delle armi del giocatore: munizioni, ricarica, cadenza, mira, granate.
    /// Il risultato dei colpi lo decide il server (vedi PlayerNet.ShootRpc).
    /// </summary>
    public class WeaponController : MonoBehaviour
    {
        public static WeaponController Instance { get; private set; }

        public WeaponType Current { get; private set; } = WeaponType.Assault;
        public bool Aiming { get; private set; }
        public bool Reloading => reloadEnd > 0;
        public float ReloadProgress => Reloading ? 1f - (reloadEnd - Time.time) / WeaponData.Get(Current).ReloadTime : 0;
        public int Ammo => ammo[(int)Current];
        public int GrenadeCount(GrenadeType t) => grenades[(int)t];

        public event Action Fired;
        public event Action DryFire;
        public event Action ReloadStarted;
        public event Action Switched;

        /// <summary>Impostati dall'HUD.</summary>
        public bool TriggerHeld { get; set; }
        bool triggerPressed;

        readonly int[] ammo = new int[3];
        readonly int[] grenades = new int[2];
        float reloadEnd;
        float nextFire;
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
            Aiming = false;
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
                ammo[(int)Current] = WeaponData.Get(Current).MagSize;
                reloadEnd = 0;
            }

            bool pressed = triggerPressed;
            triggerPressed = false;
            if (!CanAct(out me)) return;

            var w = WeaponData.Get(Current);
            bool wantsFire = w.Automatic ? TriggerHeld : pressed;
            if (!wantsFire || Time.time < nextFire || Reloading) return;

            if (ammo[(int)Current] <= 0)
            {
                DryFire?.Invoke();
                Reload();
                return;
            }
            Fire(me, w);
        }

        void Fire(PlayerNet me, WeaponData w)
        {
            var cam = Camera.main.transform;
            float spread = Aiming ? w.AdsSpread : w.HipSpread;
            Vector2 r = UnityEngine.Random.insideUnitCircle * spread;
            Vector3 dir = Quaternion.AngleAxis(r.x, cam.up) * Quaternion.AngleAxis(r.y, cam.right) * cam.forward;

            var space = SharedSpace.Instance;
            var screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            bool body = BodyDetection.Current.IsPersonAtScreenPoint(screenCenter);
            me.ShootRpc((byte)Current, space.WorldToSharedPoint(cam.position), space.WorldToSharedDir(dir), body);

            ammo[(int)Current]--;
            nextFire = Time.time + w.FireInterval;
            Fired?.Invoke();
            if (ammo[(int)Current] == 0) Reload();
        }

        public void Reload()
        {
            if (Reloading || ammo[(int)Current] == WeaponData.Get(Current).MagSize) return;
            reloadEnd = Time.time + WeaponData.Get(Current).ReloadTime;
            Aiming = false;
            ReloadStarted?.Invoke();
        }

        public void Select(WeaponType t)
        {
            if (t == Current) return;
            Current = t;
            reloadEnd = 0;          // cambiare arma annulla la ricarica
            Aiming = false;
            nextFire = Time.time + 0.4f; // tempo per estrarre l'arma
            Switched?.Invoke();
        }

        public void ToggleAim()
        {
            if (Reloading) return;
            Aiming = !Aiming;
        }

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
