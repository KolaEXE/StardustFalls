using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace StardustFalls.Saving
{
    /// <summary>
    /// Les fichiers d'un monde : la sauvegarde courante (world.sdf) et ses backups.
    /// Dossier : persistentDataPath/Worlds/nom/. Les backups sont nommés préfixe_date.sdf.
    /// </summary>
    public sealed class WorldStorage
    {
        public string Folder { get; }
        private string Current => Path.Combine(Folder, "world.sdf");
        private string Backups => Path.Combine(Folder, "backups");

        public WorldStorage(string worldName)
        {
            Folder = Path.Combine(Application.persistentDataPath, "Worlds", SafeName(worldName));
            Directory.CreateDirectory(Backups);
        }

        public bool Exists => File.Exists(Current);
        public byte[] Read() => File.ReadAllBytes(Current);

        /// <summary>Écrit à côté puis remplace : une coupure en cours d'écriture ne détruit pas l'ancien fichier.</summary>
        public void Write(byte[] data)
        {
            string temp = Current + ".tmp";
            File.WriteAllBytes(temp, data);
            if (File.Exists(Current)) File.Replace(temp, Current, null);
            else File.Move(temp, Current);
        }

        /// <summary>Copie la sauvegarde courante. Préfixes : "auto", "manuel", "corrompu".</summary>
        public void Backup(string prefix)
        {
            if (!Exists) return;
            string name = $"{prefix}_{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}.sdf";
            File.Copy(Current, Path.Combine(Backups, name));
        }

        /// <summary>Ne garde que les backups automatiques les plus récents ; les autres ne sont jamais supprimés.</summary>
        public void Prune(int keep)
        {
            foreach (string file in Directory.GetFiles(Backups, "auto_*.sdf")
                         .OrderByDescending(Stamp, StringComparer.Ordinal).Skip(keep))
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

        // Un nom de monde ne peut pas contenir de caractère de chemin : pas de sortie du dossier Worlds.
        private static string SafeName(string worldName)
        {
            string name = string.IsNullOrWhiteSpace(worldName) ? "Monde" : worldName.Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Replace("..", "_");
        }
    }
}
