using UnityEngine;

namespace ARGuns
{
    public enum DroneKind { Normal, Kamikaze, Armored, Sniper, Boss }

    /// <summary>
    /// Drone nemico. Tipi:
    /// - Normale: gira intorno al giocatore e spara colpi lenti e visibili (si schivano spostandosi).
    /// - Kamikaze: veloce, ti viene addosso lampeggiando ed esplode vicino a te.
    /// - Corazzato: grosso, lento e resistente.
    /// - Cecchino: resta lontano, ti punta un laser rosso e poi spara un colpo veloce dove puntava.
    /// - Boss (ogni 5 ondate): enorme, raffiche e ventagli di colpi.
    /// L'occhio rosso è il punto debole. L'accecante lo stordisce per qualche secondo.
    /// </summary>
    public class Drone : SoloTarget
    {
        public DroneKind Kind { get; private set; }
        float orbitRadius, minRadius, orbitSpeed, height, fireInterval, nextFire, stunnedUntil, bob, hitFlash, speed;
        int shotDamage;
        float shotSpeed;
        float angle;
        Transform rotors;
        Renderer eye;
        Renderer body;
        Color bodyColor;
        float size = 1f;

        // Cecchino
        LineRenderer laser;
        float aimStart = -1f;
        Vector3 lockedAim;
        // Kamikaze
        float nextBeep;
        // Boss
        int burstLeft;
        float nextBurstShot;

        public override Color IndicatorColor => Kind switch
        {
            DroneKind.Kamikaze => new Color(1f, 0.85f, 0.1f),
            DroneKind.Sniper => new Color(1f, 0.1f, 0.4f),
            DroneKind.Boss => new Color(0.75f, 0.2f, 1f),
            _ => new Color(1f, 0.25f, 0.15f),
        };

