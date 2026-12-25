using StardustFalls.Voxels;
using UnityEditor;
using UnityEngine;

namespace StardustFalls.EditorTools
{
    /// <summary>La page des blocs.</summary>
    internal sealed class BlocksTab : ContentTab<BlockData, BlockDatabase>
    {
        public BlocksTab() : base("blocks") { }

        public override string Title => "Blocs";

        protected override string KeyOf(BlockData asset) => asset.Key;
        protected override void SetKey(BlockData asset, string key) => asset.key = key;

        protected override void Describe(BlockData asset, out Texture icon, out Color color, out string info)
        {
            icon = asset.top;
            color = asset.placeholderColor;
            int textures = (asset.top != null ? 1 : 0) + (asset.side != null ? 1 : 0) + (asset.bottom != null ? 1 : 0);
            info = $"{textures}/3 textures";
        }

        protected override string FindUsages(BlockData asset)
        {
            var items = DatabaseUtil.ItemsUsing(asset);
            return items.Count == 0 ? null : "ce bloc est posé par les objets : " + string.Join(", ", items) + ".";
        }

        protected override void DrawExtra(BlockData asset)
        {
            EditorGUILayout.Space();
            var items = DatabaseUtil.ItemsUsing(asset);
            if (items.Count > 0)
                EditorGUILayout.HelpBox("Posé par l'objet : " + string.Join(", ", items), MessageType.None);
            else if (GUILayout.Button("Créer l'objet qui pose ce bloc"))
                DatabaseUtil.CreateItemFor(asset);
        }
    }
}
