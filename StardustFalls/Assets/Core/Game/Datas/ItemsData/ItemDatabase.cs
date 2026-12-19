using System.Collections.Generic;
using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>La liste de tous les objets, avec des recherches rapides.</summary>
    [CreateAssetMenu(menuName = "DataBase/ItemDatabase")]
    public sealed class ItemDatabase : ScriptableObject
    {
        [SerializeField] private ItemData[] items;

        private Dictionary<ushort, ItemData> byId;
        private Dictionary<ushort, ItemData> byBlock;

        public IReadOnlyList<ItemData> All => items;

        // Les dictionnaires ne sont pas sauvegardés : on les reconstruit au besoin.
        private void OnEnable() => Reset();
        private void OnValidate() => Reset();

        private void Reset()
        {
            byId = null;
            byBlock = null;
        }

        public void Initialize()
        {
            if (byId != null) return;

            byId = new Dictionary<ushort, ItemData>();
            byBlock = new Dictionary<ushort, ItemData>();
            foreach (ItemData item in items)
            {
                if (item == null) continue;
                if (!byId.TryAdd(item.id, item))
                    Debug.LogError($"Identifiant d'objet {item.id} en double : {item.name}", item);
                if (item.block != null) byBlock.TryAdd(item.block.id, item);
            }
        }

        public bool TryGet(ushort id, out ItemData item)
        {
            Initialize();
            return byId.TryGetValue(id, out item);
        }

        /// <summary>L'objet qu'on obtient en cassant ce bloc.</summary>
        public bool TryGetForBlock(ushort blockId, out ItemData item)
        {
            Initialize();
            return byBlock.TryGetValue(blockId, out item);
        }

        public int MaxStack(ushort id) => TryGet(id, out ItemData item) ? item.maxStack : 1;
    }
}
