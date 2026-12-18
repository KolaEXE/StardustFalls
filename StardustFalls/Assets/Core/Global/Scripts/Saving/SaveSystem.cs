using System;
using System.IO;
using StardustFalls.Voxels;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StardustFalls.Saving
{
    /// <summary>F5 sauvegarder, F6 backup, F9 liste des backups.</summary>
    public sealed class SaveSystem : MonoBehaviour
    {
        [SerializeField] private VoxelWorldBehaviour world;
        [SerializeField] private string worldName = "MaFerme";
        [SerializeField] private float autoSaveMinutes = 5f;
        [SerializeField, Min(1)] private int autoBackupsKept = 10;

        private WorldStorage storage;
        private bool dirty, loaded;
        private float timer;
        private string[] backups;
        private int choice;
        private string message = "";

        public bool ReadOnly { get; set; }

        private void Start()
        {
            storage = new WorldStorage(worldName);
            loaded = !storage.Exists || TryLoad(storage.Read);

            if (loaded)
            {
                // Une copie de l'état en début de session.
                storage.Backup("auto");
                storage.Prune(autoBackupsKept);
                dirty = !storage.Exists;
            }
            else message = "Sauvegarde illisible : F9 pour restaurer un backup. Rien ne sera écrasé.";

            world.World.CellChanged += OnCellChanged;
            Debug.Log($"Monde enregistré dans : {storage.Folder}");
        }

        private void Update()
        {
            timer += Time.unscaledDeltaTime;
            if (dirty && timer >= autoSaveMinutes * 60f) Save();

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.f5Key.wasPressedThisFrame) Save();
            if (kb.f6Key.wasPressedThisFrame && Save())
            {
                storage.Backup("manuel");
                message = "Backup créé.";
                backups = null;
            }
            if (kb.f9Key.wasPressedThisFrame)
            {
                backups = backups == null ? storage.List() : null;
                choice = 0;
            }

            if (backups == null || backups.Length == 0) return;
            if (kb.downArrowKey.wasPressedThisFrame) choice = (choice + 1) % backups.Length;
            if (kb.upArrowKey.wasPressedThisFrame) choice = (choice + backups.Length - 1) % backups.Length;
            if (kb.enterKey.wasPressedThisFrame) Restore(backups[choice]);
        }

        private bool Save()
        {
            timer = 0f;
            if (!loaded || ReadOnly) return false;
            try
            {
                storage.Write(WorldSerializer.Serialize(world.World));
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

        private bool TryLoad(Func<byte[]> read)
        {
            try
            {
                WorldSerializer.Deserialize(read(), world.World);
                world.RebuildAll();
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
            GUI.Label(new Rect(10, 30, 600, 20), message);
            if (backups == null) return;

            GUI.Box(new Rect(10, 55, 360, 260), "Backups (flèches + Entrée, F9 ferme)");
            int first = Mathf.Max(0, choice - 9);
            for (int i = first; i < backups.Length && i < first + 10; i++)
                GUI.Label(new Rect(20, 80 + (i - first) * 22, 340, 20),
                    (i == choice ? "> " : "   ") + Path.GetFileNameWithoutExtension(backups[i]));
            if (backups.Length == 0) GUI.Label(new Rect(20, 80, 340, 20), "Aucun backup.");
        }
    }
}
