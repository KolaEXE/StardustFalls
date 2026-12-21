using System;
using System.Collections.Generic;
using System.IO;
using StardustFalls.Items;
using StardustFalls.Voxels;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StardustFalls.Content
{
    /// <summary>Description d'un mod (fichier mod.json à la racine de son dossier).</summary>
    [Serializable]
    public class ModManifest
    {
        public string id;      // espace de noms : toutes ses clés commencent par "id:"
        public string name;
        public string version;
    }

    [Serializable]
    internal class BlockJson
    {
        public string key;
        public string color = "#808080";
        public string top;     // chemins d'images relatifs au dossier du mod (24 px de large)
        public string side;
        public string bottom;
    }

    [Serializable]
    internal class ItemJson
    {
        public string key;
        public string name;
        public int maxStack = 64;
        public string block;   // clé du bloc que l'objet pose, ou vide
        public string icon;
        public string color = "#808080";
    }

    /// <summary>
    /// Charge les mods de données (blocs et objets) depuis le dossier Mods, avant tout le reste.
    /// Un mod est un dossier : mod.json, blocks/*.json, items/*.json et ses images.
    /// Un mod cassé est ignoré avec un avertissement : il ne peut jamais bloquer le jeu.
    /// Voir Docs/MODDING.md.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class ModLoader : MonoBehaviour
    {
        private const long MaxFileBytes = 512 * 1024;

        [SerializeField] private BlockDatabase blocks;
        [SerializeField] private ItemDatabase items;
        [SerializeField] private bool enableMods = true;

        private readonly List<Object> created = new(); // objets Unity créés ici, détruits à la fermeture
        private readonly List<string> loadedMods = new();

        public IReadOnlyList<string> LoadedMods => loadedMods;
        public static string ModsFolder => Path.Combine(Application.persistentDataPath, "Mods");

        private void Awake()
        {
            if (blocks == null || items == null)
            {
                Debug.LogError("ModLoader : remplis les champs Blocks et Items.", this);
                return;
            }

            blocks.Initialize();
            items.Initialize();
            if (!enableMods) return;

            Directory.CreateDirectory(ModsFolder);
            string[] folders = Directory.GetDirectories(ModsFolder);
            Array.Sort(folders, StringComparer.Ordinal); // même ordre partout : mêmes identifiants chez tous les joueurs

            foreach (string folder in folders)
            {
                try { LoadMod(folder); }
                catch (Exception e) { Debug.LogWarning($"Mod « {Path.GetFileName(folder)} » ignoré : {e.Message}"); }
            }
        }

        private void OnDestroy()
        {
            foreach (Object obj in created)
                if (obj != null) Destroy(obj);
        }

        private void LoadMod(string folder)
        {
            string manifestPath = Path.Combine(folder, "mod.json");
            if (!File.Exists(manifestPath)) return;

            var manifest = JsonUtility.FromJson<ModManifest>(ReadText(manifestPath));
            if (!ContentKey.IsValidNamespace(manifest.id) || manifest.id == ContentKey.BaseNamespace)
                throw new InvalidDataException($"identifiant de mod « {manifest.id} » invalide ou réservé");

            int blockCount = 0, itemCount = 0;
            foreach (string file in JsonFiles(folder, "blocks"))
                if (LoadBlock(folder, manifest.id, file)) blockCount++;
            foreach (string file in JsonFiles(folder, "items"))
                if (LoadItem(folder, manifest.id, file)) itemCount++;

            loadedMods.Add($"{manifest.name} {manifest.version}");
            Debug.Log($"Mod chargé : {manifest.name} ({blockCount} blocs, {itemCount} objets)");
        }

        private bool LoadBlock(string modFolder, string modId, string file)
        {
            try
            {
                var json = JsonUtility.FromJson<BlockJson>(ReadText(file));
                if (!OwnsKey(modId, json.key)) return false;

                var block = ScriptableObject.CreateInstance<BlockData>();
                created.Add(block);
                block.name = json.key;
                block.key = json.key;
                block.id = 0; // attribué par la base de blocs
                block.placeholderColor = ParseColor(json.color);
                block.top = LoadTexture(modFolder, json.top);
                block.side = LoadTexture(modFolder, json.side);
                block.bottom = LoadTexture(modFolder, json.bottom);
                return blocks.Register(block, autoId: true);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Bloc ignoré ({Path.GetFileName(file)}) : {e.Message}");
                return false;
            }
        }

        private bool LoadItem(string modFolder, string modId, string file)
        {
            try
            {
                var json = JsonUtility.FromJson<ItemJson>(ReadText(file));
                if (!OwnsKey(modId, json.key)) return false;

                var item = ScriptableObject.CreateInstance<ItemData>();
                created.Add(item);
                item.name = json.key;
                item.key = json.key;
                item.id = 0; // attribué par la base d'objets
                item.displayName = string.IsNullOrWhiteSpace(json.name) ? json.key : json.name;
                item.maxStack = Mathf.Clamp(json.maxStack, 1, 999);
                item.placeholderColor = ParseColor(json.color);
                item.icon = LoadTexture(modFolder, json.icon);

                if (!string.IsNullOrEmpty(json.block))
                {
                    if (!blocks.TryGetByKey(json.block, out BlockData block))
                        throw new InvalidDataException($"bloc inconnu « {json.block} »");
                    item.block = block;
                }
                return items.Register(item, autoId: true);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Objet ignoré ({Path.GetFileName(file)}) : {e.Message}");
                return false;
            }
        }

        // Un mod ne peut définir que ses propres clés : jamais celles du jeu de base ni d'un autre mod.
        private static bool OwnsKey(string modId, string key)
        {
            if (ContentKey.IsValid(key) && ContentKey.NamespaceOf(key) == modId) return true;
            Debug.LogWarning($"Clé « {key} » refusée : elle doit commencer par « {modId}: ».");
            return false;
        }

        private static IEnumerable<string> JsonFiles(string folder, string sub)
        {
            string path = Path.Combine(folder, sub);
            if (!Directory.Exists(path)) return Array.Empty<string>();
            string[] files = Directory.GetFiles(path, "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            return files;
        }

        private static string ReadText(string path)
        {
            if (new FileInfo(path).Length > MaxFileBytes) throw new InvalidDataException("fichier trop gros");
            return File.ReadAllText(path);
        }

        // Charge une image du mod. Le chemin ne peut pas sortir du dossier du mod.
        private Texture2D LoadTexture(string modFolder, string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return null;

            string root = Path.GetFullPath(modFolder) + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(Path.Combine(modFolder, relativePath));
            if (!full.StartsWith(root, StringComparison.Ordinal))
                throw new InvalidDataException($"chemin interdit « {relativePath} »");
            if (!File.Exists(full) || new FileInfo(full).Length > MaxFileBytes)
                throw new InvalidDataException($"image introuvable ou trop grosse « {relativePath} »");

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            created.Add(texture);
            if (!texture.LoadImage(File.ReadAllBytes(full)))
                throw new InvalidDataException($"image illisible « {relativePath} »");
            return texture;
        }

        private static Color ParseColor(string html) =>
            ColorUtility.TryParseHtmlString(html, out Color color) ? color : Color.gray;
    }
}
