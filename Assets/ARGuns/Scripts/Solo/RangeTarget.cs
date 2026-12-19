using UnityEngine;

namespace ARGuns
{
    /// <summary>Sagoma del poligono: un disco con centro rosso che si gira verso il giocatore e sparisce dopo qualche secondo.</summary>
    public class RangeTarget : SoloTarget
    {
        public float Lifetime = 4f;
        float born;
        float pop;

        public static RangeTarget Spawn(Vector3 sharedPos)
        {
            var go = new GameObject("RangeTarget");
            var t = go.AddComponent<RangeTarget>();
            t.SharedPos = sharedPos;
            t.Radius = 0.28f;
            t.CritRadius = 0.08f;
            t.Health = 1;
            t.born = Time.time;
            // Disco: cilindri sottili concentrici, ruotati per guardare lungo +Z.
            var e = new Vector3(90, 0, 0);
            Part(go.transform, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.56f, 0.01f, 0.56f), Color.white, e);
            Part(go.transform, PrimitiveType.Cylinder, new Vector3(0, 0, -0.006f), new Vector3(0.40f, 0.01f, 0.40f), new Color(0.85f, 0.1f, 0.1f), e);
            Part(go.transform, PrimitiveType.Cylinder, new Vector3(0, 0, -0.012f), new Vector3(0.26f, 0.01f, 0.26f), Color.white, e);
            Part(go.transform, PrimitiveType.Cylinder, new Vector3(0, 0, -0.018f), new Vector3(0.16f, 0.01f, 0.16f), new Color(0.85f, 0.1f, 0.1f), e);
            Part(go.transform, PrimitiveType.Cube, new Vector3(0, -0.5f, 0.02f), new Vector3(0.03f, 0.75f, 0.03f), new Color(0.35f, 0.25f, 0.15f));
            go.transform.localScale = Vector3.zero;
            return t;
        }

        void Update()
        {
            pop = Mathf.MoveTowards(pop, Dead ? 0 : 1, Time.deltaTime * 6f);
            transform.localScale = Vector3.one * pop;

            var me = PlayerNet.Local;
            Vector3 face = me ? me.SharedPos.Value - SharedPos : Vector3.back;
            face.y = 0;
            // Il disco guarda verso il giocatore: il suo -Z (faccia colorata) è rivolto a lui.
            var rot = face.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(-face.normalized, Vector3.up) : Quaternion.identity;
            SyncWorldTransform(rot);

            if (Dead && pop <= 0) Destroy(gameObject);
            else if (!Dead && Time.time - born > Lifetime) Expire();
        }

        void Expire()
        {
            SoloGame.Instance?.OnTargetExpired(this);
            Lifetime = float.MaxValue;
            ApplyDamage(999, false); // sparisce senza punti
        }

        protected override void OnKilled(bool crit) { }
    }
}
