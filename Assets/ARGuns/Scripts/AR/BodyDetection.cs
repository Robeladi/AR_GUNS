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
    }

    public sealed class NullBodyDetector : IBodyDetector
    {
        public bool IsReady => false;
        public BodyZone ZoneUnderCrosshair => BodyZone.Unavailable;
    }

    public static class BodyDetection
    {
        public static IBodyDetector Current = new NullBodyDetector();

        public static BodyZone Query()
        {
            var d = Current;
            return d != null && d.IsReady ? d.ZoneUnderCrosshair : BodyZone.Unavailable;
        }
    }
}
