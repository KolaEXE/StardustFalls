using System;
using System.IO;
using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>
    /// Une liste de cases : sert au joueur comme aux coffres.
    /// C# pur, sans lien avec la scène : facile à tester, à enregistrer et à envoyer sur le réseau.
    /// </summary>
    public sealed class Inventory
    {
        private const byte SaveVersion = 3;
        private const int MaxSize = 1024; // garde-fou contre des données corrompues

        private readonly ItemStack[] slots;
        private readonly ItemDatabase database;

        /// <summary>Déclenché après chaque modification.</summary>
        public event Action Changed;
        public int Size => slots.Length;

        public Inventory(int size, ItemDatabase database)
        {
            slots = new ItemStack[size];
            this.database = database;
        }

        public ItemStack Get(int slot) => slots[slot];

        public void Set(int slot, ItemStack stack)
        {
            slots[slot] = stack.IsEmpty ? default : stack;
            Changed?.Invoke();
        }

        /// <summary>Ajoute des objets. Renvoie ce qui n'a pas pu entrer (0 = tout est rentré).</summary>
        public int Add(ushort itemId, int count, ushort state = 0)
        {
            if (itemId == 0 || count <= 0) return Mathf.Max(count, 0);
            int max = database.MaxStack(itemId);
            int before = count;

            // D'abord on complète les piles existantes...
            for (int i = 0; i < slots.Length && count > 0; i++)
            {
                if (slots[i].itemId != itemId || slots[i].state != state || slots[i].count >= max) continue;
                int add = Mathf.Min(count, max - slots[i].count);
                slots[i].count += add;
                count -= add;
            }
            // ... puis on remplit les cases vides.
            for (int i = 0; i < slots.Length && count > 0; i++)
            {
                if (!slots[i].IsEmpty) continue;
                int add = Mathf.Min(count, max);
                slots[i] = new ItemStack(itemId, add, state);
                count -= add;
            }

            if (count != before) Changed?.Invoke();
            return count;
        }

        public int CountOf(ushort itemId)
        {
            int total = 0;
            foreach (ItemStack s in slots)
                if (s.itemId == itemId) total += s.count;
            return total;
        }

        /// <summary>Retire des objets, ou rien du tout s'il n'y en a pas assez.</summary>
        public bool Remove(ushort itemId, int count)
        {
            if (count <= 0 || CountOf(itemId) < count) return false;

            for (int i = 0; i < slots.Length && count > 0; i++)
            {
                if (slots[i].itemId != itemId) continue;
                int take = Mathf.Min(count, slots[i].count);
                slots[i] = Remaining(slots[i], take);
                count -= take;
            }
            Changed?.Invoke();
            return true;
        }

        public void RemoveAt(int slot, int count)
        {
            slots[slot] = Remaining(slots[slot], count);
            Changed?.Invoke();
        }

        /// <summary>
        /// Un clic sur une case, avec la pile tenue par la souris (held).
        /// Clic gauche : tout prendre, tout poser, fusionner ou échanger.
        /// Clic droit (secondary) : prendre la moitié, ou poser un seul objet.
        /// </summary>
        public void Click(int slot, ref ItemStack held, bool secondary)
        {
            ItemStack s = slots[slot];

            if (held.IsEmpty)
            {
                if (s.IsEmpty) return;
                int take = secondary ? (s.count + 1) / 2 : s.count;
                held = new ItemStack(s.itemId, take, s.state);
                Set(slot, Remaining(s, take));
            }
            else if (s.IsEmpty)
            {
                int put = secondary ? 1 : held.count;
                Set(slot, new ItemStack(held.itemId, put, held.state));
                held = Remaining(held, put);
            }
            else if (s.itemId == held.itemId && s.state == held.state)
            {
                int room = database.MaxStack(s.itemId) - s.count;
                int move = Mathf.Min(secondary ? 1 : held.count, room);
                if (move <= 0) return;
                Set(slot, new ItemStack(s.itemId, s.count + move, s.state));
                held = Remaining(held, move);
            }
            else if (!secondary)
            {
                Set(slot, held); // objets différents : on échange
                held = s;
            }
        }

        /// <summary>Envoie toute la pile d'une case vers un autre inventaire (Maj + clic).</summary>
        public void QuickMove(int slot, Inventory target)
        {
            ItemStack s = slots[slot];
            if (s.IsEmpty || target == null || target == this) return;

            int leftover = target.Add(s.itemId, s.count, s.state);
            Set(slot, leftover > 0 ? new ItemStack(s.itemId, leftover, s.state) : default);
        }

        private static ItemStack Remaining(ItemStack s, int removed) =>
            s.count - removed <= 0 ? default : new ItemStack(s.itemId, s.count - removed, s.state);

        // ------------------------------------------------------------ sauvegarde et réseau

        /// <summary>Écrit les cases avec la clé texte de chaque objet : les numéros de travail ne sont jamais enregistrés.</summary>
        public void Write(BinaryWriter writer)
        {
            writer.Write(SaveVersion);
            writer.Write(slots.Length);
            foreach (ItemStack s in slots)
            {
                writer.Write(s.IsEmpty ? string.Empty : database.KeyOf(s.itemId) ?? string.Empty);
                writer.Write(s.IsEmpty ? 0 : s.count);
                writer.Write(s.IsEmpty ? (ushort)0 : s.state);
            }
        }

        /// <summary>
        /// Lit des cases. Tout est lu avant d'être appliqué : des données abîmées ne modifient rien.
        /// Un objet inconnu (mod retiré) donne une case vide ; une quantité absurde est ramenée à la pile maximale.
        /// </summary>
        public void Read(BinaryReader reader)
        {
            int version = reader.ReadByte();
            if (version != 2 && version != SaveVersion) // la version 2 n'avait pas d'état
                throw new InvalidDataException($"Version {version} non gérée.");

            int size = reader.ReadInt32();
            if (size != slots.Length || size > MaxSize)
                throw new InvalidDataException($"{size} cases, attendu {slots.Length}.");

            var temp = new ItemStack[size];
            for (int i = 0; i < size; i++)
            {
                ushort id = database.IdOf(reader.ReadString());
                int count = reader.ReadInt32();
                ushort state = version >= 3 ? reader.ReadUInt16() : (ushort)0;
                if (id != 0 && count > 0) temp[i] = new ItemStack(id, Mathf.Min(count, database.MaxStack(id)), state);
            }

            Array.Copy(temp, slots, size);
            Changed?.Invoke();
        }
    }
}
