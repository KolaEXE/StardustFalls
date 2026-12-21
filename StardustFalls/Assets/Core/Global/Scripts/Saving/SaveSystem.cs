using System;
using System.IO;
using StardustFalls.Controls;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Saving
{
    /// <summary>
    /// Sauvegarde automatique, manuelle et par backups. Règles de sécurité :
    /// une sauvegarde illisible n'est jamais écrasée, et un client ne sauvegarde jamais le monde de l'hôte.
    /// </summary>
    public sealed class SaveSystem : MonoBehaviour
    {
        [SerializeField] private InputService input;
        [SerializeField] private VoxelWorldBehaviour world;
        [SerializeField] private string worldName = "MaFerme";
        [SerializeField] private float autoSaveMinutes = 5f;
        [SerializeField, Min(1)] private int autoBackupsKept = 10;

        private WorldStorage storage;
        private bool dirty;      // le monde a changé depuis la dernière sauvegarde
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
                dirty = !storage.Exists;
            }
            else message = "Sauvegarde illisible : ouvre la liste des backups pour en restaurer un. Rien ne sera écrasé.";

            world.World.CellChanged += OnCellChanged;
            Debug.Log($"Monde enregistré dans : {storage.Folder}");
        }

        private void Update()
        {
            timer += Time.unscaledDeltaTime;
            if (dirty && timer >= autoSaveMinutes * 60f) Save();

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

        private bool Save()
        {
            timer = 0f;
            if (!loaded || ReadOnly) return false;
            try
            {
                storage.Write(WorldSerializer.Serialize(world.World, world.Blocks));
                dirty = false;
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

        // Lit les données et reconstruit les vues. Renvoie false si elles sont illisibles.
        private bool TryLoad(Func<byte[]> read)
        {
            try
            {
                int unknown = WorldSerializer.Deserialize(read(), world.World, world.Blocks);
                world.RebuildAll();
                if (unknown > 0)
                {
                    message = $"{unknown} type(s) de blocs inconnus (mod absent ?) remplacés par de l'air.";
                    Debug.LogWarning(message);
                }
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return false;
            }
        }

        private void OnCellChanged(Vector3Int cell) => dirty = true;

        private void OnApplicationQuit()
        {
            if (dirty) Save();
        }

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
