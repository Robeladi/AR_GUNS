using System.Collections;
using UnityEngine;

namespace ARGuns
{
    /// <summary>Effetti visivi nel mondo AR: scie dei colpi, impatti, lampo sui colpiti, granate, esplosioni.</summary>
    public class CombatEffects : MonoBehaviour
    {
        public static CombatEffects Instance { get; private set; }
        Material lineMat, fxMat;

        public void BlastAt(Vector3 worldPos, Color color, float size) => StartCoroutine(Blast(worldPos, color, size));

        void Awake()
        {
            Instance = this;
            lineMat = new Material(Shader.Find("Sprites/Default"));
            fxMat = new Material(Shader.Find("Sprites/Default")); // non illuminato e trasparente
        }

        void OnEnable()
        {
            PlayerNet.ShotFx += OnShot;
            PlayerNet.GrenadeThrown += OnGrenade;
        }

        void OnDisable()
        {
            PlayerNet.ShotFx -= OnShot;
            PlayerNet.GrenadeThrown -= OnGrenade;
        }

        void OnShot(Vector3 origin, Vector3 end, ulong shooter, WeaponType weapon, bool hit)
        {
            var space = SharedSpace.Instance;
            if (!space || !space.IsCalibrated) return;
            bool mine = PlayerNet.Local && PlayerNet.Local.OwnerClientId == shooter;
            // I propri colpi partono dalla volata dell'arma in mano; quelli degli altri dal loro telefono.
            Vector3 a = mine && WeaponViewModel.HasMuzzle ? WeaponViewModel.MuzzleWorld : space.SharedToWorldPoint(origin);
            // Niente audio per gli spari degli altri: ogni telefono suona solo i propri colpi, così il suono
            // arriva davvero dalla posizione di chi spara e si capisce la direzione.
            Vector3 b = space.SharedToWorldPoint(end);
            var w = WeaponData.Get(weapon);

            if (w.Pellets <= 1) StartCoroutine(Tracer(a, b));
            else
            {
                // Pompa: rosa di pallini attorno alla direzione del colpo.
                Vector3 dir = (b - a).normalized;
                float len = Mathf.Min((b - a).magnitude, w.Range);
                Vector3 side = Vector3.Cross(dir, Vector3.up).normalized;
                if (side.sqrMagnitude < 0.01f) side = Vector3.right;
                Vector3 up = Vector3.Cross(side, dir);
                for (int i = 0; i < w.Pellets; i++)
                {
                    Vector2 r = Random.insideUnitCircle * Mathf.Tan(w.HipSpread * Mathf.Deg2Rad);
                    StartCoroutine(Tracer(a, a + (dir + side * r.x + up * r.y).normalized * len));
                }
            }

            if (hit) StartCoroutine(HitFlash(b));          // niente sangue: solo un lampo rosso
            else
            {
                // Colpo a vuoto: polvere e scintille dove la traiettoria tocca il pavimento.
                Vector3 d = end - origin;
                float floor = space.FloorY;
                if (d.y < -1e-3f && origin.y > floor)
                {
                    float t = (floor - origin.y) / d.y;
                    if (t > 0f && t <= 1f) StartCoroutine(Dust(space.SharedToWorldPoint(origin + d * t)));
                }
            }
        }

        /// <summary>Scia del proiettile: sottilissima e quasi trasparente.</summary>
        IEnumerator Tracer(Vector3 a, Vector3 b)
        {
            var go = new GameObject("Tracer");
            var lr = go.AddComponent<LineRenderer>();
            lr.material = lineMat;
            lr.positionCount = 2;
            // La scia parte un po' avanti e copre solo un tratto del percorso, come un proiettile in volo.
            Vector3 dir = b - a;
            float len = dir.magnitude;
            if (len < 0.05f) { Destroy(go); yield break; }
            dir /= len;
            lr.startWidth = 0.004f;
            lr.endWidth = 0.002f;
            lr.startColor = new Color(1f, 0.92f, 0.7f, 0f);
            lr.endColor = new Color(1f, 0.9f, 0.6f, 0.22f);
            const float dur = 0.07f;
            float segment = Mathf.Min(1.5f, len * 0.5f);
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float head = Mathf.Lerp(0.3f, len, t / dur);
                lr.SetPosition(0, a + dir * Mathf.Max(0.3f, head - segment));
                lr.SetPosition(1, a + dir * head);
                yield return null;
            }
            Destroy(go);
        }

        static MaterialPropertyBlock mpb;
        /// <summary>Colore per oggetto senza creare copie del materiale.</summary>
        static void SetColor(GameObject go, Color c)
        {
            mpb ??= new MaterialPropertyBlock();
            var r = go.GetComponent<Renderer>();
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_Color", c);
            r.SetPropertyBlock(mpb);
        }

