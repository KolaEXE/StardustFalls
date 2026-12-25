using StardustFalls.Items;
using UnityEngine;

namespace StardustFalls.EditorTools
{
    /// <summary>La page des objets.</summary>
    internal sealed class ItemsTab : ContentTab<ItemData, ItemDatabase>
    {
        public ItemsTab() : base("items") { }

        public override string Title => "Objets";

        protected override string KeyOf(ItemData asset) => asset.Key;
        protected override void SetKey(ItemData asset, string key) => asset.key = key;
        protected override void Initialize(ItemData asset, string displayName) => asset.displayName = displayName;

        protected override void Describe(ItemData asset, out Texture icon, out Color color, out string info)
        {
            icon = asset.Icon;
            color = asset.PlaceholderColor;
            info = $"{asset.displayName} · pile {asset.maxStack}"
                   + (asset.block != null ? $" · pose {asset.block.name}" : string.Empty);
        }
    }
}
