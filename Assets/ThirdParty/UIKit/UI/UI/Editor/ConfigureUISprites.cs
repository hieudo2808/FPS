#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OutbreakProtocol.UIAssets.Editor
{
    // Opt-in. This utility only configures PNGs under this asset pack's Sprites directory.
    internal static class ConfigureUISprites
    {
        private const string Root = "Assets/OutbreakProtocol/UI/Sprites";

        [MenuItem("Tools/Outbreak Protocol/Configure UI Sprites")]
        private static void Configure()
        {
            if (!AssetDatabase.IsValidFolder(Root))
            {
                Debug.LogWarning("Outbreak Protocol UI: place Sprites at " + Root);
                return;
            }
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)) continue;
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 2048;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.sRGBTexture = true;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                string name = Path.GetFileNameWithoutExtension(path);
                importer.spriteBorder = name == "Panel_Outline"
                    ? new Vector4(4, 4, 4, 4)
                    : (name == "Keycap_Outline" || name == "Keycap_Filled")
                        ? new Vector4(20, 20, 20, 20) : Vector4.zero;
                importer.SaveAndReimport();
                ++count;
            }
            Debug.Log("Outbreak Protocol UI: configured " + count + " PNG sprites.");
        }
    }
}
#endif
