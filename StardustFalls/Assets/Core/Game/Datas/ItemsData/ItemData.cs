using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>La définition d'un objet : un asset par type d'objet.</summary>
    [CreateAssetMenu(menuName = "Data/New Item")]
    public sealed class ItemData : ScriptableObject
    {
        [Min(1)] public ushort id = 1;          // unique, ne plus le changer (sauvegardes)
        public string displayName = "Item";
        public Texture2D icon;                  // vide = on utilise la texture du bloc
        [Min(1)] public int maxStack = 64;
        public BlockData block;                 // rempli si l'objet se pose comme un bloc
        public Color placeholderColor = Color.gray;

        public Texture2D Icon => icon != null ? icon : (block != null ? block.top : null);
        public Color PlaceholderColor => block != null ? block.placeholderColor : placeholderColor;
    }
}