        /// <summary>Crea un drone. dist: scala delle distanze (stanza / aperto), diff: moltiplicatori della difficoltà.</summary>
        public static Drone Spawn(Vector3 sharedPos, int wave, DroneKind kind, SoloDifficultyData diff, float dist)
        {
            var go = new GameObject("Drone_" + kind);
            var d = go.AddComponent<Drone>();
            d.Kind = kind;
            d.SharedPos = sharedPos;
            d.bob = Random.value * 10f;
            d.height = Random.Range(1.3f, 2.3f);
            d.nextFire = Time.time + Random.Range(1.5f, 3f);
            d.speed = 2.5f;
            d.shotSpeed = 4.5f * diff.ShotSpeed;
            d.orbitSpeed = Random.Range(12f, 22f + wave * 2f) * (Random.value < 0.5f ? 1 : -1);
            d.orbitRadius = Random.Range(2.8f, 5f) * dist;
            d.minRadius = 2f * dist;
            int hp = 50 + wave * 10;
            d.fireInterval = Mathf.Max(1.2f, 3.2f - wave * 0.25f);
            d.shotDamage = 8 + wave * 2;
            d.bodyColor = new Color(0.25f, 0.27f, 0.3f);
            Color eyeColor = new Color(1f, 0.1f, 0.05f);

            switch (kind)
            {
                case DroneKind.Kamikaze:
                    hp = 30 + wave * 4;
                    d.size = 0.8f;
                    d.speed = 2.3f * diff.ShotSpeed;
                    d.shotDamage = 35;
                    d.bodyColor = new Color(0.55f, 0.45f, 0.1f);
                    eyeColor = new Color(1f, 0.85f, 0.1f);
                    d.height = Random.Range(1.2f, 1.7f);
                    break;
                case DroneKind.Armored:
                    hp *= 3;
                    d.size = 1.4f;
                    d.speed = 1.5f;
                    d.orbitSpeed *= 0.6f;
                    d.fireInterval *= 1.3f;
                    d.shotDamage = Mathf.RoundToInt(d.shotDamage * 1.2f);
                    d.bodyColor = new Color(0.28f, 0.33f, 0.2f);
                    break;
                case DroneKind.Sniper:
                    hp = Mathf.RoundToInt(hp * 0.8f);
                    d.orbitRadius = Random.Range(6f, 8f) * dist;
                    d.minRadius = 5f * dist;
                    d.orbitSpeed *= 0.35f;
                    d.height = Random.Range(2f, 2.8f);
                    d.fireInterval = Mathf.Max(3f, 5f - wave * 0.15f);
                    d.shotDamage = 25;
                    d.bodyColor = new Color(0.15f, 0.15f, 0.2f);
                    eyeColor = new Color(1f, 0.1f, 0.4f);
                    break;
                case DroneKind.Boss:
                    hp = 400 + wave * 40;
                    d.size = 2.2f;
                    d.speed = 1.2f;
                    d.orbitRadius = Random.Range(4f, 5f) * dist;
                    d.minRadius = 3.5f * dist;
                    d.orbitSpeed = 10f * Mathf.Sign(d.orbitSpeed);
                    d.height = 2.4f;
                    d.fireInterval = 2.6f;
                    d.shotDamage = 10 + wave;
                    d.bodyColor = new Color(0.3f, 0.15f, 0.35f);
                    eyeColor = new Color(1f, 0.2f, 0.9f);
                    break;
            }
            d.Health = Mathf.RoundToInt(hp * diff.Health);
            d.fireInterval *= diff.FireInterval;
            d.shotDamage = Mathf.Max(1, Mathf.RoundToInt(d.shotDamage * diff.Damage));
            d.Radius = 0.32f * d.size;
            d.CritRadius = 0.09f * d.size;

            var model = new GameObject("Model").transform;
            model.SetParent(go.transform, false);
            model.localScale = Vector3.one * d.size;
            d.body = Part(model, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.36f, 0.16f, 0.36f), d.bodyColor).GetComponent<Renderer>();
            d.eye = Part(model, PrimitiveType.Sphere, new Vector3(0, -0.02f, 0.16f), Vector3.one * 0.09f, eyeColor).GetComponent<Renderer>();
            if (kind == DroneKind.Armored || kind == DroneKind.Boss) // piastre di corazza
            {
                Part(model, PrimitiveType.Cube, new Vector3(0.17f, 0, 0), new Vector3(0.04f, 0.12f, 0.24f), d.bodyColor * 0.8f);
                Part(model, PrimitiveType.Cube, new Vector3(-0.17f, 0, 0), new Vector3(0.04f, 0.12f, 0.24f), d.bodyColor * 0.8f);
            }
            if (kind == DroneKind.Sniper) // canna lunga
                Part(model, PrimitiveType.Cylinder, new Vector3(0, -0.07f, 0.2f), new Vector3(0.025f, 0.12f, 0.025f), new Color(0.1f, 0.1f, 0.1f), new Vector3(90, 0, 0));
            d.rotors = new GameObject("Rotors").transform;
            d.rotors.SetParent(model, false);
            foreach (var p in new[] { new Vector3(0.22f, 0.05f, 0.22f), new Vector3(-0.22f, 0.05f, 0.22f), new Vector3(0.22f, 0.05f, -0.22f), new Vector3(-0.22f, 0.05f, -0.22f) })
            {
                Part(model, PrimitiveType.Cube, p * 0.5f, new Vector3(0.03f, 0.02f, 0.3f), d.bodyColor, new Vector3(0, Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg, 0));
                Part(d.rotors, PrimitiveType.Cylinder, p, new Vector3(0.16f, 0.004f, 0.16f), new Color(0.6f, 0.6f, 0.65f, 0.5f));
            }
            if (kind == DroneKind.Sniper)
            {
                d.laser = new GameObject("Laser").AddComponent<LineRenderer>();
                d.laser.transform.SetParent(go.transform, false);
                d.laser.material = new Material(Shader.Find("Sprites/Default"));
                d.laser.positionCount = 2;
                d.laser.useWorldSpace = true;
                d.laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                d.laser.enabled = false;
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
                return (me.SharedPos.Value - SharedPos).normalized * 0.16f * size;
            }
        }

