using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Simulazione deterministica della traiettoria: server e client la eseguono con gli stessi
    /// input e ottengono lo stesso punto di detonazione senza sincronizzare la granata.
    /// Il pavimento è il piano y = floorY dello spazio condiviso (quello di chi lancia).
    /// </summary>
    public static class GrenadeBallistics
    {
        public const float Dt = 1f / 60f;
        const float Gravity = 9.81f;
        const float Restitution = 0.35f;
        const float GroundFriction = 0.6f;
        const float Radius = 0.04f;

        public static Vector3 PositionAt(Vector3 p0, Vector3 v0, float floorY, float time)
        {
            Vector3 p = p0, v = v0;
            int steps = Mathf.CeilToInt(time / Dt);
            for (int i = 0; i < steps; i++) Step(ref p, ref v, floorY);
            return p;
        }

        public static void Step(ref Vector3 p, ref Vector3 v, float floorY)
        {
            v.y -= Gravity * Dt;
            p += v * Dt;
            if (p.y < floorY + Radius)
            {
                p.y = floorY + Radius;
                if (v.y < 0) v.y = -v.y * Restitution;
                v.x *= GroundFriction;
                v.z *= GroundFriction;
                if (v.y < 0.3f) v.y = 0;
            }
        }
    }
}