        GameObject FxSphere(Vector3 pos, Color c, float size)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(s.GetComponent<Collider>());
            var r = s.GetComponent<Renderer>();
            r.sharedMaterial = fxMat;
            SetColor(s, c);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.transform.position = pos;
            s.transform.localScale = Vector3.one * size;
            return s;
        }

        /// <summary>Bersaglio colpito: lampo rosso e qualche scintilla, senza sangue.</summary>
        IEnumerator HitFlash(Vector3 pos)
        {
            var core = FxSphere(pos, new Color(1f, 0.15f, 0.1f, 0.85f), 0.05f);
            StartCoroutine(Sparks(pos, 6, new Color(1f, 0.35f, 0.2f, 1f), 1.5f));
            const float dur = 0.12f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                core.transform.localScale = Vector3.one * Mathf.Lerp(0.05f, 0.18f, k);
                SetColor(core, new Color(1f, 0.15f, 0.1f, 0.85f * (1f - k)));
                yield return null;
            }
            Destroy(core);
        }

        /// <summary>Impatto sul pavimento: sbuffo di polvere e scintille.</summary>
        IEnumerator Dust(Vector3 pos)
        {
            StartCoroutine(Sparks(pos, 4, new Color(1f, 0.8f, 0.4f, 1f), 1.2f));
            var puff = FxSphere(pos, new Color(0.55f, 0.5f, 0.45f, 0.5f), 0.04f);
            const float dur = 0.5f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                puff.transform.localScale = Vector3.one * Mathf.Lerp(0.04f, 0.22f, k);
                puff.transform.position = pos + Vector3.up * k * 0.08f;
                SetColor(puff, new Color(0.55f, 0.5f, 0.45f, 0.5f * (1f - k)));
                yield return null;
            }
            Destroy(puff);
        }

        IEnumerator Sparks(Vector3 pos, int count, Color c, float speed)
        {
            var parts = new GameObject[count];
            var vel = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                parts[i] = FxSphere(pos, c, 0.012f);
                vel[i] = (Random.onUnitSphere + Vector3.up * 0.5f).normalized * speed * Random.Range(0.5f, 1f);
            }
            const float dur = 0.25f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                for (int i = 0; i < count; i++)
                {
                    vel[i] += Physics.gravity * Time.deltaTime;
                    parts[i].transform.position += vel[i] * Time.deltaTime;
                }
                yield return null;
            }
            foreach (var p in parts) Destroy(p);
        }

        void OnGrenade(GrenadeType type, Vector3 origin, Vector3 velocity, float floorY, ulong thrower)
        {
            StartCoroutine(GrenadeFlight(type, origin, velocity, floorY));
        }

        IEnumerator GrenadeFlight(GrenadeType type, Vector3 p, Vector3 v, float floorY)
        {
            var space = SharedSpace.Instance;
            if (!space || !space.IsCalibrated) yield break;
            var g = GrenadeData.Get(type);

            // Modello low poly (granata a frammentazione o accecante); se manca, una sfera colorata.
            var prefab = Resources.Load<GameObject>(type == GrenadeType.Explosive ? "Weapons/GrenadeFrag" : "Weapons/GrenadeFlash");
            GameObject ball;
            if (prefab)
            {
                ball = Instantiate(prefab);
                ball.transform.localScale = Vector3.one * 1.3f; // un po' più grande del vero, per vederla in volo
            }
            else
            {
                ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(ball.GetComponent<Collider>());
                ball.transform.localScale = Vector3.one * 0.08f;
                ball.GetComponent<Renderer>().material.color = type == GrenadeType.Explosive ? new Color(0.2f, 0.35f, 0.15f) : new Color(0.7f, 0.7f, 0.75f);
            }
            var spinAxis = Random.onUnitSphere;

            float t = 0, acc = 0;
            while (t < g.Fuse)
            {
                acc += Time.deltaTime;
                while (acc >= GrenadeBallistics.Dt && t < g.Fuse)
                {
                    float vyBefore = v.y;
                    GrenadeBallistics.Step(ref p, ref v, floorY);
                    if (vyBefore < -0.6f && v.y >= 0f) // rimbalzo sul pavimento
                        AudioFx.PlayAt(SoundBank.Bounce, space.SharedToWorldPoint(p), Mathf.Clamp01(-vyBefore / 5f));
                    acc -= GrenadeBallistics.Dt;
                    t += GrenadeBallistics.Dt;
                }
                ball.transform.position = space.SharedToWorldPoint(p);
                if (v.sqrMagnitude > 0.05f) ball.transform.Rotate(spinAxis, 540f * Time.deltaTime, Space.World); // rotola in volo
                yield return null;
            }

            Vector3 worldPos = space.SharedToWorldPoint(p);
            Destroy(ball);
            AudioFx.PlayAt(type == GrenadeType.Explosive ? SoundBank.Explosion : SoundBank.FlashBang, worldPos, 1f);
            var cam = Camera.main;
            if (cam && PlayerNet.Local && PlayerNet.Local.Alive.Value)
            {
                // Vibrazione per le esplosioni vicine: piena entro il raggio, svanisce a 3 volte il raggio.
                float d = Vector3.Distance(cam.transform.position, worldPos);
                float r = Mathf.Max(0.5f, g.Radius);
                Haptics.Explosion(Mathf.Clamp01(1f - (d - r) / (2f * r)) * (type == GrenadeType.Explosive ? 1f : 0.6f));
            }
            if (type == GrenadeType.Explosive) yield return Explosion(worldPos, g.Radius);
            else yield return FlashBang(worldPos);
        }

        static Light FlashLight(Vector3 pos, Color c, float range, float intensity)
        {
            var go = new GameObject("FxLight");
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>Granata esplosiva: palla di fuoco, luce, onda d'urto a terra e fumo che sale.</summary>
        IEnumerator Explosion(Vector3 pos, float radius)
        {
            StartCoroutine(Blast(pos, new Color(1f, 0.55f, 0.15f, 0.9f), radius * 0.45f));
            StartCoroutine(Shockwave(pos, radius));
            StartCoroutine(Sparks(pos, 10, new Color(1f, 0.7f, 0.3f, 1f), 4f));
            var light = FlashLight(pos + Vector3.up * 0.3f, new Color(1f, 0.6f, 0.3f), radius * 2f, 6f);
            var smoke = new GameObject[10];
            var drift = new Vector3[smoke.Length];
            var smokeColor = new Color[smoke.Length];
            for (int i = 0; i < smoke.Length; i++)
            {
                var off = Random.insideUnitSphere * radius * 0.15f; off.y = Mathf.Abs(off.y);
                float g = Random.Range(0.25f, 0.4f);
                smokeColor[i] = new Color(g, g, g, 0.6f);
                smoke[i] = FxSphere(pos + off, smokeColor[i], 0.2f);
                drift[i] = new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.25f, 0.5f), Random.Range(-0.15f, 0.15f));
            }
            const float dur = 2.5f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                light.intensity = Mathf.Lerp(6f, 0f, t / 0.3f);
                for (int i = 0; i < smoke.Length; i++)
                {
                    smoke[i].transform.position += drift[i] * Time.deltaTime;
                    smoke[i].transform.localScale = Vector3.one * Mathf.Lerp(0.2f, radius * 0.35f, Mathf.Sqrt(k));
                    var c = smokeColor[i];
                    c.a = 0.6f * (1f - k);
                    SetColor(smoke[i], c);
                }
                yield return null;
            }
            Destroy(light.gameObject);
            foreach (var sm in smoke) Destroy(sm);
        }

        /// <summary>Anello che si allarga sul pavimento fino al raggio della granata.</summary>
        IEnumerator Shockwave(Vector3 pos, float radius)
        {
            var go = new GameObject("Shockwave");
            var lr = go.AddComponent<LineRenderer>();
            lr.material = lineMat;
            lr.loop = true;
            const int n = 40;
            lr.positionCount = n;
            const float dur = 0.4f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                float r = Mathf.Lerp(0.2f, radius, 1f - (1f - k) * (1f - k));
                for (int i = 0; i < n; i++)
                {
                    float a = i / (float)n * Mathf.PI * 2f;
                    lr.SetPosition(i, pos + new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r));
                }
                lr.widthMultiplier = Mathf.Lerp(0.15f, 0.02f, k);
                var c = new Color(1f, 0.95f, 0.85f, 0.5f * (1f - k));
                lr.startColor = c; lr.endColor = c;
                yield return null;
            }
            Destroy(go);
        }

        /// <summary>Accecante: lampo bianco intenso nel mondo (lo schermo bianco lo fa l'HUD a chi è accecato).</summary>
        IEnumerator FlashBang(Vector3 pos)
        {
            var light = FlashLight(pos, Color.white, 12f, 8f);
            StartCoroutine(Blast(pos, new Color(1f, 1f, 1f, 0.95f), 1.2f));
            StartCoroutine(Sparks(pos, 8, Color.white, 3f));
            var smoke = FxSphere(pos, new Color(0.85f, 0.85f, 0.85f, 0.4f), 0.2f);
            const float dur = 1.5f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                light.intensity = Mathf.Lerp(8f, 0f, t / 0.2f);
                smoke.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1.0f, Mathf.Sqrt(k));
                smoke.transform.position += Vector3.up * 0.2f * Time.deltaTime;
                SetColor(smoke, new Color(0.85f, 0.85f, 0.85f, 0.4f * (1f - k)));
                yield return null;
            }
            Destroy(light.gameObject);
            Destroy(smoke);
        }

        IEnumerator Blast(Vector3 pos, Color color, float maxSize)
        {
            var s = FxSphere(pos, color, 0.1f);
            const float dur = 0.35f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                s.transform.localScale = Vector3.one * Mathf.Lerp(0.1f, maxSize, k);
                SetColor(s, new Color(color.r, color.g, color.b, color.a * (1f - k * k)));
                yield return null;
            }
            Destroy(s);
        }
    }
}
