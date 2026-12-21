using StardustFalls.Content;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>La définition d'un objet : un asset par type d'objet.</summary>
    [CreateAssetMenu(menuName = "Data/New Item")]
    public sealed class ItemData : ScriptableObject
    {
        [Tooltip("Identifiant texte, par exemple stardust:dirt. Vide = « stardust: » + nom de l'asset.")]
        public string key;

        [Tooltip("Numéro du jeu de base (1 à 255), unique. Les mods reçoivent le leur automatiquement.")]
        [Min(0)] public ushort id = 1;

        public string displayName = "Objet";
        public Texture2D icon;                  // vide = on utilise la texture du bloc
        [Min(1)] public int maxStack = 64;
        public BlockData block;                 // rempli si l'objet se pose comme un bloc
        public Color placeholderColor = Color.gray;

        public string Key => string.IsNullOrWhiteSpace(key) ? ContentKey.FromAssetName(name) : key;
        public Texture2D Icon => icon != null ? icon : (block != null ? block.top : null);
        public Color PlaceholderColor => block != null ? block.placeholderColor : placeholderColor;
    }
}
