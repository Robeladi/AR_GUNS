using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARGuns
{
    /// <summary>
    /// Allinea il mondo AR di ogni telefono a uno "spazio condiviso" comune usando un marker stampato
    /// (ARGuns_marker_A4.pdf, quadrato da 19 cm). Ogni giocatore inquadra lo stesso foglio nella lobby,
    /// prima di connettersi: il centro del marker diventa l'origine e il suo lato superiore il "nord".
    /// Durante la partita, se il marker torna inquadrato, l'allineamento viene raffinato in automatico
    /// (corregge la deriva dell'AR).
    /// </summary>
    public class SharedSpace : MonoBehaviour
    {
        public static SharedSpace Instance { get; private set; }

        [SerializeField] ARTrackedImageManager imageManager;
        [SerializeField] ARPlaneManager planeManager;

        // ~mezzo secondo con posa E dimensione stimata stabili. ARCore stima da solo la dimensione reale del
        // foglio stampato (quella dichiarata serve solo a partire prima), quindi va bene anche con
        // "Adatta alla pagina": si aspetta che la stima smetta di cambiare prima di fissare l'origine.
        const int StableFramesNeeded = 30;
        const float SizeStableRatio = 0.004f;   // variazione massima della stima tra due fotogrammi
        const float RefineLerp = 0.05f;         // quanto velocemente si corregge la deriva
        const float DefaultEyeHeight = 1.45f;

        public bool IsCalibrated { get; private set; }
        /// <summary>Calibrato con il marker (necessario per il multiplayer).</summary>
        public bool IsMarkerCalibrated { get; private set; }
        public bool MarkerVisible { get; private set; }
        /// <summary>0..1 mentre il marker viene acquisito.</summary>
        public float Progress => IsMarkerCalibrated ? 1f : stableFrames / (float)StableFramesNeeded;
        /// <summary>Quota del pavimento nello spazio condiviso (il marker è a y = 0).</summary>
        public float FloorY { get; private set; } = -1f;
        /// <summary>Lato del marker stimato da ARCore, in centimetri (0 se non ancora visto).</summary>
        public float MarkerSizeCm { get; private set; }

        Matrix4x4 sharedToWorld = Matrix4x4.identity;
        Matrix4x4 worldToShared = Matrix4x4.identity;
        Vector3 originPos;
        Quaternion originRot = Quaternion.identity;
        int stableFrames;
        Vector3 lastMarkerPos;
        float lastMarkerSize;

        void Awake()
        {
            Instance = this;
            if (!imageManager) imageManager = FindAnyObjectByType<ARTrackedImageManager>();
            if (!planeManager) planeManager = FindAnyObjectByType<ARPlaneManager>();
        }

        void Update()
        {
            MarkerVisible = false;
            if (imageManager)
            {
                foreach (var img in imageManager.trackables)
                {
                    if (img.trackingState != TrackingState.Tracking) continue;
                    MarkerVisible = true;
                    OnMarker(img.transform.position, img.transform.rotation, img.size.x);
                    break;
                }
            }
            if (!MarkerVisible) stableFrames = 0;
            if (IsCalibrated) UpdateFloor();
        }

        void OnMarker(Vector3 pos, Quaternion rot, float size)
        {
            Quaternion yaw = MarkerYaw(rot);
            if (size > 0.01f) MarkerSizeCm = size * 100f;
            if (!IsMarkerCalibrated)
            {
                // Aspetta che posa e dimensione stimata siano stabili prima di fissare l'origine.
                bool posStable = (pos - lastMarkerPos).sqrMagnitude < 0.0004f;
                bool sizeStable = size > 0.01f && lastMarkerSize > 0.01f
                                  && Mathf.Abs(size - lastMarkerSize) / lastMarkerSize < SizeStableRatio;
                stableFrames = posStable && sizeStable ? stableFrames + 1 : 0;
                lastMarkerPos = pos;
                lastMarkerSize = size;
                if (stableFrames >= StableFramesNeeded && !InSoloSession())
                {
                    SetOrigin(pos, yaw);
                    IsMarkerCalibrated = true;
                }
            }
            else if (!InSoloSession())
            {
                SetOrigin(Vector3.Lerp(originPos, pos, RefineLerp), Quaternion.Slerp(originRot, yaw, RefineLerp));
            }
        }

        /// <summary>
        /// Direzione orizzontale del marker. ARFoundation: +Y dell'immagine è la normale,
        /// +Z punta verso il lato superiore dell'immagine.
        /// </summary>
        static Quaternion MarkerYaw(Quaternion rot)
        {
            Vector3 normal = rot * Vector3.up;
            Vector3 dir = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.7f
                ? rot * Vector3.forward        // marker steso (pavimento o tavolo)
                : -normal;                     // marker appeso al muro
            dir.y = 0;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            return Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        void SetOrigin(Vector3 worldPos, Quaternion worldRot)
        {
            originPos = worldPos;
            originRot = worldRot;
            sharedToWorld = Matrix4x4.TRS(worldPos, worldRot, Vector3.one);
            worldToShared = sharedToWorld.inverse;
            IsCalibrated = true;
        }

        /// <summary>Pavimento = piano orizzontale più basso sotto il telefono; altrimenti altezza tipica degli occhi.</summary>
        void UpdateFloor()
        {
            var cam = Camera.main;
            if (!cam) return;
            float camY = cam.transform.position.y;
            float best = float.MaxValue;
            if (planeManager)
            {
                foreach (var p in planeManager.trackables)
                {
                    if (p.alignment != PlaneAlignment.HorizontalUp) continue;
                    float y = p.transform.position.y;
                    if (y < camY - 0.6f && y < best) best = y;
                }
            }
            float floorWorld = best < float.MaxValue ? best : camY - DefaultEyeHeight;
            FloorY = floorWorld - originPos.y;
        }

        /// <summary>Singleplayer: l'origine è il punto dove si trova il telefono ora (nessun marker necessario).</summary>
        public void CalibrateHere()
        {
            var cam = Camera.main;
            if (!cam) return;
            Vector3 fwd = cam.transform.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            SetOrigin(cam.transform.position, Quaternion.LookRotation(fwd.normalized, Vector3.up));
            IsMarkerCalibrated = false;
            UpdateFloor();
        }

        // Durante l'allenamento non si sposta l'origine: bersagli e droni salterebbero.
        static bool InSoloSession() => NetworkBootstrap.Instance && NetworkBootstrap.Instance.Solo;

        public void ResetCalibration()
        {
            IsCalibrated = false;
            IsMarkerCalibrated = false;
            stableFrames = 0;
        }

        public Vector3 WorldToSharedPoint(Vector3 p) => worldToShared.MultiplyPoint3x4(p);
        public Vector3 WorldToSharedDir(Vector3 d) => worldToShared.MultiplyVector(d);
        public Quaternion WorldToSharedRot(Quaternion q) => Quaternion.Inverse(originRot) * q;
        public Vector3 SharedToWorldPoint(Vector3 p) => sharedToWorld.MultiplyPoint3x4(p);
        public Vector3 SharedToWorldDir(Vector3 d) => sharedToWorld.MultiplyVector(d);
        public Quaternion SharedToWorldRot(Quaternion q) => originRot * q;
    }
}
