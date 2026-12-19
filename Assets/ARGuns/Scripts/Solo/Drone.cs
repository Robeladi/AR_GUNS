using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Drone nemico: gira intorno al giocatore, si avvicina piano e spara colpi lenti e visibili (si possono schivare).
    /// L'occhio rosso è il punto debole. L'accecante lo stordisce per qualche secondo.
    /// </summary>
    public class Drone : SoloTarget
    {
        float orbitRadius, orbitSpeed, height, fireInterval, nextFire, stunnedUntil, bob, hitFlash;
        int shotDamage;
        float angle;
        Transform rotors;
        Renderer eye;
        Renderer body;
        Color bodyColor;

        public static Drone Spawn(Vector3 sharedPos, int wave)
        {
            var go = new GameObject("Drone");
            var d = go.AddComponent<Drone>();
            d.SharedPos = sharedPos;
            d.Radius = 0.32f;
            d.CritRadius = 0.09f;
            d.Health = 50 + wave * 10;
            d.orbitRadius = Random.Range(2.8f, 5f);
            d.orbitSpeed = Random.Range(12f, 22f + wave * 2f) * (Random.value < 0.5f ? 1 : -1);
            d.height = Random.Range(1.3f, 2.3f);
            d.fireInterval = Mathf.Max(1.2f, 3.2f - wave * 0.25f);
            d.nextFire = Time.time + Random.Range(1.5f, 3f);
            d.shotDamage = 8 + wave * 2;
            d.bob = Random.value * 10f;

            d.bodyColor = new Color(0.25f, 0.27f, 0.3f);
            d.body = Part(go.transform, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.36f, 0.16f, 0.36f), d.bodyColor).GetComponent<Renderer>();
            d.eye = Part(go.transform, PrimitiveType.Sphere, new Vector3(0, -0.02f, 0.16f), Vector3.one * 0.09f, new Color(1f, 0.1f, 0.05f)).GetComponent<Renderer>();
            d.rotors = new GameObject("Rotors").transform;
            d.rotors.SetParent(go.transform, false);
            foreach (var p in new[] { new Vector3(0.22f, 0.05f, 0.22f), new Vector3(-0.22f, 0.05f, 0.22f), new Vector3(0.22f, 0.05f, -0.22f), new Vector3(-0.22f, 0.05f, -0.22f) })
            {
                Part(go.transform, PrimitiveType.Cube, p * 0.5f, new Vector3(0.03f, 0.02f, 0.3f), d.bodyColor, new Vector3(0, Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg, 0));
                Part(d.rotors, PrimitiveType.Cylinder, p, new Vector3(0.16f, 0.004f, 0.16f), new Color(0.6f, 0.6f, 0.65f, 0.5f));
            }
            return d;
        }

        // L'occhio è davanti, verso il giocatore.
        protected override Vector3 CritOffset
        {
            get
            {
                var me = PlayerNet.Local;
                if (!me) return Vector3.zero;
                return (me.SharedPos.Value - SharedPos).normalized * 0.16f;
            }
        }

        void Update()
        {
            var me = PlayerNet.Local;
            if (!me || Dead) return;
            Vector3 player = me.SharedPos.Value;
            float floor = me.FloorY.Value;
            bool stunned = Time.time < stunnedUntil;

            // Orbita attorno al giocatore stringendo piano il raggio.
            Vector3 flat = SharedPos - player; flat.y = 0;
            angle = Mathf.Atan2(flat.z, flat.x) * Mathf.Rad2Deg;
            if (!stunned)
            {
                angle += orbitSpeed * Time.deltaTime;
                orbitRadius = Mathf.MoveTowards(orbitRadius, 2f, Time.deltaTime * 0.08f);
            }
            float rad = angle * Mathf.Deg2Rad;
            Vector3 target = player + new Vector3(Mathf.Cos(rad), 0, Mathf.Sin(rad)) * orbitRadius;
            target.y = floor + height + Mathf.Sin((Time.time + bob) * 1.7f) * 0.15f - (stunned ? 0.4f : 0f);
            SharedPos = Vector3.MoveTowards(SharedPos, target, Time.deltaTime * (stunned ? 0.5f : 2.5f));

            Vector3 look = player - SharedPos;
            var rot = Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look.normalized : Vector3.forward, Vector3.up);
            if (stunned) rot *= Quaternion.Euler(Mathf.Sin(Time.time * 20f) * 15f, 0, Mathf.Cos(Time.time * 17f) * 15f);
            SyncWorldTransform(rot);
            rotors.Rotate(0, 1500f * Time.deltaTime, 0, Space.Self);

            hitFlash = Mathf.MoveTowards(hitFlash, 0, Time.deltaTime * 6f);
            body.material.color = Color.Lerp(bodyColor, Color.white, hitFlash);
            eye.material.color = stunned ? new Color(0.3f, 0.3f, 0.3f) : new Color(1f, 0.1f, 0.05f);

            if (!stunned && me.Alive.Value && Time.time >= nextFire)
            {
                nextFire = Time.time + fireInterval * Random.Range(0.8f, 1.2f);
                Vector3 aim = me.HitShape.Center + Random.insideUnitSphere * 0.25f;
                Vector3 from = SharedPos + (aim - SharedPos).normalized * 0.25f;
                DroneShot.Spawn(from, (aim - from).normalized, shotDamage);
            }
        }

        public override void OnFlashed(float intensity) => stunnedUntil = Time.time + 3f * intensity + 0.5f;

        protected override void OnHit(int amount, bool crit) => hitFlash = 1f;

        protected override void OnKilled(bool crit)
        {
            var space = SharedSpace.Instance;
            if (space && space.IsCalibrated)
            {
                var pos = space.SharedToWorldPoint(SharedPos);
                AudioFx.PlayAt(SoundBank.Explosion, pos, 0.7f);
                CombatEffects.Instance?.BlastAt(pos, new Color(1f, 0.5f, 0.1f, 0.9f), 0.8f);
            }
            Destroy(gameObject);
        }
    }

    /// <summary>Colpo del drone: sfera rossa lenta, fa danno se passa abbastanza vicino al giocatore.</summary>
    public class DroneShot : MonoBehaviour
    {
        const float Speed = 6f;
        const float HitRadius = 0.28f;
        const float MaxLife = 5f;

        Vector3 pos, dir;
        int damage;
        float born;

        public static void Spawn(Vector3 sharedPos, Vector3 dir, int damage)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "DroneShot";
            go.transform.localScale = Vector3.one * 0.07f;
            go.GetComponent<Renderer>().material.color = new Color(1f, 0.15f, 0.1f);
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.25f;
            trail.startWidth = 0.05f;
            trail.endWidth = 0f;
            trail.material = new Material(Shader.Find("Sprites/Default"));
            trail.startColor = new Color(1f, 0.3f, 0.2f, 0.8f);
            trail.endColor = new Color(1f, 0.3f, 0.2f, 0f);
            var s = go.AddComponent<DroneShot>();
            s.pos = sharedPos;
            s.dir = dir;
            s.damage = damage;
            s.born = Time.time;
            AudioFx.PlayAt(SoundBank.Shot(WeaponType.Pistol), SharedSpace.Instance.SharedToWorldPoint(sharedPos), 0.4f);
        }

        void Update()
        {
            var space = SharedSpace.Instance;
            var me = PlayerNet.Local;
            if (!space || !me || Time.time - born > MaxLife || SoloGame.Instance == null || !SoloGame.Instance.Running)
            {
                Destroy(gameObject);
                return;
            }
            pos += dir * Speed * Time.deltaTime;
            transform.position = space.SharedToWorldPoint(pos);

            if (!me.Alive.Value) return;
            var shape = me.HitShape;
            float d = Mathf.Min(HitGeometry.PointSegmentDistance(pos, shape.BodyTop, shape.BodyBottom),
                                Vector3.Distance(pos, shape.Head));
            if (d < HitRadius)
            {
                me.ServerEnvironmentDamage(damage, "drone");
                Destroy(gameObject);
            }
            else if (pos.y < me.FloorY.Value) Destroy(gameObject);
        }
    }
}
