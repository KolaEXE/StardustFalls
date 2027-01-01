using System;
using StardustFalls.Content;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>Ce que fait un objet quand on s'en sert. À compléter : outil, nourriture...</summary>
    public enum ItemUse : byte { None = 0, Liquid = 1 }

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

        [Header("Usage")]
        [Tooltip("Liquide : l'objet est un seau. Clic droit verse une couche, clic gauche en reprend une.")]
        public ItemUse use;
        [Tooltip("Seau : nombre de couches d'eau que l'objet peut contenir (8 = un bloc).")]
        [Min(0)] public int capacity;
        [Tooltip("État d'un objet neuf : un seau neuf est plein (égal à la capacité).")]
        [Min(0)] public int initialState;

        /// <summary>
        /// Numéro de travail, attribué automatiquement par ItemDatabase au lancement.
        /// Jamais saisi, jamais enregistré : les sauvegardes utilisent la clé.
        /// </summary>
        [NonSerialized] public ushort id;

        public string Key => string.IsNullOrWhiteSpace(key) ? ContentKey.FromAssetName(name) : key;
        /// <summary>L'état d'un objet neuf, ramené entre 0 et la capacité.</summary>
        public ushort InitialState => (ushort)Mathf.Clamp(initialState, 0, Mathf.Max(0, capacity));

        public Texture2D Icon => icon != null ? icon : (block != null ? block.top : null);
        public Color PlaceholderColor => block != null ? block.placeholderColor : placeholderColor;
    }
}
