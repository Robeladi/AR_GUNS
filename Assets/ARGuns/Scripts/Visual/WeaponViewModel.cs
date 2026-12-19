using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Arma in prima persona agganciata alla fotocamera, senza mani. Usa i modelli low poly in
    /// Resources/Weapons (Ultimate Gun Pack di Quaternius, CC0); se mancano, ripiega sulle forme semplici.
    /// Animazioni procedurali: rinculo diverso per ogni arma, ricarica (caricatore nuovo che sale e
    /// "schiaffo"), pompa che carica un colpo alla volta e si arma dopo ogni sparo, cambio arma (la vecchia
    /// scende, la nuova sale), oscillazione camminando e ritardo nei movimenti, tremolio quando ti colpiscono.
    /// Effetti: fiammata con piccola luce alla volata, bossoli espulsi.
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

        // Posizione del pozzetto del caricatore (per il caricatore nuovo che sale) e sua dimensione, per arma.
        static readonly Vector3[] MagWell =
        {
            new(0f, -0.075f, 0.000f), new(0f, -0.090f, 0.090f), new(0f, -0.050f, 0.060f),
            new(0f, -0.130f, 0.080f), new(0f, -0.120f, 0.090f), new(0f, -0.100f, 0.050f),
        };
        static readonly Vector3[] MagSize =
        {
            new(0.018f, 0.050f, 0.028f), new(0.020f, 0.070f, 0.026f), new(0.012f, 0.012f, 0.040f),
            new(0.022f, 0.080f, 0.030f), new(0.024f, 0.090f, 0.036f), new(0.022f, 0.060f, 0.030f),
        };
        // Dove escono i bossoli (a destra, sopra l'impugnatura).
        static readonly Vector3[] EjectPort =
        {
            new(0.012f, -0.015f, 0.04f), new(0.015f, -0.025f, 0.06f), new(0.02f, -0.03f, 0.10f),
            new(0.015f, -0.06f, 0.06f), new(0.015f, -0.05f, 0.07f), new(0.015f, -0.04f, 0.05f),
        };

        /// <summary>Posizione della volata nel mondo, per far partire da lì la scia dei propri colpi.</summary>
        public static Vector3 MuzzleWorld { get; private set; }
        public static bool HasMuzzle { get; private set; }

        readonly Vector3[] hipPos = new Vector3[WeaponData.Count];
        readonly Vector3[] adsPos = new Vector3[WeaponData.Count];

        Transform root;
        readonly GameObject[] models = new GameObject[WeaponData.Count];
        readonly Transform[] muzzles = new Transform[WeaponData.Count];
        GameObject flash, magProxy;
        Light flashLight;
        Camera boundCam;
        Material fxMat, brassMat, shellMat;

        float kick, kickYaw, kickRoll, flashUntil, pumpStart = -9f, shellBump, shakeUntil, bobPhase;
        int shownWeapon, prevWeapon;
        int lastHealth = GameConfig.MaxHealth;
        Vector3 basePos, posVel;
        Vector2 sway;
        Quaternion lastCamRot = Quaternion.identity;

        void Start()
        {
            var wc = WeaponController.Instance;
            fxMat = new Material(Shader.Find("Sprites/Default"));
            shownWeapon = prevWeapon = (int)wc.Current;
            wc.Fired += () =>
            {
                var w = WeaponData.Get(wc.Current);
                kick = 1f;
                kickYaw = Random.Range(-1f, 1f);
                kickRoll = Random.Range(-1f, 1f);
                flashUntil = Time.time + (w.Pellets > 1 ? 0.07f : 0.045f);
                if (w.Pellets > 1) pumpStart = Time.time + 0.18f;   // il pompa si arma dopo lo sparo
                else Eject(wc.Current);                            // le altre espellono subito il bossolo
            };
            wc.ShellLoaded += () => shellBump = 1f;
            wc.Switched += () => { prevWeapon = shownWeapon; shownWeapon = (int)wc.Current; };
        }

        // ------------------------------------------------------------------ Bossoli

        void Eject(WeaponType t)
        {
            if (!root || !root.gameObject.activeInHierarchy) return;
            var model = models[(int)t].transform;
            bool shell = t == WeaponType.Shotgun;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Strip(go);
            if (!brassMat)
            {
                brassMat = new Material(go.GetComponent<Renderer>().sharedMaterial) { color = new Color(0.78f, 0.6f, 0.25f) };
                brassMat.SetFloat("_Metallic", 0.6f);
                shellMat = new Material(go.GetComponent<Renderer>().sharedMaterial) { color = new Color(0.65f, 0.1f, 0.08f) };
            }
            go.GetComponent<Renderer>().sharedMaterial = shell ? shellMat : brassMat;
            float len = t switch { WeaponType.Pistol => 0.019f, WeaponType.Smg => 0.019f, WeaponType.Shotgun => 0.06f, WeaponType.Marksman => 0.05f, _ => 0.045f };
            float rad = shell ? 0.0185f : t == WeaponType.Pistol || t == WeaponType.Smg ? 0.0095f : 0.0105f;
            go.transform.localScale = new Vector3(rad, len * 0.5f, rad);
            go.transform.position = model.TransformPoint(EjectPort[(int)t]);
            go.transform.rotation = model.rotation * Quaternion.Euler(0, 0, 90);
            var cam = boundCam.transform;
            Vector3 v = cam.right * Random.Range(1.2f, 1.8f) + cam.up * Random.Range(0.8f, 1.3f) - cam.forward * 0.3f;
            StartCoroutine(FlyCasing(go.transform, v, Random.onUnitSphere * 900f));
            AudioFx.CasingDrop(shell);
        }

        System.Collections.IEnumerator FlyCasing(Transform t, Vector3 v, Vector3 spin)
        {
            for (float life = 0; life < 0.7f && t; life += Time.deltaTime)
            {
                v += Physics.gravity * Time.deltaTime;
                t.position += v * Time.deltaTime;
                t.Rotate(spin * Time.deltaTime, Space.World);
                yield return null;
            }
            if (t) Destroy(t.gameObject);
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

            // Fiammata: nucleo allungato + luce puntiforme che illumina un attimo l'arma e l'ambiente vicino.
            flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Strip(flash);
            flash.transform.localScale = Vector3.one * 0.05f;
            var fr = flash.GetComponent<Renderer>();
            fr.sharedMaterial = fxMat ? fxMat : new Material(Shader.Find("Sprites/Default"));
            fr.material.color = new Color(1f, 0.75f, 0.35f, 0.85f);
            var lightGo = new GameObject("MuzzleLight");
            lightGo.transform.SetParent(flash.transform, false);
            flashLight = lightGo.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1f, 0.7f, 0.35f);
            flashLight.range = 1.5f;
            flashLight.intensity = 2.5f;
            flashLight.shadows = LightShadows.None;
            flash.SetActive(false);

            // Caricatore nuovo che sale durante la ricarica (o la cartuccia del pompa).
            magProxy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Strip(magProxy);
            magProxy.transform.SetParent(root, false);
            magProxy.SetActive(false);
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
            int cur = (int)wc.Current;

            // Tremolio quando ti colpiscono.
            int hp = me ? me.Health.Value : GameConfig.MaxHealth;
            if (hp < lastHealth) shakeUntil = Time.time + 0.25f;
            lastHealth = hp;

            // Con l'ACOG si guarda dentro l'ottica: l'arma sparisce e resta il reticolo.
            bool show = me && me.Alive.Value && SharedSpace.Instance && SharedSpace.Instance.IsCalibrated
                        && !(w.Sight == SightType.Acog && wc.AimAmount > 0.6f);
            root.gameObject.SetActive(show);
            HasMuzzle = show;
            if (!show) { lastCamRot = cam.transform.rotation; return; }

            // Cambio arma: prima metà la vecchia scende, seconda metà la nuova sale.
            float draw = wc.DrawProgress;
            int visible = draw < 0.5f && prevWeapon != cur ? prevWeapon : cur;
            float lower = visible != cur ? draw / 0.5f : draw < 1f && prevWeapon != cur ? 1f - (draw - 0.5f) / 0.5f : 0f;
            if (draw >= 1f) prevWeapon = cur;
            for (int i = 0; i < models.Length; i++) models[i].SetActive(i == visible);

            // Posizione base: fianco <-> mira.
            Vector3 target = Vector3.Lerp(hipPos[visible], adsPos[visible], wc.AimAmount);
            basePos = Vector3.SmoothDamp(basePos == Vector3.zero ? target : basePos, target, ref posVel, 0.04f);

            // Oscillazione camminando (ridotta mirando) e ritardo quando giri il telefono.
            float aimDamp = Mathf.Lerp(1f, 0.2f, wc.AimAmount);
            float speed = Mathf.Clamp(wc.MoveSpeed, 0f, 1.5f);
            bobPhase += Time.deltaTime * Mathf.Lerp(4f, 9f, speed / 1.5f);
            Vector3 bob = new Vector3(Mathf.Sin(bobPhase) * 0.008f, Mathf.Abs(Mathf.Cos(bobPhase)) * 0.006f, 0f) * speed * aimDamp;
            Quaternion delta = Quaternion.Inverse(lastCamRot) * cam.transform.rotation;
            lastCamRot = cam.transform.rotation;
            Vector3 e = delta.eulerAngles;
            Vector2 turn = new(Mathf.DeltaAngle(0, e.y), Mathf.DeltaAngle(0, e.x));
            sway = Vector2.SmoothDamp(sway, Vector2.ClampMagnitude(turn * 0.0025f, 0.02f), ref swayVel_, 0.08f);
            Vector3 swayOff = new Vector3(-sway.x, sway.y, 0f) * aimDamp;

            // Rinculo: dipende dall'arma (forte pompa e precisione, leggero SMG), con un po' di casualità.
            kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * (w.Pellets > 1 || w.Recoil > 25 ? 5f : 9f));
            float rs = w.Recoil / 20f;
            float k = kick * kick * (3f - 2f * kick);
            Vector3 recoilOff = new Vector3(0f, k * 0.004f * rs, -k * 0.03f * rs);
            Vector3 recoilRot = new Vector3(-k * 7f * rs, kickYaw * k * 2f * rs, kickRoll * k * 3f * rs);

            // Pompa: dopo lo sparo l'arma va indietro e torna (e il bossolo rosso esce a metà).
            float pump = 0f;
            float pt = Time.time - pumpStart;
            if (pt >= 0f && pt < 0.3f)
            {
                pump = Mathf.Sin(pt / 0.3f * Mathf.PI);
                if (pt + Time.deltaTime >= 0.15f && pt < 0.15f) Eject(WeaponType.Shotgun);
            }

            // Ricarica.
            Vector3 reloadOff = Vector3.zero, reloadRot = Vector3.zero;
            magProxy.SetActive(false);
            if (wc.Reloading && visible == cur)
            {
                float p = wc.ReloadProgress;
                if (wc.ShellByShell)
                {
                    // Pompa: arma inclinata, ogni cartuccia sale nel serbatoio con un piccolo colpo.
                    reloadOff = new Vector3(0f, -0.03f, 0f);
                    reloadRot = new Vector3(15f, 0f, -30f);
                    ShowMag(cur, Mathf.Lerp(-0.06f, 0f, p), new Color(0.65f, 0.1f, 0.08f));
                }
                else
                {
                    // Scende e ruota (0-25%), il caricatore nuovo sale (35-70%), "schiaffo" (70-80%), torna su (80-100%).
                    float tilt = p < 0.25f ? p / 0.25f : p > 0.8f ? 1f - (p - 0.8f) / 0.2f : 1f;
                    tilt = tilt * tilt * (3f - 2f * tilt);
                    reloadOff = new Vector3(0f, -0.045f * tilt, 0f);
                    reloadRot = new Vector3(20f * tilt, 0f, -25f * tilt);
                    if (p > 0.35f && p < 0.72f) ShowMag(cur, Mathf.Lerp(-0.15f, 0f, Mathf.SmoothStep(0, 1, (p - 0.35f) / 0.35f)), new Color(0.1f, 0.1f, 0.11f));
                    if (p > 0.7f && p < 0.8f) reloadOff.y += Mathf.Sin((p - 0.7f) / 0.1f * Mathf.PI) * 0.012f;
                }
            }
            shellBump = Mathf.MoveTowards(shellBump, 0f, Time.deltaTime * 8f);
            reloadOff.y += shellBump * 0.008f;

            Vector3 shake = Time.time < shakeUntil ? Random.insideUnitSphere * 0.006f : Vector3.zero;

            root.localPosition = basePos + bob + swayOff + recoilOff + reloadOff + shake
                                 + new Vector3(0f, -lower * 0.2f, -pump * 0.025f);
            root.localRotation = Quaternion.Euler(recoilRot + reloadRot + new Vector3(lower * 25f + pump * -4f, sway.x * 300f * aimDamp, 0f));

            // Fiammata e luce alla volata.
            bool flashing = Time.time < flashUntil && visible == cur;
            flash.SetActive(flashing);
            if (flashing)
            {
                flash.transform.SetParent(muzzles[cur], false);
                float big = w.Pellets > 1 ? 1.6f : w.Recoil > 25 ? 1.3f : 1f;
                flash.transform.localPosition = new Vector3(0, 0, 0.02f * big);
                flash.transform.localScale = new Vector3(0.035f, 0.035f, 0.08f) * big * Random.Range(0.8f, 1.2f);
                flash.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
                flashLight.intensity = 2.5f * big;
            }
            MuzzleWorld = muzzles[visible].position;
        }

        Vector2 swayVel_;

        void ShowMag(int weapon, float yOffset, Color c)
        {
            magProxy.SetActive(true);
            var t = magProxy.transform;
            t.SetParent(models[weapon].transform, false);
            t.localPosition = MagWell[weapon] + new Vector3(0f, yOffset, 0f);
            t.localRotation = Quaternion.identity;
            t.localScale = MagSize[weapon];
            magProxy.GetComponent<Renderer>().material.color = c;
        }
    }
}
