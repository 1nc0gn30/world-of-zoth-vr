using UnityEditor;
using UnityEngine;

public class ZothAssetImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Contains("Resources/Textures/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Default;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 16;
        ti.filterMode = FilterMode.Trilinear;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.maxTextureSize = 1024;
        bool isData = assetPath.EndsWith("_normal.png") || assetPath.EndsWith("_orm.png")
                   || assetPath.EndsWith("_normal.jpg") || assetPath.EndsWith("_orm.jpg");
        ti.sRGBTexture = !isData;
        ti.textureCompression = isData ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
    }
}