        void Update()
        {
            var me = PlayerNet.Local;
            if (!me || Dead) return;
            Vector3 player = me.SharedPos.Value;
            float floor = me.FloorY.Value;
            bool stunned = Time.time < stunnedUntil;

            if (Kind == DroneKind.Kamikaze) UpdateKamikaze(me, player, stunned);
            else
            {
                // Orbita attorno al giocatore stringendo piano il raggio.
                Vector3 flat = SharedPos - player; flat.y = 0;
                angle = Mathf.Atan2(flat.z, flat.x) * Mathf.Rad2Deg;
                if (!stunned)
                {
                    angle += orbitSpeed * Time.deltaTime;
                    orbitRadius = Mathf.MoveTowards(orbitRadius, minRadius, Time.deltaTime * 0.08f);
                }
                float rad = angle * Mathf.Deg2Rad;
                Vector3 target = player + new Vector3(Mathf.Cos(rad), 0, Mathf.Sin(rad)) * orbitRadius;
                target.y = floor + height + Mathf.Sin((Time.time + bob) * 1.7f) * 0.15f - (stunned ? 0.4f : 0f);
                SharedPos = Vector3.MoveTowards(SharedPos, target, Time.deltaTime * (stunned ? 0.5f : speed));
            }

            Vector3 look = player - SharedPos;
            var rot = Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look.normalized : Vector3.forward, Vector3.up);
            if (stunned) rot *= Quaternion.Euler(Mathf.Sin(Time.time * 20f) * 15f, 0, Mathf.Cos(Time.time * 17f) * 15f);
            SyncWorldTransform(rot);
            rotors.Rotate(0, 1500f * Time.deltaTime, 0, Space.Self);

            hitFlash = Mathf.MoveTowards(hitFlash, 0, Time.deltaTime * 6f);
            body.material.color = Color.Lerp(bodyColor, Color.white, hitFlash);

            if (stunned)
            {
                eye.material.color = new Color(0.3f, 0.3f, 0.3f);
                if (laser) { laser.enabled = false; aimStart = -1f; }
                return;
            }
            if (!me.Alive.Value) { if (laser) laser.enabled = false; return; }

