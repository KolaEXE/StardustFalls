using System;
using StardustFalls.Content;
using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>La définition d'un bloc : un asset par type de bloc (terre, herbe, pierre...).</summary>
    [CreateAssetMenu(menuName = "Data/New Bloc")]
    public sealed class BlockData : ScriptableObject
    {
        [Tooltip("Identifiant texte, par exemple stardust:dirt. Vide = « stardust: » + nom de l'asset.")]
        public string key;

        public Texture2D top;                       // dessus, 24 x 24
        public Texture2D side;                      // côtés, 24 x 24 (une image 24 x 12 est répétée)
        public Texture2D bottom;                    // dessous, 24 x 24
        public Color placeholderColor = Color.gray; // couleur utilisée si une texture manque

        /// <summary>
        /// Numéro de travail, attribué automatiquement par BlockDatabase au lancement.
        /// Jamais saisi, jamais enregistré : les sauvegardes utilisent la clé.
        /// </summary>
        [NonSerialized] public ushort id;

        /// <summary>La clé effective : celle saisie, ou celle déduite du nom de l'asset.</summary>
        public string Key => string.IsNullOrWhiteSpace(key) ? ContentKey.FromAssetName(name) : key;
    }
}
