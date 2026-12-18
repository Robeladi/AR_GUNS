using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Arma in prima persona, costruita con forme semplici e agganciata alla fotocamera.
    /// Anima rinculo, ricarica, cambio arma e lampo alla volata. Segnaposto finché non ci sono modelli 3D veri.
    /// </summary>
    public class WeaponViewModel : MonoBehaviour
    {
        static readonly Vector3 HipPos = new(0.11f, -0.11f, 0.28f);
        static readonly Vector3 AdsPos = new(0f, -0.065f, 0.24f);

        Transform root;
        readonly GameObject[] models = new GameObject[3];
        readonly Transform[] muzzles = new Transform[3];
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

            // Pistola
            var p = Model("Pistola");
            Box(p, new Vector3(0, 0, 0.04f), new Vector3(0.032f, 0.038f, 0.17f), metal);
            Box(p, new Vector3(0, -0.055f, -0.02f), new Vector3(0.028f, 0.09f, 0.038f), dark, -12f);
            Box(p, new Vector3(0, -0.028f, 0.02f), new Vector3(0.006f, 0.02f, 0.04f), dark);
            muzzles[0] = Point(p, new Vector3(0, 0.005f, 0.13f));
            models[0] = p.gameObject;

            // Fucile d'assalto
            var a = Model("Fucile");
            Box(a, new Vector3(0, 0, 0.02f), new Vector3(0.04f, 0.06f, 0.30f), olive);
            Cyl(a, new Vector3(0, 0.01f, 0.27f), 0.014f, 0.22f, dark);
            Box(a, new Vector3(0, -0.075f, 0.06f), new Vector3(0.03f, 0.1f, 0.045f), dark, 15f);
            Box(a, new Vector3(0, -0.06f, -0.07f), new Vector3(0.028f, 0.08f, 0.035f), dark, -15f);
            Box(a, new Vector3(0, -0.01f, -0.2f), new Vector3(0.035f, 0.065f, 0.16f), olive);
            Box(a, new Vector3(0, 0.04f, 0.02f), new Vector3(0.012f, 0.018f, 0.12f), dark);
            muzzles[1] = Point(a, new Vector3(0, 0.01f, 0.38f));
            models[1] = a.gameObject;

            // Cecchino
            var s = Model("Cecchino");
            Box(s, new Vector3(0, 0, 0.02f), new Vector3(0.04f, 0.05f, 0.36f), wood);
            Cyl(s, new Vector3(0, 0.008f, 0.38f), 0.011f, 0.38f, dark);
            Cyl(s, new Vector3(0, 0.058f, 0.04f), 0.022f, 0.2f, dark);
            Box(s, new Vector3(0, -0.06f, 0.08f), new Vector3(0.028f, 0.06f, 0.05f), dark);
            Box(s, new Vector3(0, -0.055f, -0.08f), new Vector3(0.028f, 0.08f, 0.035f), wood, -15f);
            Box(s, new Vector3(0, -0.015f, -0.24f), new Vector3(0.038f, 0.08f, 0.16f), wood);
            muzzles[2] = Point(s, new Vector3(0, 0.008f, 0.57f));
            models[2] = s.gameObject;

            flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Strip(flash);
            flash.transform.localScale = Vector3.one * 0.05f;
            flash.GetComponent<Renderer>().material.color = new Color(1f, 0.8f, 0.3f);
            flash.SetActive(false);
        }

        Transform Model(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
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
            bool show = me && me.Alive.Value && SharedSpace.Instance && SharedSpace.Instance.IsCalibrated && !(wc.Aiming && w.HasScope);
            root.gameObject.SetActive(show);
            if (!show) return;

            for (int i = 0; i < models.Length; i++) models[i].SetActive(i == (int)wc.Current);

            Vector3 target = wc.Aiming ? AdsPos : HipPos;
            root.localPosition = Vector3.SmoothDamp(root.localPosition, target, ref posVel, 0.08f);

            switchAnim = Mathf.MoveTowards(switchAnim, 1f, Time.deltaTime * 3f);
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
