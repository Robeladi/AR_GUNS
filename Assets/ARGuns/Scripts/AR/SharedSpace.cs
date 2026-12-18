using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARGuns
{
    /// <summary>
    /// Allinea il mondo AR di ogni telefono a uno "spazio condiviso" comune.
    ///
    /// Calibrazione a due punti (consigliata): entrambi i giocatori puntano il mirino sullo
    /// stesso punto A a terra (es. un pezzo di nastro adesivo) e poi sul punto B (l'altra
    /// estremità del nastro, 1-2 m più in là). A diventa l'origine, A->B l'asse X, il pavimento y = 0.
    ///
    /// Calibrazione rapida (ripiego): i giocatori, uno dopo l'altro, si mettono nello stesso
    /// punto guardando nella stessa direzione e premono il pulsante.
    /// </summary>
    public class SharedSpace : MonoBehaviour
    {
        public static SharedSpace Instance { get; private set; }

        public enum CalibStep { None, WaitingA, WaitingB, Done }

        [SerializeField] ARRaycastManager raycastManager;
        [SerializeField] float quickCalibEyeHeight = 1.45f;

        public CalibStep Step { get; private set; } = CalibStep.None;
        public bool IsCalibrated => Step == CalibStep.Done;
        public string LastMessage { get; private set; } = "";

        Matrix4x4 sharedToWorld = Matrix4x4.identity;
        Matrix4x4 worldToShared = Matrix4x4.identity;
        Vector3 pointA;
        readonly List<ARRaycastHit> hits = new();

        void Awake()
        {
            Instance = this;
            if (!raycastManager) raycastManager = FindAnyObjectByType<ARRaycastManager>();
        }

        public void BeginTwoPointCalibration()
        {
            Step = CalibStep.WaitingA;
            LastMessage = "Punta il mirino sul punto A a terra e premi \"Conferma\"";
        }

        /// <summary>Chiamato dal pulsante Conferma durante la calibrazione a due punti.</summary>
        public void ConfirmPoint()
        {
            if (!TryFloorHit(out var p))
            {
                LastMessage = "Pavimento non ancora rilevato: muovi lentamente il telefono inquadrando il pavimento";
                return;
            }
            if (Step == CalibStep.WaitingA)
            {
                pointA = p;
                Step = CalibStep.WaitingB;
                LastMessage = "Ora punta il punto B (l'altra estremità del nastro) e premi \"Conferma\"";
            }
            else if (Step == CalibStep.WaitingB)
            {
                Vector3 ab = p - pointA;
                ab.y = 0;
                if (ab.magnitude < 0.5f)
                {
                    LastMessage = "I punti A e B devono distare almeno 50 cm";
                    return;
                }
                // Asse X condiviso = A->B; ruotiamo così che forward (Z) sia perpendicolare.
                Quaternion rot = Quaternion.LookRotation(Vector3.Cross(ab.normalized, Vector3.up), Vector3.up);
                SetOrigin(pointA, rot);
                LastMessage = "Calibrazione completata";
            }
        }

        public void QuickCalibrate()
        {
            var cam = Camera.main;
            if (!cam) return;
            Vector3 fwd = cam.transform.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            Vector3 floor = cam.transform.position - Vector3.up * quickCalibEyeHeight;
            if (TryFloorHitBelow(cam.transform.position, out var hitFloor)) floor.y = hitFloor.y;
            SetOrigin(floor, Quaternion.LookRotation(fwd.normalized, Vector3.up));
            LastMessage = "Calibrazione rapida completata";
        }

        public void ResetCalibration()
        {
            Step = CalibStep.None;
            LastMessage = "";
        }

        void SetOrigin(Vector3 worldPos, Quaternion worldRot)
        {
            sharedToWorld = Matrix4x4.TRS(worldPos, worldRot, Vector3.one);
            worldToShared = sharedToWorld.inverse;
            Step = CalibStep.Done;
        }

        bool TryFloorHit(out Vector3 point)
        {
            point = default;
            if (!raycastManager) return false;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            if (raycastManager.Raycast(center, hits, TrackableType.PlaneWithinPolygon))
            {
                point = hits[0].pose.position;
                return true;
            }
            return false;
        }

        bool TryFloorHitBelow(Vector3 from, out Vector3 point)
        {
            point = default;
            if (!raycastManager) return false;
            if (raycastManager.Raycast(new Ray(from, Vector3.down), hits, TrackableType.PlaneWithinPolygon))
            {
                point = hits[0].pose.position;
                return true;
            }
            return false;
        }

        public Vector3 WorldToSharedPoint(Vector3 p) => worldToShared.MultiplyPoint3x4(p);
        public Vector3 WorldToSharedDir(Vector3 d) => worldToShared.MultiplyVector(d);
        public Quaternion WorldToSharedRot(Quaternion q) => worldToShared.rotation * q;
        public Vector3 SharedToWorldPoint(Vector3 p) => sharedToWorld.MultiplyPoint3x4(p);
        public Vector3 SharedToWorldDir(Vector3 d) => sharedToWorld.MultiplyVector(d);
        public Quaternion SharedToWorldRot(Quaternion q) => sharedToWorld.rotation * q;
    }
}
