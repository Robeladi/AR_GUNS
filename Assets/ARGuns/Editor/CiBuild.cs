using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ARGuns.Editor
{
    /// <summary>
    /// Punto d'ingresso per la compilazione automatica (GitHub Actions / GameCI):
    /// genera la scena, configura il progetto e crea l'APK Android.
    /// Uso: -executeMethod ARGuns.Editor.CiBuild.BuildAndroid [-customBuildPath percorso/ARGuns.apk]
    /// </summary>
    public static class CiBuild
    {
        const string LocalApkPath = "Build/Android/ARGuns.apk";

        [MenuItem("AR Guns/Compila APK Android", priority = 0)]
        public static void BuildAndroidFromMenu()
        {
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (BuildAndroidTo(LocalApkPath))
            {
                EditorUtility.RevealInFinder(Path.GetFullPath(LocalApkPath));
                EditorUtility.DisplayDialog("AR Guns", "APK pronto:\n" + Path.GetFullPath(LocalApkPath) + "\n\nCopialo sui due telefoni Android e installalo.", "OK");
            }
            else EditorUtility.DisplayDialog("AR Guns", "La compilazione non è riuscita. Guarda la Console (Window > General > Console) e mandami gli errori in rosso.", "OK");
        }

        /// <summary>Usato dalla compilazione automatica (riga di comando).</summary>
        public static void BuildAndroid()
        {
            bool ok = BuildAndroidTo(Arg("-customBuildPath") ?? LocalApkPath);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool BuildAndroidTo(string path)
        {
            try
            {
                ProjectSetup.ConfigureAll();
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                string scene = PrototypeSceneBuilder.Build();
                EditorUserBuildSettings.buildAppBundle = false;

                if (!path.EndsWith(".apk")) path = Path.Combine(path, "ARGuns.apk");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));

                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { scene },
                    locationPathName = path,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None,
                });
                Debug.Log($"[AR Guns] Risultato build: {report.summary.result}, {report.summary.totalErrors} errori, {report.summary.totalSize / (1024 * 1024)} MB -> {path}");
                return report.summary.result == BuildResult.Succeeded;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return false;
            }
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
