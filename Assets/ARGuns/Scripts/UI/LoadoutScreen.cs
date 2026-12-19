using UnityEngine;
using UnityEngine.UI;

namespace ARGuns
{
    /// <summary>
    /// Schermata equipaggiamento: scegli l'arma principale fra 5 (pistola e 2 granate sempre incluse).
    /// A destra la scheda: modello 3D che ruota e barre di danno, cadenza, distanza e controllo.
    /// </summary>
    public class LoadoutScreen
    {
        const int PreviewLayer = 31;
        static readonly Vector3 StagePos = new(0f, -5000f, 0f); // lontano dalla scena AR

        readonly RectTransform panel;
        readonly Button[] buttons = new Button[Loadout.Primaries.Length];
        readonly Text nameText, roleText, noteText;
        readonly Image[] bars = new Image[4];
        readonly RawImage view;
        WeaponType shown = (WeaponType)255;

        Camera stageCam;
        Transform stage, model;
        RenderTexture rt;

        public bool IsOpen => panel.gameObject.activeSelf;

        public LoadoutScreen(Transform root)
        {
            panel = UiFactory.Panel(root, "Loadout", Vector2.zero, Vector2.one, new Color(0.03f, 0.04f, 0.05f, 0.94f)).rectTransform;
            panel.GetComponent<Image>().raycastTarget = true;
            UiFactory.Label(panel, "Title", "EQUIPAGGIAMENTO", 56, TextAnchor.MiddleCenter, new Vector2(0, 0.88f), new Vector2(1, 0.98f));

            // Colonna sinistra: armi principali
            UiFactory.Label(panel, "PrimTitle", "Arma principale", 32, TextAnchor.MiddleLeft, new Vector2(0.04f, 0.79f), new Vector2(0.3f, 0.86f));
            for (int i = 0; i < Loadout.Primaries.Length; i++)
            {
                var t = Loadout.Primaries[i];
                float y1 = 0.78f - i * 0.115f;
                buttons[i] = UiFactory.Button(panel, "P" + i, WeaponData.Get(t).Name, new Vector2(0.04f, y1 - 0.1f), new Vector2(0.3f, y1),
                    () => Loadout.Choose(t), fontSize: 32);
            }
            UiFactory.Label(panel, "Always", "Sempre inclusi: pistola, 1 granata esplosiva, 1 accecante", 26, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.08f), new Vector2(0.6f, 0.15f));

            // Centro: modello 3D
            UiFactory.Panel(panel, "ViewBg", new Vector2(0.33f, 0.2f), new Vector2(0.68f, 0.84f), new Color(1, 1, 1, 0.05f));
            var vgo = new GameObject("View", typeof(RectTransform), typeof(RawImage));
            vgo.transform.SetParent(panel, false);
            var vrt = (RectTransform)vgo.transform;
            vrt.anchorMin = new Vector2(0.33f, 0.2f);
            vrt.anchorMax = new Vector2(0.68f, 0.84f);
            vrt.offsetMin = vrt.offsetMax = Vector2.zero;
            view = vgo.GetComponent<RawImage>();
            view.raycastTarget = false;

            // Destra: scheda
            nameText = UiFactory.Label(panel, "Name", "", 44, TextAnchor.MiddleLeft, new Vector2(0.71f, 0.74f), new Vector2(0.97f, 0.84f));
            roleText = UiFactory.Label(panel, "Role", "", 26, TextAnchor.UpperLeft, new Vector2(0.71f, 0.64f), new Vector2(0.97f, 0.74f));
            string[] labels = { "Danno", "Cadenza", "Distanza", "Controllo" };
            for (int i = 0; i < 4; i++)
            {
                float y1 = 0.6f - i * 0.1f;
                UiFactory.Label(panel, "L" + i, labels[i], 28, TextAnchor.MiddleLeft, new Vector2(0.71f, y1 - 0.045f), new Vector2(0.97f, y1));
                var bg = UiFactory.Panel(panel, "B" + i, new Vector2(0.71f, y1 - 0.075f), new Vector2(0.97f, y1 - 0.05f), new Color(1, 1, 1, 0.15f));
                bars[i] = UiFactory.Panel(bg.transform, "Fill", Vector2.zero, new Vector2(0.5f, 1f), new Color(1f, 0.55f, 0.1f, 0.9f));
            }
            noteText = UiFactory.Label(panel, "Note", "", 28, TextAnchor.MiddleCenter, new Vector2(0.33f, 0.12f), new Vector2(0.68f, 0.19f));
            noteText.color = new Color(1f, 0.8f, 0.3f);

