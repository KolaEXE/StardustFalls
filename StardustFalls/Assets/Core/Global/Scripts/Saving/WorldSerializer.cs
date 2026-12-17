using System.IO;
using System.IO.Compression;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Saving
{
    /// <summary>Parcelle vers octets et inversement. Servira aussi au réseau.</summary>
    public static class WorldSerializer
    {
        private const int Magic = 0x57464453; // "SDFW"
        private const int Version = 1;

        public static byte[] Serialize(VoxelWorld world)
        {
            using var memory = new MemoryStream();
            using (var gzip = new GZipStream(memory, System.IO.Compression.CompressionLevel.Fastest, true))
            using (var writer = new BinaryWriter(gzip))
            {
                writer.Write(Magic);
                writer.Write(Version);
                Vector3Int size = world.SizeInCells;
                writer.Write(size.x); writer.Write(size.y); writer.Write(size.z);

                for (int y = 0; y < size.y; y++)
                for (int z = 0; z < size.z; z++)
                for (int x = 0; x < size.x; x++)
                {
                    Voxel v = world.Get(new Vector3Int(x, y, z));
                    writer.Write(v.blockA);
                    writer.Write(v.blockB);
                    writer.Write((byte)v.shape);
                    writer.Write(v.liquid);
                }
            }
            return memory.ToArray();
        }

        /// <summary>Lit tout avant d'appliquer : un fichier abîmé ne modifie rien.</summary>
        public static void Deserialize(byte[] data, VoxelWorld world)
        {
            using var gzip = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
            using var reader = new BinaryReader(gzip);

            if (reader.ReadInt32() != Magic) throw new InvalidDataException("Ce n'est pas une parcelle.");
            int version = reader.ReadInt32();
            if (version != Version) throw new InvalidDataException($"Version {version} non gérée.");

            var size = new Vector3Int(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            if (size != world.SizeInCells)
                throw new InvalidDataException($"Taille {size}, attendue {world.SizeInCells}.");

            var voxels = new Voxel[size.x * size.y * size.z];
            for (int i = 0; i < voxels.Length; i++)
            {
                voxels[i] = new Voxel
                {
                    blockA = reader.ReadUInt16(),
                    blockB = reader.ReadUInt16(),
                    shape = (CellShape)reader.ReadByte(),
                    liquid = reader.ReadByte()
                };
                if (voxels[i].shape > CellShape.SplitZ) throw new InvalidDataException("Forme inconnue.");
            }

            int index = 0;
            for (int y = 0; y < size.y; y++)
            for (int z = 0; z < size.z; z++)
            for (int x = 0; x < size.x; x++)
                world.SetRaw(new Vector3Int(x, y, z), voxels[index++]);
        }
    }
}
