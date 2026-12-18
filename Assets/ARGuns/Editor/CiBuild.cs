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
        public static void BuildAndroid()
        {
            try
            {
                ProjectSetup.ConfigureAll();
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                string scene = PrototypeSceneBuilder.Build();
                EditorUserBuildSettings.buildAppBundle = false;

                string path = Arg("-customBuildPath") ?? "Build/Android/ARGuns.apk";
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
                if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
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
