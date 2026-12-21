using System.Collections.Generic;
using StardustFalls.Content;
using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>
    /// Le registre de tous les objets : ceux du jeu de base (assets) et ceux des mods.
    /// Retrouve un objet par son numéro de travail, par sa clé texte, ou d'après le bloc qu'il pose.
    /// </summary>
    [CreateAssetMenu(menuName = "DataBase/ItemDatabase")]
    public sealed class ItemDatabase : ScriptableObject
    {
        private const int FirstModId = 256; // le jeu de base utilise 1 à 255

        [SerializeField] private ItemData[] items;

        private readonly List<ItemData> ordered = new();
        private readonly Dictionary<ushort, ItemData> byId = new();
        private readonly Dictionary<string, ItemData> byKey = new();
        private readonly Dictionary<ushort, ItemData> byBlock = new(); // numéro de bloc -> objet
        private bool initialized;

        public IReadOnlyList<ItemData> All => ordered;

        // Le registre est reconstruit à chaque chargement : rien n'est gardé d'une partie à l'autre.
        private void OnEnable() => Clear();
        private void OnValidate() { if (!Application.isPlaying) Clear(); } // pendant le jeu, on garde les mods chargés

        private void Clear()
        {
            ordered.Clear();
            byId.Clear();
            byKey.Clear();
            byBlock.Clear();
            initialized = false;
        }

        /// <summary>Enregistre les objets du jeu de base. Sans effet si déjà fait.</summary>
        public void Initialize()
        {
            if (initialized) return;
            initialized = true;

            foreach (ItemData item in items)
            {
                if (item == null) continue;
                if (item.id == 0)
                {
                    Debug.LogError($"L'objet {item.name} doit avoir un numéro entre 1 et 255.", item);
                    continue;
                }
                Register(item, autoId: false);
            }
        }

        /// <summary>
        /// Ajoute un objet. autoId : lui attribue le premier numéro libre (objets de mods).
        /// Renvoie false, avec une erreur dans la console, si la clé ou le numéro est déjà pris.
        /// </summary>
        public bool Register(ItemData item, bool autoId)
        {
            Initialize();

            string key = item.Key;
            if (!ContentKey.IsValid(key)) return Fail($"Clé d'objet invalide « {key} ».", item);
            if (byKey.ContainsKey(key)) return Fail($"Clé d'objet en double : {key}.", item);

            if (autoId)
            {
                int free = FirstModId;
                while (byId.ContainsKey((ushort)free)) free++;
                if (free >= ushort.MaxValue) return Fail("Plus de numéro libre pour les objets.", item);
                item.id = (ushort)free;
            }
            else if (byId.ContainsKey(item.id))
                return Fail($"Numéro d'objet {item.id} en double : {key}.", item);

            byId.Add(item.id, item);
            byKey.Add(key, item);
            ordered.Add(item);
            if (item.block != null) byBlock.TryAdd(item.block.id, item);
            return true;
        }

        private static bool Fail(string message, Object context)
        {
            Debug.LogError(message, context);
            return false;
        }

        public bool TryGet(ushort id, out ItemData item)
        {
            Initialize();
            return byId.TryGetValue(id, out item);
        }

        public ushort IdOf(string key)
        {
            Initialize();
            return byKey.TryGetValue(key, out ItemData item) ? item.id : (ushort)0;
        }

        public string KeyOf(ushort id)
        {
            Initialize();
            return byId.TryGetValue(id, out ItemData item) ? item.Key : null;
        }

        /// <summary>L'objet qu'on obtient en cassant ce bloc.</summary>
        public bool TryGetForBlock(ushort blockId, out ItemData item)
        {
            Initialize();
            return byBlock.TryGetValue(blockId, out item);
        }

        /// <summary>Taille de pile maximale d'un objet. Un objet inconnu ne s'empile pas.</summary>
        public int MaxStack(ushort id) => TryGet(id, out ItemData item) ? item.maxStack : 1;
    }
}
