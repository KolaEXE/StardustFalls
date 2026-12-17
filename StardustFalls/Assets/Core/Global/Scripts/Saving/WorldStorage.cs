using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace StardustFalls.Saving
{
    /// <summary>Les fichiers d'un monde : la sauvegarde courante et ses backups.</summary>
    public sealed class WorldStorage
    {
        public string Folder { get; }
        private string Current => Path.Combine(Folder, "world.sdf");
        private string Backups => Path.Combine(Folder, "backups");

        public WorldStorage(string worldName)
        {
            Folder = Path.Combine(Application.persistentDataPath, "Worlds", worldName);
            Directory.CreateDirectory(Backups);
        }

        public bool Exists => File.Exists(Current);
        public byte[] Read() => File.ReadAllBytes(Current);

        // Écrit à côté puis remplace : une coupure ne détruit pas l'ancien fichier.
        public void Write(byte[] data)
        {
            string temp = Current + ".tmp";
            File.WriteAllBytes(temp, data);
            if (File.Exists(Current)) File.Replace(temp, Current, null);
            else File.Move(temp, Current);
        }

        /// <summary>Copie la sauvegarde courante. Préfixe "auto" ou "manuel".</summary>
        public void Backup(string prefix)
        {
            if (!Exists) return;
            string name = $"{prefix}_{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}.sdf";
            File.Copy(Current, Path.Combine(Backups, name));
        }

        /// <summary>Ne garde que les backups automatiques les plus récents.</summary>
        public void Prune(int keep)
        {
            foreach (string file in Directory.GetFiles(Backups, "auto_*.sdf")
                         .OrderByDescending(f => f, StringComparer.Ordinal).Skip(keep))
                File.Delete(file);
        }

        /// <summary>Tous les backups, du plus récent au plus ancien.</summary>
        public string[] List() =>
            Directory.GetFiles(Backups, "*.sdf").OrderByDescending(Stamp, StringComparer.Ordinal).ToArray();

        // La date est dans le nom, après le préfixe.
        private static string Stamp(string path)
        {
            string name = Path.GetFileName(path);
            return name.Substring(name.IndexOf('_') + 1);
        }
    }
}
