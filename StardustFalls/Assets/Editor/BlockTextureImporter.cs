using UnityEditor;
using UnityEngine;

namespace StardustFalls.EditorTools
{
    /// <summary>Règle automatiquement les images placées dans Art/Textures/Blocks.</summary>
    public sealed class BlockTextureImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/Core/Game/Art/Textures/Blocks/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None; // garde la taille exacte (24 x 12)
            importer.filterMode = FilterMode.Point;             // pixels nets
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.isReadable = true;                         // nécessaire pour copier les pixels
        }
    }
}