            switch (Kind)
            {
                case DroneKind.Sniper: UpdateSniper(me); break;
                case DroneKind.Boss: UpdateBoss(me); break;
                case DroneKind.Kamikaze: break;
                default:
                    if (Time.time >= nextFire)
                    {
                        nextFire = Time.time + fireInterval * Random.Range(0.8f, 1.2f);
                        FireAt(me.HitShape.Center + Random.insideUnitSphere * 0.25f, shotSpeed, shotDamage, 1f);
                    }
                    break;
            }
        }

        void FireAt(Vector3 aim, float spd, int dmg, float scale)
        {
            Vector3 from = SharedPos + (aim - SharedPos).normalized * 0.25f * size;
            DroneShot.Spawn(from, (aim - from).normalized, dmg, spd, scale);
        }

        void UpdateKamikaze(PlayerNet me, Vector3 player, bool stunned)
        {
            Vector3 target = me.HitShape.Center;
            float dist = Vector3.Distance(SharedPos, target);
            if (!stunned) SharedPos = Vector3.MoveTowards(SharedPos, target, Time.deltaTime * speed);
            // Lampeggia e suona sempre più veloce man mano che si avvicina.
            float rate = Mathf.Lerp(0.12f, 0.6f, Mathf.InverseLerp(1f, 6f, dist));
            bool on = Mathf.Repeat(Time.time, rate) < rate * 0.5f;
            eye.material.color = on ? new Color(1f, 0.9f, 0.2f) : new Color(0.4f, 0.2f, 0f);
            if (Time.time >= nextBeep)
            {
                nextBeep = Time.time + rate;
                var space = SharedSpace.Instance;
                if (space) AudioFx.PlayAt(SoundBank.UiCountdown, space.SharedToWorldPoint(SharedPos), 0.5f);
            }
            if (!stunned && dist < 0.9f && me.Alive.Value)
            {
                me.ServerEnvironmentDamage(shotDamage, "drone kamikaze");
                Explode(1.2f);
            }
        }

        void UpdateSniper(PlayerNet me)
        {
            var space = SharedSpace.Instance;
            if (aimStart < 0)
            {
                laser.enabled = false;
                eye.material.color = new Color(1f, 0.1f, 0.4f);
                if (Time.time >= nextFire) { aimStart = Time.time; AudioFx.PlayAt(SoundBank.Aim, space.SharedToWorldPoint(SharedPos), 0.8f); }
                return;
            }
            float t = Time.time - aimStart;
            // Per 0,9 s segue il giocatore, poi blocca la mira per 0,45 s (è il momento di spostarsi) e spara.
            if (t < 0.9f) lockedAim = me.HitShape.Center;
            laser.enabled = true;
            float w = t < 0.9f ? 0.006f : 0.014f;
            laser.startWidth = laser.endWidth = w;
            Color c = t < 0.9f ? new Color(1f, 0.1f, 0.1f, 0.5f) : (Mathf.Repeat(Time.time * 12f, 1f) < 0.5f ? new Color(1f, 0.1f, 0.1f, 0.95f) : new Color(1f, 0.6f, 0.6f, 0.95f));
            laser.startColor = laser.endColor = c;
            Vector3 dir = (lockedAim - SharedPos).normalized;
            laser.SetPosition(0, space.SharedToWorldPoint(SharedPos + dir * 0.2f * size));
            laser.SetPosition(1, space.SharedToWorldPoint(SharedPos + dir * 30f));
            if (t >= 1.35f)
            {
                FireAt(lockedAim, 16f, shotDamage, 0.8f);
                aimStart = -1f;
                nextFire = Time.time + fireInterval * Random.Range(0.85f, 1.15f);
                laser.enabled = false;
            }
        }

        void UpdateBoss(PlayerNet me)
        {
            eye.material.color = new Color(1f, 0.2f, 0.9f);
            if (burstLeft > 0 && Time.time >= nextBurstShot)
            {
                burstLeft--;
                nextBurstShot = Time.time + 0.22f;
                FireAt(me.HitShape.Center + Random.insideUnitSphere * 0.2f, shotSpeed * 1.1f, shotDamage, 1.3f);
            }
            if (Time.time < nextFire) return;
            nextFire = Time.time + fireInterval * Random.Range(0.85f, 1.15f);
            if (Random.value < 0.6f) { burstLeft = 3; nextBurstShot = Time.time; }
            else
            {
                // Ventaglio di 5 colpi: ci si salva solo spostandosi di lato o abbassandosi.
                Vector3 center = me.HitShape.Center;
                Vector3 side = Vector3.Cross(Vector3.up, (center - SharedPos).normalized);
                for (int i = -2; i <= 2; i++) FireAt(center + side * i * 0.7f, shotSpeed * 0.9f, shotDamage, 1.3f);
            }
        }

        public override void OnFlashed(float intensity) => stunnedUntil = Time.time + (Kind == DroneKind.Boss ? 1.5f : 3f) * intensity + 0.5f;

        protected override void OnHit(int amount, bool crit) => hitFlash = 1f;

        protected override void OnKilled(bool crit) => Explode(Kind == DroneKind.Boss ? 1.8f : 0.8f);

        void Explode(float scale)
        {
            var space = SharedSpace.Instance;
            if (space && space.IsCalibrated)
            {
                var pos = space.SharedToWorldPoint(SharedPos);
                AudioFx.PlayAt(SoundBank.Explosion, pos, 0.7f);
                CombatEffects.Instance?.BlastAt(pos, new Color(1f, 0.5f, 0.1f, 0.9f), scale);
                var cam = Camera.main;
                if (cam) Haptics.Explosion(Mathf.Clamp01(1f - (Vector3.Distance(cam.transform.position, pos) - 1f) / 3f) * 0.6f);
            }
            if (!Dead) ForceRemove();
            Destroy(gameObject);
        }
    }

    /// <summary>Colpo del drone: sfera rossa lenta e ben visibile, fa danno se passa abbastanza vicino al giocatore.</summary>
    public class DroneShot : MonoBehaviour
    {
        const float HitRadius = 0.26f;
        const float MaxLife = 6f;

        Vector3 pos, dir;
        int damage;
        float born, speed;

        public static void Spawn(Vector3 sharedPos, Vector3 dir, int damage, float speed, float scale = 1f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "DroneShot";
            go.transform.localScale = Vector3.one * 0.09f * scale;
            var r = go.GetComponent<Renderer>();
            r.material = new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 0.25f, 0.15f) }; // non dipende dalla luce: si vede sempre
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(halo.GetComponent<Collider>());
            halo.transform.SetParent(go.transform, false);
            halo.transform.localScale = Vector3.one * 2f;
            var hr = halo.GetComponent<Renderer>();
            hr.material = new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 0.3f, 0.2f, 0.25f) };
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.3f;
            trail.startWidth = 0.06f * scale;
            trail.endWidth = 0f;
            trail.material = new Material(Shader.Find("Sprites/Default"));
            trail.startColor = new Color(1f, 0.3f, 0.2f, 0.8f);
            trail.endColor = new Color(1f, 0.3f, 0.2f, 0f);
            var s = go.AddComponent<DroneShot>();
            s.pos = sharedPos;
            s.dir = dir;
            s.damage = damage;
            s.speed = speed;
            s.born = Time.time;
            go.transform.position = SharedSpace.Instance.SharedToWorldPoint(sharedPos);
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
            pos += dir * speed * Time.deltaTime;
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
