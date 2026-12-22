using System;
using StardustFalls.Content;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>La définition d'un objet : un asset par type d'objet.</summary>
    [CreateAssetMenu(menuName = "Data/New Item")]
    public sealed class ItemData : ScriptableObject
    {
        [Tooltip("Identifiant texte, par exemple stardust:dirt. Vide = « stardust: » + nom de l'asset. Peut être identique à celui d'un bloc.")]
        public string key;

        public string displayName = "Objet";
        public Texture2D icon;                  // vide = on utilise la texture du bloc
        [Min(1)] public int maxStack = 64;
        public BlockData block;                 // rempli si l'objet se pose comme un bloc
        public Color placeholderColor = Color.gray;

        /// <summary>
        /// Numéro de travail, attribué automatiquement par ItemDatabase au lancement.
        /// Jamais saisi, jamais enregistré : les sauvegardes utilisent la clé.
        /// </summary>
        [NonSerialized] public ushort id;

        public string Key => string.IsNullOrWhiteSpace(key) ? ContentKey.FromAssetName(name) : key;
        public Texture2D Icon => icon != null ? icon : (block != null ? block.top : null);
        public Color PlaceholderColor => block != null ? block.placeholderColor : placeholderColor;
    }
}
