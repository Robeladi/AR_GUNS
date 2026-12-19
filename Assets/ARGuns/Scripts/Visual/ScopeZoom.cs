using UnityEngine;
using UnityEngine.UI;

namespace ARGuns
{
    /// <summary>
    /// Zoom digitale quando si mira (1,2x, red dot 1,5x, ACOG 2,5x). La fotocamera AR non ha zoom ottico,
    /// quindi la scena (immagine della fotocamera + oggetti AR) viene disegnata su una texture e se ne
    /// mostra solo il centro ingrandito. L'ingrandimento segue la velocità di mira dell'arma.
    /// </summary>
    public class ScopeZoom : MonoBehaviour
    {
        Canvas canvas;
        RawImage view;
        RenderTexture rt;
        Camera clearCam;
        Camera zoomedCam;

        void Start()
        {
            canvas = UiFactory.CreateCanvas("ScopeView", 5);
            var img = UiFactory.Rect(canvas.transform, "View", Vector2.zero, Vector2.one);
            view = img.gameObject.AddComponent<RawImage>();
            view.raycastTarget = false;
            canvas.enabled = false;

            // Quando la fotocamera principale disegna sulla texture, questa pulisce lo schermo.
            var go = new GameObject("ScopeClearCamera");
            clearCam = go.AddComponent<Camera>();
            clearCam.clearFlags = CameraClearFlags.SolidColor;
            clearCam.backgroundColor = Color.black;
            clearCam.cullingMask = 0;
            clearCam.depth = -100;
            clearCam.enabled = false;
        }

        void LateUpdate()
        {
            var wc = WeaponController.Instance;
            var me = PlayerNet.Local;
            float zoom = wc ? wc.CurrentZoom : 1f;
            bool want = wc && me && me.Alive.Value && zoom > 1.01f
                        && SharedSpace.Instance && SharedSpace.Instance.IsCalibrated;
            var cam = Camera.main;
            if (want && cam)
            {
                Enable(cam);
                float h = 0.5f / zoom;
                view.uvRect = new Rect(0.5f - h, 0.5f - h, 2 * h, 2 * h);
            }
            else Disable();
        }

        void Enable(Camera cam)
        {
            if (zoomedCam == cam && rt && rt.width == Screen.width && rt.height == Screen.height) return;
            Disable();
            rt = new RenderTexture(Screen.width, Screen.height, 24);
            rt.Create();
            cam.targetTexture = rt;
            zoomedCam = cam;
            view.texture = rt;
            canvas.enabled = true;
            clearCam.enabled = true;
        }

        void Disable()
        {
            if (zoomedCam) zoomedCam.targetTexture = null;
            zoomedCam = null;
            if (rt) { rt.Release(); Destroy(rt); rt = null; }
            if (canvas) canvas.enabled = false;
            if (clearCam) clearCam.enabled = false;
        }

        void OnDestroy() => Disable();
    }
}
