using System;
using System.Collections.Generic;
using System.IO;
using StardustFalls.Controls;
using StardustFalls.Items;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Saving
{
    /// <summary>
    /// Sauvegarde automatique, manuelle et par backups : la parcelle, les coffres et les joueurs.
    /// Règles de sécurité : une sauvegarde illisible n'est jamais écrasée,
    /// et un client ne sauvegarde jamais le monde de l'hôte.
    /// </summary>
    public sealed class SaveSystem : MonoBehaviour
    {
        [SerializeField] private InputService input;
        [SerializeField] private VoxelWorldBehaviour world;
        [SerializeField] private string worldName = "MaFerme";
        [SerializeField] private float autoSaveMinutes = 5f;
        [SerializeField, Min(1)] private int autoBackupsKept = 10;

        private readonly Dictionary<string, byte[]> playerData = new(); // identifiant -> inventaire enregistré
        private WorldStorage storage;
        private bool loaded;     // le monde a été lu sans erreur : sauvegarder est sûr
        private float timer;
        private string[] backups; // la liste affichée, ou null si fermée
        private int choice;
        private string message = "";

        /// <summary>Vrai pour un client réseau : plus aucune écriture disque.</summary>
        public bool ReadOnly { get; set; }

        private void Start()
        {
            if (input == null || world == null)
            {
                Debug.LogError("SaveSystem : remplis les champs Input et World.", this);
                enabled = false;
                return;
            }

            storage = new WorldStorage(worldName);
            loaded = !storage.Exists || TryLoad(storage.Read);

            if (loaded)
            {
                // Une copie de l'état en début de session.
                storage.Backup("auto");
                storage.Prune(autoBackupsKept);
                if (!storage.Exists) Save(); // nouveau monde : un premier fichier tout de suite
            }
            else message = "Sauvegarde illisible : ouvre la liste des backups pour en restaurer un. Rien ne sera écrasé.";

            Debug.Log($"Monde enregistré dans : {storage.Folder}");
        }

        private void Update()
        {
            timer += Time.unscaledDeltaTime;
            if (timer >= autoSaveMinutes * 60f) Save();

            if (input.Pressed(GameAction.QuickSave)) Save();
            if (input.Pressed(GameAction.QuickBackup) && Save())
            {
                storage.Backup("manuel");
                message = "Backup créé.";
                backups = null;
            }
            if (input.Pressed(GameAction.BackupMenu))
            {
                backups = backups == null ? storage.List() : null;
                choice = 0;
            }

            if (backups == null || backups.Length == 0) return;
            if (input.Pressed(GameAction.UiDown)) choice = (choice + 1) % backups.Length;
            if (input.Pressed(GameAction.UiUp)) choice = (choice + backups.Length - 1) % backups.Length;
            if (input.Pressed(GameAction.UiConfirm)) Restore(backups[choice]);
        }

        // ------------------------------------------------------------ joueurs

        /// <summary>L'inventaire enregistré d'un joueur, s'il est déjà venu.</summary>
        public bool TryGetPlayerData(string playerId, out byte[] data) => playerData.TryGetValue(playerId, out data);

        /// <summary>Mémorise l'inventaire d'un joueur qui part, avant la prochaine sauvegarde.</summary>
        public void StorePlayerData(string playerId, byte[] data)
        {
            if (!ReadOnly) playerData[playerId] = data;
        }

        // ------------------------------------------------------------ sauvegarde

        private bool Save()
        {
            timer = 0f;
            if (!loaded || ReadOnly) return false;
            try
            {
                var sections = new Dictionary<string, byte[]>
                {
                    [SaveContainer.WorldSection] = WorldSerializer.Serialize(world.World, world.Blocks),
                    [SaveContainer.StoragesSection] = SaveContainer.Pack(CollectStorages()),
                    [SaveContainer.PlayersSection] = SaveContainer.Pack(CollectPlayers()),
                };
                storage.Write(SaveContainer.Pack(sections));
                message = $"Sauvegardé à {DateTime.Now:HH:mm:ss}";
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                message = "Échec de la sauvegarde (voir la console).";
                return false;
            }
        }

        // Le contenu de tous les coffres qui ont un identifiant.
        private static Dictionary<string, byte[]> CollectStorages()
        {
            var result = new Dictionary<string, byte[]>();
            foreach (StorageContainer s in FindObjectsByType<StorageContainer>(FindObjectsSortMode.None))
                if (s.Inventory != null && !string.IsNullOrEmpty(s.StorageId))
                    result[s.StorageId] = s.Serialize();
            return result;
        }

        // Les joueurs connectés, plus ceux déjà venus (leurs données restent dans le fichier).
        private Dictionary<string, byte[]> CollectPlayers()
        {
            foreach (PlayerInventory p in FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
                if (p.Inventory != null && p.PlayerId.Length > 0)
                    playerData[p.PlayerId] = p.Serialize();
            return playerData;
        }

        private void Restore(string path)
        {
            if (ReadOnly) return;

            // On protège d'abord l'état actuel pour pouvoir revenir en arrière.
            if (loaded)
            {
                if (!Save()) return;
                storage.Backup("auto");
            }
            else if (storage.Exists) storage.Backup("corrompu");

            if (!TryLoad(() => File.ReadAllBytes(path)))
            {
                message = "Ce backup est illisible.";
                return;
            }

            loaded = true;
            Save();
            storage.Prune(autoBackupsKept);
            backups = null;
            message = "Backup restauré.";
        }

        // Lit les données et reconstruit le monde. Renvoie false si la parcelle est illisible.
        private bool TryLoad(Func<byte[]> read)
        {
            Dictionary<string, byte[]> sections;
            try
            {
                sections = SaveContainer.Unpack(read());
                if (!sections.TryGetValue(SaveContainer.WorldSection, out byte[] worldBytes))
                    throw new InvalidDataException("Section de la parcelle absente.");

                int unknown = WorldSerializer.Deserialize(worldBytes, world.World, world.Blocks);
                world.RebuildAll();
                if (unknown > 0)
                {
                    message = $"{unknown} type(s) de blocs inconnus (mod absent ?) remplacés par de l'air.";
                    Debug.LogWarning(message);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return false;
            }

            // Coffres et joueurs : un problème ici ne doit pas empêcher de charger la parcelle.
            try
            {
                if (sections.TryGetValue(SaveContainer.StoragesSection, out byte[] storages)) LoadStorages(storages);
                if (sections.TryGetValue(SaveContainer.PlayersSection, out byte[] players)) LoadPlayers(players);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Coffres ou joueurs illisibles, valeurs par défaut utilisées : {e.Message}");
            }
            return true;
        }

        private static void LoadStorages(byte[] data)
        {
            Dictionary<string, byte[]> saved = SaveContainer.Unpack(data);
            foreach (StorageContainer s in FindObjectsByType<StorageContainer>(FindObjectsSortMode.None))
            {
                if (s.Inventory == null || !saved.TryGetValue(s.StorageId, out byte[] bytes)) continue;
                try { s.Deserialize(bytes); }
                catch (Exception e) { Debug.LogWarning($"Coffre « {s.StorageId} » illisible : {e.Message}"); }
            }
        }

        private void LoadPlayers(byte[] data)
        {
            playerData.Clear();
            foreach (KeyValuePair<string, byte[]> pair in SaveContainer.Unpack(data))
                playerData[pair.Key] = pair.Value;

            // Les joueurs déjà connectés (après une restauration) reprennent leur inventaire enregistré.
            foreach (PlayerInventory p in FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                if (p.Inventory == null || p.PlayerId.Length == 0 || !playerData.TryGetValue(p.PlayerId, out byte[] bytes))
                    continue;
                try { p.Deserialize(bytes); }
                catch (Exception e) { Debug.LogWarning($"Inventaire de « {p.PlayerId} » illisible : {e.Message}"); }
            }
        }

        private void OnApplicationQuit() => Save();

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;

            GUI.Label(new Rect(10, 30, 600, 20), message);
            if (backups == null) return;

            GUI.Box(new Rect(10, 55, 360, 260), "Backups (haut/bas, valider pour restaurer)");
            int first = Mathf.Max(0, choice - 9);
            for (int i = first; i < backups.Length && i < first + 10; i++)
                GUI.Label(new Rect(20, 80 + (i - first) * 22, 340, 20),
                    (i == choice ? "> " : "   ") + Path.GetFileNameWithoutExtension(backups[i]));
            if (backups.Length == 0) GUI.Label(new Rect(20, 80, 340, 20), "Aucun backup.");
        }
    }
}
