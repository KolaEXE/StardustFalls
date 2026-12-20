using System;
using StardustFalls.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StardustFalls.Items
{
    /// <summary>L'inventaire du joueur local et sa barre d'accès rapide (les 9 premières cases).</summary>
    public sealed class PlayerInventory : MonoBehaviour
    {
        public const int HotbarSize = 9;
        private const int Rows = 4; // 1 rangée de barre + 3 rangées de sac

        [SerializeField] private ItemDatabase database;
        [SerializeField] private PauseMenu pause;
        [Tooltip("Créatif : poser ne consomme rien et casser ne donne rien.")]
        [SerializeField] private bool creative = true;
        [SerializeField] private ItemAmount[] startingItems;

        public Inventory Inventory { get; private set; }
        public ItemDatabase Database => database;
        public bool Creative => creative;
        public int Selected { get; private set; }

        private void Awake()
        {
            if (database == null || pause == null)
            {
                Debug.LogError("PlayerInventory : remplis les champs Database et Pause dans l'Inspector.", this);
                enabled = false;
                return;
            }

            database.Initialize();
            Inventory = new Inventory(HotbarSize * Rows, database);
            foreach (ItemAmount start in startingItems)
                if (start.item != null) Inventory.Add(start.item.id, Mathf.Max(1, start.count));
        }

        private void Update()
        {
            if (pause.IsPaused) return;

            // Touches 1 à 9 : choisit la case de la barre.
            Keyboard kb = Keyboard.current;
            if (kb != null)
                for (int i = 0; i < HotbarSize; i++)
                    if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame)
                        Selected = i;

            // Molette et croix directionnelle : case précédente ou suivante.
            int step = 0;
            Mouse mouse = Mouse.current;
            if (mouse != null) step = -Math.Sign(mouse.scroll.ReadValue().y);
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.dpad.right.wasPressedThisFrame) step = 1;
                if (pad.dpad.left.wasPressedThisFrame) step = -1;
            }
            if (step != 0) Selected = (Selected + step + HotbarSize) % HotbarSize;
        }

        /// <summary>Le bloc que la case choisie permettrait de poser, s'il y en a un.</summary>
        public bool TryGetBlockToPlace(out ushort blockId)
        {
            blockId = 0;
            if (Inventory == null) return false;

            ItemStack stack = Inventory.Get(Selected);
            if (stack.IsEmpty || !database.TryGet(stack.itemId, out ItemData item) || item.block == null)
                return false;

            blockId = item.block.id;
            return true;
        }

        /// <summary>À appeler quand un bloc vient d'être posé.</summary>
        public void OnBlockPlaced()
        {
            if (Inventory != null && !creative) Inventory.RemoveAt(Selected, 1);
        }

        /// <summary>À appeler quand un bloc vient d'être cassé : l'objet va dans l'inventaire.</summary>
        public void OnBlockBroken(ushort blockId)
        {
            if (Inventory == null || creative) return;
            if (database.TryGetForBlock(blockId, out ItemData item)) Inventory.Add(item.id, 1);
        }
    }
}
