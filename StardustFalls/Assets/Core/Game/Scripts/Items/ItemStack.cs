using System;
using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>Une pile d'objets dans une case. itemId 0 = case vide.</summary>
    public struct ItemStack
    {
        public ushort itemId;
        public int count;

        public ItemStack(ushort itemId, int count)
        {
            this.itemId = itemId;
            this.count = count;
        }

        public bool IsEmpty => itemId == 0 || count <= 0;
    }

    /// <summary>Un objet et une quantité, à remplir dans l'Inspector.</summary>
    [Serializable]
    public struct ItemAmount
    {
        public ItemData item;
        [Min(1)] public int count;
    }
}
