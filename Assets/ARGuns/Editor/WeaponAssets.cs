using System.IO;
using UnityEditor;
using UnityEngine;

namespace ARGuns.Editor
{
    /// <summary>
    /// Importa i modelli low poly delle armi (Ultimate Gun Pack di Quaternius, CC0, rielaborati in Tools/weapon_models)
    /// e crea i prefab in Resources/Weapons con materiali dai colori realistici.
    /// </summary>
    public class WeaponModelImporter : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(WeaponAssets.ModelsDir)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.importNormals = ModelImporterNormals.Calculate;
            mi.normalSmoothingAngle = 30f;         // spigoli netti: aspetto low poly
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialName = ModelImporterMaterialName.BasedOnMaterialName;
            mi.addCollider = false;
        }
    }

    public static class WeaponAssets
    {
        public const string ModelsDir = "Assets/ARGuns/Models/Weapons";
        const string MaterialsDir = "Assets/ARGuns/Models/Weapons/Materials";
        const string PrefabDir = "Assets/ARGuns/Resources/Weapons";

        public static readonly string[] Models =
            { "Pistol", "Smg", "Shotgun", "Assault", "Lmg", "Marksman", "GrenadeFrag", "GrenadeFlash" };

        // Nome materiale (dal file .mtl), colore sRGB, metallic, smoothness. I nomi più lunghi prima
        // (es. "DarkMetal" prima di "Metal") per il confronto per sottostringa.
        static readonly (string name, string hex, float metallic, float smoothness)[] Palette =
        {
            ("LightMetal", "4A4E53", 0.70f, 0.55f),
            ("DarkMetal", "2A2C2F", 0.55f, 0.45f),
            ("MainLight", "35383C", 0.30f, 0.40f),
            ("SightBody", "202124", 0.35f, 0.45f),
            ("SightLens", "5A1410", 0.20f, 0.95f),
            ("OliveDrab", "4B5320", 0.10f, 0.35f),
            ("FlashBody", "6B6E5A", 0.20f, 0.40f),
            ("MainDark", "1C1D1F", 0.15f, 0.35f),
            ("DarkWood", "4A2E1D", 0.00f, 0.28f),
            ("TanDark", "5E4F3C", 0.05f, 0.35f),
            ("Black2", "161718", 0.10f, 0.30f),
            ("Black", "1D1E20", 0.10f, 0.35f),
            ("Metal", "34373B", 0.65f, 0.50f),
            ("Green", "4A5233", 0.00f, 0.30f),
            ("Glass", "0E1520", 0.30f, 0.95f),
            ("Grey", "3A3C3F", 0.05f, 0.30f),
            ("Main", "2A2C2E", 0.25f, 0.40f),
            ("Wood", "6A4529", 0.00f, 0.30f),
            ("Tan", "7F6A4F", 0.05f, 0.35f),
        };

        [MenuItem("AR Guns/Aggiorna modelli delle armi")]
        public static void Build()
        {
            Directory.CreateDirectory(MaterialsDir);
            Directory.CreateDirectory(PrefabDir);
            AssetDatabase.Refresh();

            foreach (var name in Models)
            {
                string path = $"{ModelsDir}/{name}.obj";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!model)
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
                if (!model) { Debug.LogWarning("[AR Guns] Modello mancante: " + path); continue; }

                var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = name;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = MaterialFor(mats[i] ? mats[i].name : "");
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
                Object.DestroyImmediate(go);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[AR Guns] Prefab delle armi aggiornati in " + PrefabDir);
        }

        static Material MaterialFor(string importedName)
        {
            string key = "Black";
            float metallic = 0.1f, smooth = 0.35f;
            string hex = "1D1E20";
            foreach (var p in Palette)
            {
                if (importedName.IndexOf(p.name, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                key = p.name; hex = p.hex; metallic = p.metallic; smooth = p.smoothness;
                break;
            }
            string path = $"{MaterialsDir}/Gun_{key}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, path);
            }
            ColorUtility.TryParseHtmlString("#" + hex, out var color);
            mat.color = color;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Glossiness", smooth);
            if (key == "SightLens")
            {
                // Lente del mirino: leggero bagliore rosso.
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.35f, 0.04f, 0.02f));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
