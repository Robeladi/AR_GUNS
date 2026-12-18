#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace ARGuns.Editor
{
    /// <summary>iOS: chiede il permesso "Rete locale", necessario per connettersi all'altro telefono.</summary>
    public static class IosPostBuild
    {
        [PostProcessBuild]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("NSLocalNetworkUsageDescription", "Serve per giocare con un amico sulla stessa rete Wi‑Fi.");
            plist.WriteToFile(plistPath);
        }
    }
}
#endif