            UiFactory.Button(panel, "Done", "Fatto", new Vector2(0.78f, 0.06f), new Vector2(0.96f, 0.16f), Close, fontSize: 38);
            panel.gameObject.SetActive(false);
        }

        public void Open()
        {
            panel.SetAsLastSibling();
            panel.gameObject.SetActive(true);
            EnsureStage();
            stageCam.enabled = true;
            shown = (WeaponType)255;
        }

        public void Close()
        {
            panel.gameObject.SetActive(false);
            if (stageCam) stageCam.enabled = false;
        }

        /// <summary>Da chiamare ogni frame (dall'HUD).</summary>
        public void Update()
        {
            if (!IsOpen) return;
            var chosen = Loadout.Chosen;
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].GetComponent<Image>().color = Loadout.Primaries[i] == chosen ? new Color(1f, 0.55f, 0.1f, 0.85f) : new Color(0.1f, 0.1f, 0.1f, 0.75f);
            if (chosen != shown) ShowWeapon(chosen);
            if (model) model.Rotate(Vector3.up, 35f * Time.deltaTime, Space.World);

            var me = PlayerNet.Local;
            noteText.text = me && me.Alive.Value && Loadout.Pending ? "Vale dalla prossima vita" : "";
        }

        void ShowWeapon(WeaponType t)
        {
            shown = t;
            var w = WeaponData.Get(t);
            nameText.text = w.Name;
            roleText.text = w.Role + $"\nOttica: {(w.Sight == SightType.Acog ? "ACOG 2,5x" : w.Sight == SightType.RedDot ? "red dot 1,5x" : "mirino 1,2x")}";
            float dmg = w.Damage / 100f;
            float rate = w.Rpm / 900f;
            float range = Mathf.InverseLerp(0f, 18f, w.FalloffStart);
            float[] v = { dmg, rate, range, w.Control };
            for (int i = 0; i < 4; i++) bars[i].rectTransform.anchorMax = new Vector2(Mathf.Clamp(v[i], 0.05f, 1f), 1f);

            if (model) Object.Destroy(model.gameObject);
            var prefab = Resources.Load<GameObject>("Weapons/" + t);
            if (!prefab) return;
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(stage, false);
            var inst = Object.Instantiate(prefab, pivot);
            foreach (var tr in inst.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = PreviewLayer;
            // Centra e scala il modello perché entri nell'inquadratura.
            var rends = inst.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                var b = rends[0].bounds;
                foreach (var r in rends) b.Encapsulate(r.bounds);
                float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
                float k = size > 1e-4f ? 1f / size : 1f;
                inst.transform.localScale *= k;
                inst.transform.position -= (b.center - pivot.position) * k;
            }
            model = pivot;
            model.localRotation = Quaternion.Euler(0, -60f, 0);
        }

        void EnsureStage()
        {
            if (stageCam) return;
            stage = new GameObject("LoadoutStage").transform;
            stage.position = StagePos;

            rt = new RenderTexture(768, 768, 16) { name = "LoadoutPreview" };
            var camGo = new GameObject("LoadoutCam");
            camGo.transform.SetParent(stage, false);
            camGo.transform.localPosition = new Vector3(0f, 0.25f, -1.25f);
            camGo.transform.LookAt(stage.position);
            stageCam = camGo.AddComponent<Camera>();
            stageCam.cullingMask = 1 << PreviewLayer;
            stageCam.clearFlags = CameraClearFlags.SolidColor;
            stageCam.backgroundColor = new Color(0, 0, 0, 0);
            stageCam.fieldOfView = 40f;
            stageCam.nearClipPlane = 0.05f;
            stageCam.farClipPlane = 10f;
            stageCam.targetTexture = rt;
            stageCam.depth = -10;
            view.texture = rt;

            var lightGo = new GameObject("LoadoutLight");
            lightGo.transform.SetParent(stage, false);
            lightGo.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.cullingMask = 1 << PreviewLayer;
            var fillGo = new GameObject("LoadoutFill");
            fillGo.transform.SetParent(stage, false);
            fillGo.transform.rotation = Quaternion.Euler(-20f, 150f, 0f);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.5f;
            fill.cullingMask = 1 << PreviewLayer;

            // La fotocamera AR non deve vedere il palco (è comunque oltre il suo piano lontano).
            if (Camera.main) Camera.main.cullingMask &= ~(1 << PreviewLayer);
        }
    }
}
