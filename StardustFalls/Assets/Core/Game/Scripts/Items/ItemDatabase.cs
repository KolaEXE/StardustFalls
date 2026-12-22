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
        [SerializeField] private ItemData[] items;

        private readonly List<ItemData> ordered = new();
        private readonly Dictionary<ushort, ItemData> byId = new();
        private readonly Dictionary<string, ItemData> byKey = new();
        private Dictionary<ushort, ItemData> byBlock; // numéro de bloc -> objet, construit au premier besoin
        private bool initialized;

        public IReadOnlyList<ItemData> All => ordered;

        // Le registre est reconstruit à chaque chargement : rien n'est gardé d'une partie à l'autre.
        private void OnEnable() => Clear();
        private void OnValidate()
        {
            if (Application.isPlaying) return; // pendant le jeu, on garde les mods chargés
            Clear();
            CheckKeys();
        }

        // Dans l'éditeur : signale une clé invalide ou en double dès qu'on modifie la liste.
        private void CheckKeys()
        {
            if (items == null) return;
            var seen = new HashSet<string>();
            foreach (ItemData item in items)
            {
                if (item == null) continue;
                string key = item.Key;
                if (!ContentKey.IsValid(key)) Debug.LogError($"Clé d'objet invalide « {key} » ({item.name}).", item);
                else if (!seen.Add(key)) Debug.LogError($"Clé d'objet en double : {key} ({item.name}).", item);
            }
        }

        private void Clear()
        {
            ordered.Clear();
            byId.Clear();
            byKey.Clear();
            byBlock = null;
            initialized = false;
        }

        /// <summary>Enregistre les objets du jeu de base. Sans effet si déjà fait.</summary>
        public void Initialize()
        {
            if (initialized) return;
            initialized = true;

            if (items == null) return;
            foreach (ItemData item in items)
                if (item != null) Register(item);
        }

        /// <summary>
        /// Ajoute un objet et lui donne le numéro suivant (jeu de base d'abord, puis mods).
        /// Renvoie false, avec une erreur dans la console, si la clé est invalide ou déjà prise.
        /// Un objet et un bloc peuvent porter la même clé : ce sont deux registres séparés.
        /// </summary>
        public bool Register(ItemData item)
        {
            Initialize();

            string key = item.Key;
            if (!ContentKey.IsValid(key)) return Fail($"Clé d'objet invalide « {key} ».", item);
            if (byKey.ContainsKey(key)) return Fail($"Clé d'objet en double : {key}.", item);

            int next = ordered.Count + 1; // 0 = case vide
            if (next >= ushort.MaxValue) return Fail("Trop d'objets.", item);
            item.id = (ushort)next;

            byId.Add(item.id, item);
            byKey.Add(key, item);
            ordered.Add(item);
            byBlock = null; // à reconstruire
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

        /// <summary>L'objet qu'on obtient en cassant ce bloc. À utiliser en jeu, une fois les blocs enregistrés.</summary>
        public bool TryGetForBlock(ushort blockId, out ItemData item)
        {
            Initialize();
            if (byBlock == null)
            {
                byBlock = new Dictionary<ushort, ItemData>();
                foreach (ItemData candidate in ordered)
                    if (candidate.block != null && candidate.block.id != 0)
                        byBlock.TryAdd(candidate.block.id, candidate);
            }
            return byBlock.TryGetValue(blockId, out item);
        }

        /// <summary>Taille de pile maximale d'un objet. Un objet inconnu ne s'empile pas.</summary>
        public int MaxStack(ushort id) => TryGet(id, out ItemData item) ? item.maxStack : 1;
    }
}
