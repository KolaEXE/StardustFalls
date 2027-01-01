using System;
using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>
    /// Une pile d'objets dans une case. itemId 0 = case vide.
    /// state : un état propre à la pile (couches d'eau d'un seau, plus tard l'usure d'un outil).
    /// Deux piles ne fusionnent que si leur état est identique.
    /// </summary>
    public struct ItemStack
    {
        public ushort itemId;
        public int count;
        public ushort state;

        public ItemStack(ushort itemId, int count, ushort state = 0)
        {
            this.itemId = itemId;
            this.count = count;
            this.state = state;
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
