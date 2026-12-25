using UnityEditor;
using UnityEngine;

namespace Zoth
{
    // The agent atlases are 768x576 pixel art. Imported with Unity's defaults they
    // would be mip-mapped, bilinear-filtered and block-compressed, which smears a
    // 96 px cell into mush at VR distances. Point filter, no mips, no compression.
    public static class ZothAgentArtImport
    {
        const string Dir = "Assets/Resources/agents";

        [MenuItem("Zoth/Reimport Agent Atlases")]
        public static void Run()
        {
            int n = 0;
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Dir });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Point;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
                n++;
            }
            Debug.Log("[Zoth] agent atlases imported: " + n);
        }
    }
}
