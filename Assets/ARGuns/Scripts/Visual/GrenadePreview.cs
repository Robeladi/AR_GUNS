using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Traiettoria della granata mentre tieni premuto il pulsante: arco tratteggiato fino al punto in cui
    /// esploderà e un cerchio a terra. Usa la stessa simulazione del server, quindi è esatta.
    /// </summary>
    public class GrenadePreview : MonoBehaviour
    {
        const int MaxPoints = 240;
        LineRenderer line;
        LineRenderer ring;
        readonly Vector3[] pts = new Vector3[MaxPoints];
        GrenadeType? showing;

        public void Show(GrenadeType t) => showing = t;
        public void Hide() => showing = null;

        void Awake()
        {
            var shader = Shader.Find("Sprites/Default");
            line = MakeLine("GrenadeArc", shader, 0.012f);
            ring = MakeLine("GrenadeLanding", shader, 0.01f);
            ring.loop = true;
            ring.positionCount = 32;
            line.enabled = ring.enabled = false;
        }

        LineRenderer MakeLine(string name, Shader shader, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.material = new Material(shader);
            lr.widthMultiplier = width;
            lr.numCapVertices = 2;
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        void LateUpdate()
        {
            var wc = WeaponController.Instance;
            var space = SharedSpace.Instance;
            var me = PlayerNet.Local;
            bool ok = showing.HasValue && wc && space && space.IsCalibrated && me && me.Alive.Value
                      && wc.GrenadeCount(showing.Value) > 0 && wc.GetThrow(out _, out _);
            line.enabled = ring.enabled = ok;
            if (!ok) return;

            var type = showing.Value;
            var g = GrenadeData.Get(type);
            wc.GetThrow(out Vector3 p, out Vector3 v);
            float floor = me.FloorY.Value;
            int n = 0, every = 2; // un punto ogni 2 passi di simulazione
            int steps = Mathf.CeilToInt(g.Fuse / GrenadeBallistics.Dt);
            for (int i = 0; i <= steps && n < MaxPoints; i++)
            {
                if (i % every == 0) pts[n++] = space.SharedToWorldPoint(p);
                if (i < steps) GrenadeBallistics.Step(ref p, ref v, floor);
            }
            pts[n - 1] = space.SharedToWorldPoint(p);
            line.positionCount = n;
            line.SetPositions(pts);

            Color c = type == GrenadeType.Explosive ? new Color(1f, 0.45f, 0.2f, 0.7f) : new Color(0.85f, 0.92f, 1f, 0.7f);
            line.startColor = new Color(c.r, c.g, c.b, 0.15f);
            line.endColor = c;
            ring.startColor = ring.endColor = c;

            // Cerchio nel punto di esplosione (raggio fisso piccolo: indica il punto, non l'area del danno).
            Vector3 center = space.SharedToWorldPoint(new Vector3(p.x, floor + 0.01f, p.z));
            for (int i = 0; i < 32; i++)
            {
                float a = i / 32f * Mathf.PI * 2f;
                ring.SetPosition(i, center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.25f);
            }
        }
    }
}
