using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;

namespace ARGuns.Editor
{
    /// <summary>
    /// Configura il progetto per l'AR su telefono: input, XR (ARCore/ARKit) e impostazioni del player.
    /// Viene eseguito all'apertura del progetto e prima di ogni compilazione automatica.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        const string DoneKey = "ARGuns.ProjectSetup.v1";
        public const string AndroidId = "com.robeladi.arguns";

        static ProjectSetup()
        {
            if (Application.isBatchMode || SessionState.GetBool(DoneKey, false)) return;
            SessionState.SetBool(DoneKey, true);
            EditorApplication.delayCall += () =>
            {
                bool inputChanged = EnsureInputHandler();
                ConfigureAll();
                if (inputChanged)
                    EditorUtility.DisplayDialog("AR Guns", "Ho attivato il nuovo Input System. Riavvia Unity per applicare la modifica.", "OK");
            };
        }

        [MenuItem("AR Guns/Configura progetto")]
        public static void ConfigureAll()
        {
            EnsureInputHandler();
            ApplyPlayerSettings();
            TryConfigureXR(BuildTargetGroup.Android, "UnityEngine.XR.ARCore.ARCoreLoader");
            TryConfigureXR(BuildTargetGroup.iOS, "UnityEngine.XR.ARKit.ARKitLoader");
            AssetDatabase.SaveAssets();
        }

        /// <summary>Imposta "Active Input Handling" su Both. Restituisce true se è cambiato.</summary>
        public static bool EnsureInputHandler()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return false;
            var so = new SerializedObject(assets[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop == null || prop.intValue == 2) return false;
            prop.intValue = 2;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "Robeladi";
            PlayerSettings.productName = "AR Guns";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, AndroidId);

            // Android: ARCore richiede API 26+ (minimo di Unity 6.7), ARM64, IL2CPP e OpenGL ES 3.
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

            // iOS
            PlayerSettings.iOS.cameraUsageDescription = "La fotocamera serve per giocare in realtà aumentata.";
            PlayerSettings.iOS.targetOSVersionString = "15.0";
        }

        static void TryConfigureXR(BuildTargetGroup group, string loaderType)
        {
            try { ConfigureXR(group, loaderType); }
            catch (System.Exception e) { Debug.LogWarning($"[AR Guns] XR non configurato per {group}: {e.Message}"); }
        }

        static void ConfigureXR(BuildTargetGroup group, string loaderType)
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
            {
                Directory.CreateDirectory("Assets/XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
            if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);

            var settings = perTarget.SettingsForBuildTarget(group);
            settings.InitManagerOnStart = true;
            var manager = perTarget.ManagerSettingsForBuildTarget(group);
            if (!XRPackageMetadataStore.IsLoaderAssigned(loaderType, group))
                XRPackageMetadataStore.AssignLoader(manager, loaderType, group);
            EditorUtility.SetDirty(perTarget);
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(manager);
        }
    }
}
