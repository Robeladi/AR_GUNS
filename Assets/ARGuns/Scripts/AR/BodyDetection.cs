using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Punto di aggancio per il riconoscimento del corpo (MediaPipe Pose / ML Kit).
    /// Il prototipo usa un rilevatore vuoto: il colpo si calcola solo con le posizioni AR.
    /// Quando un rilevatore reale dice che c'è una persona sotto il mirino, il server
    /// concede una tolleranza extra che assorbe gli errori di calibrazione (approccio ibrido).
    /// </summary>
    public interface IBodyDetector
    {
        bool IsPersonAtScreenPoint(Vector2 screenPoint);
    }

    public sealed class NullBodyDetector : IBodyDetector
    {
        public bool IsPersonAtScreenPoint(Vector2 screenPoint) => false;
    }

    public static class BodyDetection
    {
        public static IBodyDetector Current = new NullBodyDetector();
    }
}
