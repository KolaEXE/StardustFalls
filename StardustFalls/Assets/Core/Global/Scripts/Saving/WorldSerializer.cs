using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Saving
{
    /// <summary>
    /// Transforme la parcelle en octets et inversement : pour le disque, et pour envoyer
    /// la parcelle à un joueur qui rejoint.
    /// Format (compressé en gzip) : en-tête, palette de blocs, puis les cellules.
    /// La palette contient les clés texte des blocs : un fichier reste lisible même si les
    /// numéros de travail changent (ajout ou retrait de mods).
    /// </summary>
    public static class WorldSerializer
    {
        private const int Magic = 0x57464453; // "SDFW"
        private const int CurrentVersion = 2; // la version 1 (numéros bruts) reste lisible
        private const int MaxPalette = 4096;  // garde-fou contre des données corrompues

        public static byte[] Serialize(VoxelWorld world, IBlockRegistry blocks)
        {
            Vector3Int size = world.SizeInCells;

            // La palette se remplit au fil des cellules : index 0 = air, puis chaque clé rencontrée.
            var palette = new List<string> { string.Empty };
            var indexOf = new Dictionary<ushort, ushort> { { BlockId.Air, 0 } };

            ushort PaletteIndex(ushort id)
            {
                if (indexOf.TryGetValue(id, out ushort index)) return index;

                string key = blocks.KeyOf(id);
                if (key == null) return indexOf[id] = 0; // bloc inconnu : enregistré comme de l'air

                index = (ushort)palette.Count;
                palette.Add(key);
                return indexOf[id] = index;
            }

            using var cells = new MemoryStream();
            using (var cellWriter = new BinaryWriter(cells, Encoding.UTF8, leaveOpen: true))
            {
                for (int y = 0; y < size.y; y++)
                for (int z = 0; z < size.z; z++)
                for (int x = 0; x < size.x; x++)
                {
                    Voxel v = world.Get(new Vector3Int(x, y, z));
                    cellWriter.Write(PaletteIndex(v.blockA));
                    cellWriter.Write(PaletteIndex(v.blockB));
                    cellWriter.Write((byte)v.shape);
                    cellWriter.Write(v.liquid);
                }
            }

            using var output = new MemoryStream();
            using (var gzip = new GZipStream(output, System.IO.Compression.CompressionLevel.Fastest, true))
            using (var writer = new BinaryWriter(gzip, Encoding.UTF8))
            {
                writer.Write(Magic);
                writer.Write(CurrentVersion);
                writer.Write(size.x); writer.Write(size.y); writer.Write(size.z);

                writer.Write((ushort)palette.Count);
                foreach (string key in palette) writer.Write(key);

                writer.Write(cells.GetBuffer(), 0, (int)cells.Length);
            }
            return output.ToArray();
        }

        /// <summary>
        /// Lit une parcelle. Tout est lu et vérifié avant d'être appliqué : un fichier abîmé ne modifie rien.
        /// Renvoie le nombre de types de blocs inconnus (ils deviennent de l'air).
        /// </summary>
        public static int Deserialize(byte[] data, VoxelWorld world, IBlockRegistry blocks)
        {
            using var gzip = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
            using var reader = new BinaryReader(gzip, Encoding.UTF8);

            if (reader.ReadInt32() != Magic) throw new InvalidDataException("Ce n'est pas une parcelle.");
            int version = reader.ReadInt32();
            if (version != 1 && version != CurrentVersion)
                throw new InvalidDataException($"Version {version} non gérée.");

            var size = new Vector3Int(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            if (size != world.SizeInCells)
                throw new InvalidDataException($"Taille {size}, attendue {world.SizeInCells}.");

            // Version 2 : la palette traduit chaque clé en numéro de travail.
            ushort[] map = null;
            int unknown = 0;
            if (version >= 2)
            {
                int count = reader.ReadUInt16();
                if (count == 0 || count > MaxPalette) throw new InvalidDataException("Palette invalide.");

                map = new ushort[count];
                for (int i = 0; i < count; i++)
                {
                    string key = reader.ReadString();
                    if (i == 0) continue; // l'air
                    map[i] = blocks.IdOf(key);
                    if (map[i] == BlockId.Air) unknown++;
                }
            }

            var voxels = new Voxel[size.x * size.y * size.z];
            for (int i = 0; i < voxels.Length; i++)
            {
                voxels[i] = new Voxel
                {
                    blockA = Resolve(reader.ReadUInt16(), map),
                    blockB = Resolve(reader.ReadUInt16(), map),
                    shape = (CellShape)reader.ReadByte(),
                    liquid = reader.ReadByte()
                };
                if (voxels[i].shape > CellShape.SplitZ) throw new InvalidDataException("Forme inconnue.");
            }
            if (reader.BaseStream.ReadByte() != -1) throw new InvalidDataException("Données en trop.");

            int index = 0;
            for (int y = 0; y < size.y; y++)
            for (int z = 0; z < size.z; z++)
            for (int x = 0; x < size.x; x++)
                world.SetRaw(new Vector3Int(x, y, z), voxels[index++]);
            return unknown;
        }

        private static ushort Resolve(ushort stored, ushort[] map)
        {
            if (map == null) return stored; // version 1 : le numéro est déjà le bon
            if (stored >= map.Length) throw new InvalidDataException("Index de palette invalide.");
            return map[stored];
        }
    }
}
