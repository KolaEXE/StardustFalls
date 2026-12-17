using UnityEditor;
using UnityEngine;

namespace StardustFalls.EditorTools
{
    /// <summary>Règle automatiquement les images placées dans Art/Blocks.</summary>
    public sealed class BlockTextureImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Core/Game/Art/Textures/Blocks/")) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None; // garde 24 x 12 tel quel
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.isReadable = true;
        }
    }
}
