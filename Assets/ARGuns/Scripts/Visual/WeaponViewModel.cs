using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Arma in prima persona agganciata alla fotocamera, senza mani. Usa i modelli low poly in
    /// Resources/Weapons (Ultimate Gun Pack di Quaternius, CC0); se mancano, ripiega sulle forme semplici.
    /// Anima rinculo, ricarica, cambio arma e lampo alla volata.
    /// </summary>
    public class WeaponViewModel : MonoBehaviour
    {
        // Forme semplici (segnaposto)
        static readonly Vector3 HipPos = new(0.11f, -0.11f, 0.28f);
        static readonly Vector3 AdsPos = new(0f, -0.065f, 0.24f);
        // Modelli veri: l'origine è sull'impugnatura e y = 0 è la linea di mira (centro dell'ottica o del carrello).
        static readonly Vector3 ModelHipPos = new(0.10f, -0.10f, 0.20f);
        static readonly Vector3 ModelAdsPos = new(0f, 0f, 0.15f);
        static readonly Vector3[] ModelMuzzles =
        {
            new(0f, -0.016f, 0.128f), // Pistol
            new(0f, -0.036f, 0.225f), // Smg
            new(0f, -0.016f, 0.418f), // Shotgun
            new(0f, -0.065f, 0.364f), // Assault
            new(0f, -0.051f, 0.420f), // Lmg
            new(0f, -0.045f, 0.408f), // Marksman
        };

        readonly Vector3[] hipPos = new Vector3[WeaponData.Count];
        readonly Vector3[] adsPos = new Vector3[WeaponData.Count];

        Transform root;
        readonly GameObject[] models = new GameObject[WeaponData.Count];
        readonly Transform[] muzzles = new Transform[WeaponData.Count];
        GameObject flash;
        Camera boundCam;

        float kick, switchAnim = 1f, flashUntil;
        Vector3 posVel;

        void Start()
        {
            var wc = WeaponController.Instance;
            wc.Fired += () =>
            {
                kick = 1f;
                flashUntil = Time.time + 0.05f;
            };
            wc.Switched += () => switchAnim = 0f;
        }

        void Bind(Camera cam)
        {
            boundCam = cam;
            if (root) Destroy(root.gameObject);
            root = new GameObject("ViewModel").transform;
            root.SetParent(cam.transform, false);
            root.localPosition = HipPos;

            var metal = new Color(0.16f, 0.17f, 0.19f);
            var dark = new Color(0.08f, 0.08f, 0.09f);
            var wood = new Color(0.36f, 0.22f, 0.12f);
            var olive = new Color(0.25f, 0.28f, 0.18f);

            var tan = new Color(0.45f, 0.38f, 0.26f);
            var redLens = new Color(0.9f, 0.15f, 0.1f);

            // Pistola
            var p = Model(WeaponType.Pistol, "Pistola");
            Box(p, new Vector3(0, 0, 0.04f), new Vector3(0.032f, 0.038f, 0.17f), metal);
            Box(p, new Vector3(0, -0.055f, -0.02f), new Vector3(0.028f, 0.09f, 0.038f), dark, -12f);
            Box(p, new Vector3(0, -0.028f, 0.02f), new Vector3(0.006f, 0.02f, 0.04f), dark);
            muzzles[(int)WeaponType.Pistol] = Point(p, new Vector3(0, 0.005f, 0.13f));

            // Mitraglietta: corta e compatta, caricatore dritto, calcio ripiegato.
            var m = Model(WeaponType.Smg, "SMG");
            Box(m, new Vector3(0, 0, 0.03f), new Vector3(0.038f, 0.055f, 0.22f), dark);
            Cyl(m, new Vector3(0, 0.008f, 0.18f), 0.013f, 0.08f, metal);
            Box(m, new Vector3(0, -0.08f, 0.06f), new Vector3(0.026f, 0.11f, 0.03f), metal);
            Box(m, new Vector3(0, -0.06f, -0.04f), new Vector3(0.026f, 0.075f, 0.033f), dark, -15f);
            Box(m, new Vector3(0, 0.0f, -0.12f), new Vector3(0.012f, 0.03f, 0.1f), metal);
            muzzles[(int)WeaponType.Smg] = Point(m, new Vector3(0, 0.008f, 0.23f));

            // Fucile a pompa: canna lunga e larga, astina sotto la canna, calcio in legno.
            var sg = Model(WeaponType.Shotgun, "Pompa");
            Box(sg, new Vector3(0, 0, 0.0f), new Vector3(0.042f, 0.055f, 0.2f), dark);
            Cyl(sg, new Vector3(0, 0.012f, 0.27f), 0.017f, 0.36f, metal);
            Cyl(sg, new Vector3(0, -0.018f, 0.24f), 0.022f, 0.13f, wood);
            Box(sg, new Vector3(0, -0.055f, -0.07f), new Vector3(0.028f, 0.08f, 0.035f), wood, -15f);
            Box(sg, new Vector3(0, -0.015f, -0.2f), new Vector3(0.036f, 0.07f, 0.17f), wood);
            muzzles[(int)WeaponType.Shotgun] = Point(sg, new Vector3(0, 0.012f, 0.45f));

            // Fucile d'assalto con red dot.
            var a = Model(WeaponType.Assault, "Assalto");
            Box(a, new Vector3(0, 0, 0.02f), new Vector3(0.04f, 0.06f, 0.30f), olive);
            Cyl(a, new Vector3(0, 0.01f, 0.27f), 0.014f, 0.22f, dark);
            Box(a, new Vector3(0, -0.075f, 0.06f), new Vector3(0.03f, 0.1f, 0.045f), dark, 15f);
            Box(a, new Vector3(0, -0.06f, -0.07f), new Vector3(0.028f, 0.08f, 0.035f), dark, -15f);
            Box(a, new Vector3(0, -0.01f, -0.2f), new Vector3(0.035f, 0.065f, 0.16f), olive);
            RedDotSight(a, new Vector3(0, 0.05f, 0.0f), dark, redLens);
            muzzles[(int)WeaponType.Assault] = Point(a, new Vector3(0, 0.01f, 0.38f));

            // Mitragliatrice leggera: corpo massiccio, scatola delle munizioni, bipiede, red dot.
            var l = Model(WeaponType.Lmg, "LMG");
            Box(l, new Vector3(0, 0, 0.02f), new Vector3(0.05f, 0.07f, 0.34f), tan);
            Cyl(l, new Vector3(0, 0.01f, 0.32f), 0.018f, 0.3f, dark);
            Box(l, new Vector3(0.0f, -0.085f, 0.05f), new Vector3(0.07f, 0.09f, 0.09f), olive);
            Box(l, new Vector3(0, -0.065f, -0.08f), new Vector3(0.03f, 0.08f, 0.035f), dark, -15f);
            Box(l, new Vector3(0, -0.01f, -0.22f), new Vector3(0.04f, 0.075f, 0.16f), tan);
            Box(l, new Vector3(-0.015f, -0.04f, 0.38f), new Vector3(0.006f, 0.07f, 0.006f), dark, 20f);
            Box(l, new Vector3(0.015f, -0.04f, 0.38f), new Vector3(0.006f, 0.07f, 0.006f), dark, 20f);
            RedDotSight(l, new Vector3(0, 0.06f, 0.0f), dark, redLens);
            muzzles[(int)WeaponType.Lmg] = Point(l, new Vector3(0, 0.01f, 0.48f));

            // Fucile di precisione con ottica ACOG.
            var s = Model(WeaponType.Marksman, "Precisione");
            Box(s, new Vector3(0, 0, 0.02f), new Vector3(0.04f, 0.05f, 0.36f), tan);
            Cyl(s, new Vector3(0, 0.008f, 0.36f), 0.012f, 0.34f, dark);
            Box(s, new Vector3(0, -0.07f, 0.06f), new Vector3(0.028f, 0.09f, 0.04f), dark, 10f);
            Box(s, new Vector3(0, -0.055f, -0.08f), new Vector3(0.028f, 0.08f, 0.035f), dark, -15f);
            Box(s, new Vector3(0, -0.015f, -0.24f), new Vector3(0.038f, 0.08f, 0.16f), tan);
            Box(s, new Vector3(0, 0.05f, 0.02f), new Vector3(0.036f, 0.03f, 0.13f), dark);
            Cyl(s, new Vector3(0, 0.06f, 0.1f), 0.019f, 0.04f, dark);
            muzzles[(int)WeaponType.Marksman] = Point(s, new Vector3(0, 0.008f, 0.54f));

            // Sostituisce le forme semplici con i modelli veri, se presenti.
            for (int i = 0; i < models.Length; i++)
            {
                hipPos[i] = HipPos;
                adsPos[i] = AdsPos;
                var prefab = Resources.Load<GameObject>("Weapons/" + (WeaponType)i);
                if (!prefab) continue;
                var t = models[i].transform;
                for (int c = t.childCount - 1; c >= 0; c--)
                    if (t.GetChild(c) != muzzles[i]) Destroy(t.GetChild(c).gameObject);
                var inst = Instantiate(prefab, t, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                muzzles[i].localPosition = ModelMuzzles[i];
                hipPos[i] = ModelHipPos;
                adsPos[i] = ModelAdsPos;
            }

            flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Strip(flash);
            flash.transform.localScale = Vector3.one * 0.05f;
            flash.GetComponent<Renderer>().material.color = new Color(1f, 0.8f, 0.3f);
            flash.SetActive(false);
        }

        Transform Model(WeaponType type, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            models[(int)type] = t.gameObject;
            return t;
        }

        static void RedDotSight(Transform parent, Vector3 pos, Color body, Color lens)
        {
            Box(parent, pos, new Vector3(0.03f, 0.012f, 0.05f), body);
            Box(parent, pos + new Vector3(0, 0.022f, 0.01f), new Vector3(0.03f, 0.032f, 0.006f), body);
            Box(parent, pos + new Vector3(0, 0.022f, 0.006f), new Vector3(0.022f, 0.022f, 0.002f), lens);
        }

        static Transform Point(Transform parent, Vector3 pos)
        {
            var t = new GameObject("Muzzle").transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        static void Box(Transform parent, Vector3 pos, Vector3 size, Color c, float pitch = 0)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Strip(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().material.color = c;
        }

        static void Cyl(Transform parent, Vector3 pos, float radius, float length, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Strip(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(90, 0, 0);
            go.transform.localScale = new Vector3(radius * 2, length * 0.5f, radius * 2);
            go.GetComponent<Renderer>().material.color = c;
        }

        static void Strip(GameObject go)
        {
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (!cam) return;
            if (cam != boundCam) Bind(cam);

            var wc = WeaponController.Instance;
            var me = PlayerNet.Local;
            var w = WeaponData.Get(wc.Current);
            // Con l'ACOG si guarda dentro l'ottica: l'arma sparisce e resta il reticolo.
            bool show = me && me.Alive.Value && SharedSpace.Instance && SharedSpace.Instance.IsCalibrated
                        && !(w.Sight == SightType.Acog && wc.AimAmount > 0.6f);
            root.gameObject.SetActive(show);
            if (!show) return;

            for (int i = 0; i < models.Length; i++) models[i].SetActive(i == (int)wc.Current);

            int cur = (int)wc.Current;
            Vector3 target = Vector3.Lerp(hipPos[cur], adsPos[cur], wc.AimAmount);
            root.localPosition = Vector3.SmoothDamp(root.localPosition, target, ref posVel, 0.04f);

            switchAnim = wc.DrawProgress; // la mitragliatrice si estrae più lentamente
            kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 8f);
            float reload = wc.Reloading ? Mathf.Sin(wc.ReloadProgress * Mathf.PI) : 0f;
            float recoilScale = w.Recoil / 20f;

            root.localPosition += new Vector3(0, -(1f - switchAnim) * 0.15f - reload * 0.04f, -kick * 0.03f * recoilScale);
            root.localRotation = Quaternion.Euler(-kick * 6f * recoilScale + reload * 35f, 0, reload * -20f);

            bool flashing = Time.time < flashUntil;
            flash.SetActive(flashing);
            if (flashing)
            {
                flash.transform.SetParent(muzzles[(int)wc.Current], false);
                flash.transform.localPosition = Vector3.zero;
                flash.transform.localScale = Vector3.one * Random.Range(0.035f, 0.06f);
            }
        }
    }
}
