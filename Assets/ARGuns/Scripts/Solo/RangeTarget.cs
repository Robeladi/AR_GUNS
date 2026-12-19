using UnityEngine;

namespace ARGuns
{
    public enum RangeTargetKind { Normal, Small, Moving, Armored, Civilian }

    /// <summary>
    /// Sagoma del poligono: un disco che si gira verso il giocatore e sparisce dopo qualche secondo.
    /// Tipi: normale, piccola (vale di più), mobile (scorre di lato), corazzata (2 colpi), civile (da NON colpire).
    /// Ogni colpo conta 1, qualunque sia l'arma.
    /// </summary>
    public class RangeTarget : SoloTarget
    {
        public float Lifetime = 4f;
        public RangeTargetKind Kind;
        float born;
        float pop;
        Vector3 basePos, slideDir;
        float slideAmp, slideSpeed, slidePhase;
        GameObject armorPlate;

        public int Points(bool crit) => Kind switch
        {
            RangeTargetKind.Small => crit ? 200 : 120,
            RangeTargetKind.Moving => crit ? 150 : 80,
            RangeTargetKind.Armored => crit ? 150 : 100,
            RangeTargetKind.Civilian => -150,
            _ => crit ? 100 : 50,
        };

        public override bool ShowIndicator => Kind != RangeTargetKind.Civilian;

        public static RangeTarget Spawn(Vector3 sharedPos, RangeTargetKind kind = RangeTargetKind.Normal, float scale = 1f)
        {
            var go = new GameObject("RangeTarget_" + kind);
            var t = go.AddComponent<RangeTarget>();
            t.Kind = kind;
            t.SharedPos = t.basePos = sharedPos;
            float k = (kind == RangeTargetKind.Small ? 0.6f : 1f) * scale;
            t.Radius = 0.28f * k;
            t.CritRadius = 0.08f * k;
            t.Health = kind == RangeTargetKind.Armored ? 2 : 1;
            t.born = Time.time;

            var e = new Vector3(90, 0, 0);
            var root = new GameObject("Model").transform;
            root.SetParent(go.transform, false);
            root.localScale = Vector3.one * k;
            if (kind == RangeTargetKind.Civilian)
            {
                // Disco azzurro con sagoma bianca di una persona: non sparare.
                Part(root, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.56f, 0.01f, 0.56f), new Color(0.2f, 0.55f, 0.95f), e);
                Part(root, PrimitiveType.Sphere, new Vector3(0, 0.12f, -0.01f), new Vector3(0.11f, 0.11f, 0.01f), Color.white);
                Part(root, PrimitiveType.Sphere, new Vector3(0, -0.07f, -0.01f), new Vector3(0.22f, 0.22f, 0.01f), Color.white);
            }
            else
            {
                Color red = kind == RangeTargetKind.Moving ? new Color(0.95f, 0.55f, 0.05f) : new Color(0.85f, 0.1f, 0.1f);
                Part(root, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.56f, 0.01f, 0.56f), Color.white, e);
                Part(root, PrimitiveType.Cylinder, new Vector3(0, 0, -0.006f), new Vector3(0.40f, 0.01f, 0.40f), red, e);
                Part(root, PrimitiveType.Cylinder, new Vector3(0, 0, -0.012f), new Vector3(0.26f, 0.01f, 0.26f), Color.white, e);
                Part(root, PrimitiveType.Cylinder, new Vector3(0, 0, -0.018f), new Vector3(0.16f, 0.01f, 0.16f), red, e);
                if (kind == RangeTargetKind.Armored) // anello di metallo davanti: salta via al primo colpo
                    t.armorPlate = Part(root, PrimitiveType.Cylinder, new Vector3(0, 0, -0.03f), new Vector3(0.6f, 0.015f, 0.6f), new Color(0.45f, 0.48f, 0.52f), e);
            }
            if (kind != RangeTargetKind.Moving)
                Part(root, PrimitiveType.Cube, new Vector3(0, -0.5f, 0.02f), new Vector3(0.03f, 0.75f, 0.03f), new Color(0.35f, 0.25f, 0.15f));

            if (kind == RangeTargetKind.Moving)
            {
                t.slideAmp = Random.Range(0.8f, 1.5f);
                t.slideSpeed = Random.Range(1.2f, 2f);
                t.slidePhase = Random.value * 6f;
            }
            go.transform.localScale = Vector3.zero;
            return t;
        }

        protected override int AdjustDamage(int amount) => 1;

        protected override void OnHit(int amount, bool crit)
        {
            if (armorPlate && Health > 0)
            {
                Destroy(armorPlate);
                armorPlate = null;
                AudioFx.Play(SoundBank.Casing, 0.8f);
            }
        }

        void Update()
        {
            pop = Mathf.MoveTowards(pop, Dead ? 0 : 1, Time.deltaTime * 6f);
            transform.localScale = Vector3.one * pop;

            var me = PlayerNet.Local;
            Vector3 face = me ? me.SharedPos.Value - basePos : Vector3.back;
            face.y = 0;
            if (Kind == RangeTargetKind.Moving && !Dead)
            {
                if (slideDir == Vector3.zero && face.sqrMagnitude > 1e-4f) slideDir = Vector3.Cross(Vector3.up, face.normalized);
                SharedPos = basePos + slideDir * Mathf.Sin((Time.time - born) * slideSpeed + slidePhase) * slideAmp;
            }
            // Il disco guarda verso il giocatore: il suo -Z (faccia colorata) è rivolto a lui.
            var rot = face.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(-face.normalized, Vector3.up) : Quaternion.identity;
            SyncWorldTransform(rot);

            if (Dead && pop <= 0) Destroy(gameObject);
            else if (!Dead && Time.time - born > Lifetime) Expire();
        }

        public float Age => Time.time - born;

        void Expire()
        {
            SoloGame.Instance?.OnTargetExpired(this);
            Lifetime = float.MaxValue;
            ForceRemove();
        }

        protected override void OnKilled(bool crit) { }
    }
}
