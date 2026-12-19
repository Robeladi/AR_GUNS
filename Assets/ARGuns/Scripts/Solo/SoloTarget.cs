using System.Collections.Generic;
using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Bersaglio virtuale della modalità singleplayer (sagoma del poligono, drone).
    /// Vive nello spazio condiviso e viene colpito con un semplice test raggio-sfera dal server (il telefono stesso).
    /// </summary>
    public abstract class SoloTarget : MonoBehaviour
    {
        public static readonly List<SoloTarget> All = new();

        /// <summary>Posizione nello spazio condiviso.</summary>
        public Vector3 SharedPos;
        public float Radius = 0.25f;
        /// <summary>Punto debole (centro del bersaglio, occhio del drone): conta come colpo alla testa.</summary>
        public float CritRadius = 0.08f;
        public int Health = 1;
        public bool Dead { get; private set; }

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);

        protected virtual Vector3 CritOffset => Vector3.zero;

        /// <summary>Test raggio-sfera. Restituisce la distanza lungo il raggio.</summary>
        public bool Raycast(Vector3 origin, Vector3 dir, float range, out float dist, out bool crit)
        {
            dist = 0;
            crit = false;
            if (Dead) return false;
            Vector3 to = SharedPos - origin;
            float along = Vector3.Dot(to, dir);
            if (along < 0 || along > range) return false;
            float miss = (to - dir * along).magnitude;
            if (miss > Radius) return false;
            dist = along;
            Vector3 toCrit = SharedPos + CritOffset - origin;
            crit = (toCrit - dir * Vector3.Dot(toCrit, dir)).magnitude <= CritRadius;
            return true;
        }

        /// <returns>true se il colpo lo ha distrutto.</returns>
        public bool ApplyDamage(int amount, bool crit)
        {
            if (Dead) return false;
            Health -= AdjustDamage(amount);
            OnHit(amount, crit);
            if (Health > 0) return false;
            Dead = true;
            OnKilled(crit);
            return true;
        }

        /// <summary>Danno effettivo (es. le sagome contano i colpi, non i punti danno).</summary>
        protected virtual int AdjustDamage(int amount) => amount;

        /// <summary>Se false, l'indicatore di direzione non lo mostra (es. civili del poligono).</summary>
        public virtual bool ShowIndicator => true;
        /// <summary>Colore della freccia dell'indicatore di direzione.</summary>
        public virtual Color IndicatorColor => new Color(1f, 0.25f, 0.15f);

        /// <summary>Toglie il bersaglio senza punti né effetti (es. sagoma scaduta).</summary>
        protected void ForceRemove() { Dead = true; }

        public virtual void OnFlashed(float intensity) { }
        protected virtual void OnHit(int amount, bool crit) { }
        protected abstract void OnKilled(bool crit);

        /// <summary>Bersaglio colpito più vicino lungo il raggio.</summary>
        public static SoloTarget RaycastAll(Vector3 origin, Vector3 dir, float range, out float dist, out bool crit)
        {
            SoloTarget best = null;
            dist = float.MaxValue;
            crit = false;
            foreach (var t in All)
            {
                if (t.Raycast(origin, dir, range, out float d, out bool c) && d < dist)
                {
                    best = t;
                    dist = d;
                    crit = c;
                }
            }
            return best;
        }

        protected static GameObject Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.material.color = color;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        protected void SyncWorldTransform(Quaternion sharedRot)
        {
            var space = SharedSpace.Instance;
            if (!space || !space.IsCalibrated) return;
            transform.SetPositionAndRotation(space.SharedToWorldPoint(SharedPos), space.SharedToWorldRot(sharedRot));
        }
    }
}
