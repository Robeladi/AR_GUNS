using UnityEditor;
using UnityEditor.XR.ARSubsystems;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;

namespace ARGuns.Editor
{
    /// <summary>Crea la libreria di immagini AR con il marker di calibrazione (quadrato da 19 cm).</summary>
    public static class MarkerLibrary
    {
        public const string TexturePath = "Assets/ARGuns/Marker/ARGunsMarker.png";
        public const string LibraryPath = "Assets/ARGuns/Marker/ARGunsMarkerLibrary.asset";
        // 19 cm stampato a dimensione reale, circa 18 cm con "Adatta alla pagina": si dichiara il valore medio,
        // ARCore poi stima la dimensione vera da solo.
        public const float WidthMeters = 0.185f;

        public static XRReferenceImageLibrary GetOrCreate()
        {
            // Il marker deve restare nitido: niente compressione né ridimensionamento.
            if (AssetImporter.GetAtPath(TexturePath) is TextureImporter ti)
            {
                bool dirty = ti.textureCompression != TextureImporterCompression.Uncompressed || ti.npotScale != TextureImporterNPOTScale.None || ti.mipmapEnabled;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = false;
                ti.maxTextureSize = 2048;
                if (dirty) ti.SaveAndReimport();
            }

            var lib = AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(LibraryPath);
            if (!lib)
            {
                lib = ScriptableObject.CreateInstance<XRReferenceImageLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            if (lib.count == 0) lib.Add();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            lib.SetTexture(0, tex, true);
            lib.SetName(0, "ARGunsMarker");
            lib.SetSpecifySize(0, true);
            lib.SetSize(0, new Vector2(WidthMeters, WidthMeters));
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            return lib;
        }
    }
}
