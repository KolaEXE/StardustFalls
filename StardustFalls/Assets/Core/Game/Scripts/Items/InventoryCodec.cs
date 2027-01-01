using System.IO;
using System.Text;
using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>
    /// Transforme un inventaire (avec la pile tenue par la souris) en octets et inversement.
    /// Sert à la sauvegarde et au réseau : les objets y sont désignés par leur clé texte.
    /// </summary>
    public static class InventoryCodec
    {
        public static byte[] Write(Inventory inventory, ItemStack held, ItemDatabase database)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                inventory.Write(writer);
                writer.Write(held.IsEmpty ? string.Empty : database.KeyOf(held.itemId) ?? string.Empty);
                writer.Write(held.IsEmpty ? 0 : held.count);
                writer.Write(held.IsEmpty ? (ushort)0 : held.state);
            }
            return stream.ToArray();
        }

        /// <summary>Remplit l'inventaire et renvoie la pile tenue. Des données abîmées ne modifient rien.</summary>
        public static ItemStack Read(byte[] data, Inventory inventory, ItemDatabase database)
        {
            using var reader = new BinaryReader(new MemoryStream(data), Encoding.UTF8);
            inventory.Read(reader);

            ushort id = database.IdOf(reader.ReadString());
            int count = reader.ReadInt32();

            // Les anciennes données n'ont pas d'état : on le lit seulement s'il est là.
            bool hasState = reader.BaseStream.Position < reader.BaseStream.Length;
            ushort state = hasState ? reader.ReadUInt16() : (ushort)0;
            return id != 0 && count > 0 ? new ItemStack(id, Mathf.Min(count, database.MaxStack(id)), state) : default;
        }
    }
}
