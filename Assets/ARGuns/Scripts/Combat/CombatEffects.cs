using System.Collections;
using UnityEngine;

namespace ARGuns
{
    /// <summary>Effetti visivi nel mondo AR: traccianti dei colpi avversari, granate, esplosioni.</summary>
    public class CombatEffects : MonoBehaviour
    {
        public static CombatEffects Instance { get; private set; }
        Material lineMat;

        public void BlastAt(Vector3 worldPos, Color color, float size) => StartCoroutine(Blast(worldPos, color, size));

        void Awake()
        {
            Instance = this;
            lineMat = new Material(Shader.Find("Sprites/Default"));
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

        void OnShot(Vector3 origin, Vector3 end, ulong shooter, WeaponType weapon)
        {
            var space = SharedSpace.Instance;
            if (!space || !space.IsCalibrated) return;
            if (PlayerNet.Local && PlayerNet.Local.OwnerClientId == shooter) return; // il proprio tracciante non si vede bene: si usa il lampo in HUD
            Vector3 a = space.SharedToWorldPoint(origin);
            AudioFx.PlayAt(SoundBank.Shot(weapon), a, 1f);
            Vector3 b = space.SharedToWorldPoint(end);
            var w = WeaponData.Get(weapon);
            if (w.Pellets <= 1) { StartCoroutine(Tracer(a, b)); return; }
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

        IEnumerator Tracer(Vector3 a, Vector3 b)
        {
            var go = new GameObject("Tracer");
            var lr = go.AddComponent<LineRenderer>();
            lr.material = lineMat;
            lr.positionCount = 2;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            lr.startWidth = 0.02f;
            lr.endWidth = 0.01f;
            lr.startColor = new Color(1f, 0.9f, 0.5f, 1f);
            lr.endColor = new Color(1f, 0.6f, 0.2f, 0.4f);
            yield return new WaitForSeconds(0.06f);
            Destroy(go);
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
                    GrenadeBallistics.Step(ref p, ref v, floorY);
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
            yield return Blast(worldPos, type == GrenadeType.Explosive ? new Color(1f, 0.5f, 0.1f, 0.9f) : new Color(1f, 1f, 1f, 0.95f),
                               type == GrenadeType.Explosive ? g.Radius * 0.6f : 1.2f);
        }

        IEnumerator Blast(Vector3 pos, Color color, float maxSize)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(s.GetComponent<Collider>());
            s.transform.position = pos;
            var r = s.GetComponent<Renderer>();
            r.material.color = color;
            const float dur = 0.35f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                s.transform.localScale = Vector3.one * Mathf.Lerp(0.1f, maxSize, t / dur);
                yield return null;
            }
            Destroy(s);
        }
    }
}
