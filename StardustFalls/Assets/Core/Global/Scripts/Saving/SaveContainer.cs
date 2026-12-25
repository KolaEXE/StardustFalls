using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace StardustFalls.Saving
{
    /// <summary>
    /// Le fichier d'une sauvegarde : plusieurs sections nommées (parcelle, coffres, joueurs...).
    /// Une nouvelle section peut s'ajouter sans toucher aux autres. Un ancien fichier
    /// (la parcelle seule) est lu comme une section "world".
    /// </summary>
    public static class SaveContainer
    {
        public const string WorldSection = "world";
        public const string StoragesSection = "storages";
        public const string PlayersSection = "players";

        private const int Magic = 0x43464453; // "SDFC"
        private const int Version = 1;
        private const int MaxSections = 8192; // garde-fou contre des données corrompues

        public static byte[] Pack(Dictionary<string, byte[]> sections)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(Magic);
                writer.Write(Version);
                writer.Write(sections.Count);
                foreach (KeyValuePair<string, byte[]> section in sections)
                {
                    writer.Write(section.Key);
                    writer.Write(section.Value.Length);
                    writer.Write(section.Value);
                }
            }
            return stream.ToArray();
        }

        public static Dictionary<string, byte[]> Unpack(byte[] data)
        {
            var sections = new Dictionary<string, byte[]>();
            if (data.Length < 8 || BitConverter.ToInt32(data, 0) != Magic)
            {
                sections[WorldSection] = data; // ancien format
                return sections;
            }

            using var reader = new BinaryReader(new MemoryStream(data), Encoding.UTF8);
            reader.ReadInt32();
            int version = reader.ReadInt32();
            if (version != Version) throw new InvalidDataException($"Version {version} non gérée.");

            int count = reader.ReadInt32();
            if (count < 0 || count > MaxSections) throw new InvalidDataException("Nombre de sections invalide.");

            for (int i = 0; i < count; i++)
            {
                string name = reader.ReadString();
                int length = reader.ReadInt32();
                long remaining = reader.BaseStream.Length - reader.BaseStream.Position;
                if (length < 0 || length > remaining) throw new InvalidDataException("Section tronquée.");
                sections[name] = reader.ReadBytes(length);
            }
            return sections;
        }
    }
}
