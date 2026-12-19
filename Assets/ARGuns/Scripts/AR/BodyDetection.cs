using UnityEngine;

namespace ARGuns
{
    /// <summary>Zona colpita secondo il riconoscimento del corpo, inviata al server con ogni colpo.</summary>
    public enum BodyZone : byte
    {
        None = 0,          // nessuna persona sotto il mirino: il colpo va a vuoto
        Body = 1,
        Head = 2,
        Unavailable = 255, // rilevatore non attivo: il server usa solo le posizioni AR
    }

    public interface IBodyDetector
    {
        bool IsReady { get; }
        /// <summary>Cosa c'è sotto il mirino (centro dello schermo) secondo l'ultima analisi recente.</summary>
        BodyZone ZoneUnderCrosshair { get; }
        /// <summary>Cosa c'è in un punto dell'immagine (0..1, y verso il basso): serve per la dispersione dei colpi.</summary>
        BodyZone ZoneAt(Vector2 imagePoint);
    }

    public sealed class NullBodyDetector : IBodyDetector
    {
        public bool IsReady => false;
        public BodyZone ZoneUnderCrosshair => BodyZone.Unavailable;
        public BodyZone ZoneAt(Vector2 imagePoint) => BodyZone.Unavailable;
    }

    public static class BodyDetection
    {
        public static IBodyDetector Current = new NullBodyDetector();

        public static BodyZone Query()
        {
            var d = Current;
            return d != null && d.IsReady ? d.ZoneUnderCrosshair : BodyZone.Unavailable;
        }

        /// <summary>
        /// Zona colpita da un colpo deviato dalla dispersione (angoli in gradi rispetto al centro, x a destra, y in alto).
        /// L'angolo viene convertito in un punto dell'immagine usando il campo visivo della fotocamera (approssimato).
        /// </summary>
        public static BodyZone QueryDeviated(Vector2 deviationDeg, Camera cam)
        {
            var d = Current;
            if (d == null || !d.IsReady) return BodyZone.Unavailable;
            if (deviationDeg.sqrMagnitude < 0.0001f || !cam) return d.ZoneUnderCrosshair;
            float vHalf = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float hHalf = Mathf.Atan(Mathf.Tan(vHalf) * cam.aspect);
            float x = 0.5f + Mathf.Tan(deviationDeg.x * Mathf.Deg2Rad) / (2f * Mathf.Tan(hHalf));
            float y = 0.5f - Mathf.Tan(deviationDeg.y * Mathf.Deg2Rad) / (2f * Mathf.Tan(vHalf));
            return d.ZoneAt(new Vector2(x, y));
        }
    }
}
