using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StardustFalls.Controls
{
    /// <summary>Une action du jeu, avec son texte et son InputAction.</summary>
    public sealed class ActionEntry
    {
        public GameAction Id;
        public string Label;
        public string Category;
        public bool Rebindable;
        public InputAction Action;
    }

    /// <summary>
    /// Le seul endroit qui lit le clavier, la souris et la manette.
    /// Chaque action a deux touches : une pour clavier/souris, une pour la manette.
    /// Le joueur peut les changer ; ses choix sont enregistrés dans controls.json.
    /// </summary>
    public sealed class InputService : MonoBehaviour
    {
        public const int KeyboardSlot = 0;
        public const int GamepadSlot = 1;

        [SerializeField, Range(0.02f, 0.5f)] private float mouseSensitivity = 0.1f;
        [SerializeField, Range(30f, 400f)] private float stickSpeed = 150f;
        [SerializeField] private bool invertY;

        private readonly ActionEntry[] entries = new ActionEntry[(int)GameAction.Count];
        private InputActionMap map;
        private InputActionRebindingExtensions.RebindingOperation rebind;

        public ActionEntry[] Entries => entries;
        public bool IsRebinding { get; private set; }
        public GameAction RebindingAction { get; private set; }
        public int RebindingSlot { get; private set; }

        /// <summary>Augmente à chaque changement : sert à rafraîchir les textes affichés.</summary>
        public int Version { get; private set; }

        public float MouseSensitivity
        {
            get => mouseSensitivity;
            set => mouseSensitivity = Mathf.Clamp(value, 0.02f, 0.5f);
        }

        public float StickSpeed
        {
            get => stickSpeed;
            set => stickSpeed = Mathf.Clamp(value, 30f, 400f);
        }

        public bool InvertY
        {
            get => invertY;
            set => invertY = value;
        }

        private static string SavePath => Path.Combine(Application.persistentDataPath, "Settings", "controls.json");

        [Serializable]
        private class SaveData
        {
            public string bindings;
            public float mouseSensitivity;
            public float stickSpeed;
            public bool invertY;
        }

        private void Awake()
        {
            map = new InputActionMap("Game");
            BuildActions();
            Load();
            map.Enable();
        }

        private void OnDestroy()
        {
            rebind?.Dispose();
            map?.Disable();
            map?.Dispose();
        }

        // ------------------------------------------------------------ touches par défaut

        /// <summary>La liste de toutes les actions et de leurs touches par défaut.</summary>
        private void BuildActions()
        {
            const string move = "Déplacement", build = "Construction", items = "Objets", bar = "Barre d'objets",
                         system = "Système", display = "Affichage", ui = "Menus", camera = "Caméra";

            Add(GameAction.MoveForward, "Avancer", move, "<Keyboard>/w", "<Gamepad>/leftStick/up", axis: true);
            Add(GameAction.MoveBack, "Reculer", move, "<Keyboard>/s", "<Gamepad>/leftStick/down", axis: true);
            Add(GameAction.MoveLeft, "Aller à gauche", move, "<Keyboard>/a", "<Gamepad>/leftStick/left", axis: true);
            Add(GameAction.MoveRight, "Aller à droite", move, "<Keyboard>/d", "<Gamepad>/leftStick/right", axis: true);
            Add(GameAction.Jump, "Sauter", move, "<Keyboard>/space", "<Gamepad>/buttonSouth");
            Add(GameAction.Sprint, "Courir", move, "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");

            Add(GameAction.BreakBlock, "Casser", build, "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            Add(GameAction.PlaceBlock, "Poser", build, "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
            Add(GameAction.CycleShape, "Changer la forme", build, "<Keyboard>/r", "<Gamepad>/buttonWest");

            Add(GameAction.Interact, "Interagir", items, "<Keyboard>/e", "<Gamepad>/buttonNorth");
            Add(GameAction.Inventory, "Inventaire", items, "<Keyboard>/tab", "<Gamepad>/select");

            Add(GameAction.HotbarPrevious, "Case précédente", bar, "<Mouse>/scroll/up", "<Gamepad>/dpad/left");
            Add(GameAction.HotbarNext, "Case suivante", bar, "<Mouse>/scroll/down", "<Gamepad>/dpad/right");
            for (int i = 0; i < 9; i++)
                Add(GameAction.Hotbar1 + i, $"Case {i + 1}", bar, $"<Keyboard>/{i + 1}", null);

            Add(GameAction.ToggleView, "Changer de vue (1re / 3e personne)", camera,
                "<Keyboard>/v", "<Gamepad>/rightStickPress");

            Add(GameAction.Map, "Carte", camera, "<Keyboard>/m", "<Gamepad>/leftShoulder");
            Add(GameAction.MapZoom, "Zoom minimap", camera, "<Keyboard>/n", "<Gamepad>/rightShoulder");

            Add(GameAction.Pause, "Pause / fermer", system, "<Keyboard>/escape", "<Gamepad>/start");
            Add(GameAction.QuickSave, "Sauvegarder", system, "<Keyboard>/f5", null);
            Add(GameAction.QuickBackup, "Créer un backup", system, "<Keyboard>/f6", null);
            Add(GameAction.BackupMenu, "Liste des backups", system, "<Keyboard>/f9", null);

            Add(GameAction.ToggleOcclusion, "Occlusion ambiante", display, "<Keyboard>/f1", null);
            Add(GameAction.ToggleEdge, "Liseré des arêtes", display, "<Keyboard>/f2", null);
            Add(GameAction.ToggleBevel, "Biseau", display, "<Keyboard>/f3", null);

            Add(GameAction.UiUp, "Haut", ui, "<Keyboard>/upArrow", "<Gamepad>/dpad/up", rebindable: false);
            Add(GameAction.UiDown, "Bas", ui, "<Keyboard>/downArrow", "<Gamepad>/dpad/down", rebindable: false);
            Add(GameAction.UiConfirm, "Valider", ui, "<Keyboard>/enter", "<Gamepad>/buttonSouth", rebindable: false);
        }

        // Crée l'action avec deux touches : [0] clavier/souris, [1] manette (vide si aucune).
        private void Add(GameAction id, string label, string category, string keyPath, string padPath,
                         bool axis = false, bool rebindable = true)
        {
            InputAction action = map.AddAction(id.ToString(), axis ? InputActionType.Value : InputActionType.Button);
            action.AddBinding(keyPath);
            action.AddBinding(padPath ?? string.Empty);
            entries[(int)id] = new ActionEntry
                { Id = id, Label = label, Category = category, Rebindable = rebindable, Action = action };
        }

        // ------------------------------------------------------------ lecture

        private InputAction Act(GameAction id) => entries[(int)id].Action;

        /// <summary>Vrai à la frame où l'action vient d'être déclenchée.</summary>
        public bool Pressed(GameAction id) => Act(id).WasPressedThisFrame();

        /// <summary>Vrai tant que l'action est maintenue.</summary>
        public bool Held(GameAction id) => Act(id).IsPressed();

        /// <summary>Valeur de 0 à 1 (une touche vaut 0 ou 1, un stick est progressif).</summary>
        public float Axis(GameAction id) => Act(id).ReadValue<float>();

        /// <summary>Direction voulue : x = droite/gauche, y = avant/arrière, longueur max 1.</summary>
        public Vector2 Move => Vector2.ClampMagnitude(new Vector2(
            Axis(GameAction.MoveRight) - Axis(GameAction.MoveLeft),
            Axis(GameAction.MoveForward) - Axis(GameAction.MoveBack)), 1f);

        /// <summary>Rotation de la caméra pour cette frame, en degrés (souris et stick droit).</summary>
        public Vector2 ReadLook(float deltaTime)
        {
            Vector2 look = Vector2.zero;
            Mouse mouse = Mouse.current;
            if (mouse != null) look = mouse.delta.ReadValue() * mouseSensitivity;
            Gamepad pad = Gamepad.current;
            if (pad != null) look += pad.rightStick.ReadValue() * (stickSpeed * deltaTime);
            if (invertY) look.y = -look.y;
            return look;
        }

        /// <summary>Numéro (0 à 8) de la case de barre demandée cette frame, ou -1.</summary>
        public int HotbarSlotPressed()
        {
            for (int i = 0; i < 9; i++)
                if (Pressed(GameAction.Hotbar1 + i)) return i;
            return -1;
        }

        /// <summary>-1 pour la case précédente, +1 pour la suivante, 0 sinon.</summary>
        public int HotbarStep()
        {
            if (Pressed(GameAction.HotbarNext)) return 1;
            if (Pressed(GameAction.HotbarPrevious)) return -1;
            return 0;
        }

        /// <summary>Le nom de la touche affiché au joueur (selon son clavier).</summary>
        public string Display(GameAction id, int slot)
        {
            string text = Act(id).GetBindingDisplayString(slot);
            return string.IsNullOrEmpty(text) ? "—" : text;
        }

        // ------------------------------------------------------------ changement de touches

        /// <summary>Attend que le joueur appuie sur une touche, puis l'associe à l'action.</summary>
        public void StartRebind(GameAction id, int slot)
        {
            if (IsRebinding || !entries[(int)id].Rebindable) return;
            StartCoroutine(RebindRoutine(entries[(int)id], slot));
        }

        private IEnumerator RebindRoutine(ActionEntry entry, int slot)
        {
            IsRebinding = true;
            RebindingAction = entry.Id;
            RebindingSlot = slot;

            // On attend que le clic qui a lancé l'opération soit relâché, sinon il serait capté.
            while (Mouse.current != null && Mouse.current.leftButton.isPressed) yield return null;

            InputAction action = entry.Action;
            string oldPath = action.bindings[slot].effectivePath;
            action.Disable(); // une action ne peut être modifiée par l'utilisateur que désactivée

            var operation = action.PerformInteractiveRebinding(slot)
                .WithCancelingThrough("<Keyboard>/escape")
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .OnMatchWaitForAnother(0.1f);

            if (slot == KeyboardSlot)
                operation.WithControlsHavingToMatchPath("<Keyboard>").WithControlsHavingToMatchPath("<Mouse>");
            else
                operation.WithControlsHavingToMatchPath("<Gamepad>");

            operation.OnComplete(op => FinishRebind(entry, slot, oldPath, true))
                     .OnCancel(op => FinishRebind(entry, slot, oldPath, false));
            rebind = operation;
            operation.Start();
        }

        private void FinishRebind(ActionEntry entry, int slot, string oldPath, bool completed)
        {
            rebind?.Dispose();
            rebind = null;
            entry.Action.Enable();
            IsRebinding = false;
            if (!completed) return;

            // Si une autre action utilisait déjà cette touche, elle prend l'ancienne (échange).
            string newPath = entry.Action.bindings[slot].effectivePath;
            foreach (ActionEntry other in entries)
            {
                if (other == entry || !other.Rebindable) continue;
                if (other.Action.bindings[slot].effectivePath == newPath)
                    other.Action.ApplyBindingOverride(slot, oldPath);
            }
            Save();
        }

        /// <summary>Remet toutes les touches par défaut.</summary>
        public void ResetAll()
        {
            if (IsRebinding) return;
            map.RemoveAllBindingOverrides();
            Save();
        }

        // ------------------------------------------------------------ sauvegarde

        public void Save()
        {
            Version++;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
                var data = new SaveData
                {
                    bindings = map.SaveBindingOverridesAsJson(),
                    mouseSensitivity = mouseSensitivity,
                    stickSpeed = stickSpeed,
                    invertY = invertY
                };
                File.WriteAllText(SavePath, JsonUtility.ToJson(data));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Touches non enregistrées : {e.Message}");
            }
        }

        private void Load()
        {
            if (!File.Exists(SavePath)) return;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
                if (!string.IsNullOrEmpty(data.bindings)) map.LoadBindingOverridesFromJson(data.bindings);
                MouseSensitivity = data.mouseSensitivity;
                StickSpeed = data.stickSpeed;
                invertY = data.invertY;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Fichier des touches illisible, valeurs par défaut utilisées : {e.Message}");
            }
        }
    }
}
