using StardustFalls.Controls;
using StardustFalls.Player;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>
    /// L'inventaire du joueur local : 36 cases, dont les 9 premières forment la barre d'objets.
    /// Gère la case choisie, et fait le lien entre les blocs (poser, casser) et les objets.
    /// </summary>
    public sealed class PlayerInventory : MonoBehaviour
    {
        public const int HotbarSize = 9;
        private const int Rows = 4; // 1 rangée de barre + 3 rangées de sac

        [SerializeField] private InputService input;
        [SerializeField] private PauseMenu pause;
        [SerializeField] private ItemDatabase database;
        [Tooltip("Créatif : poser ne consomme rien et casser ne donne rien.")]
        [SerializeField] private bool creative = true;
        [SerializeField] private ItemAmount[] startingItems;

        public Inventory Inventory { get; private set; }
        public ItemDatabase Database => database;
        public bool Creative => creative;
        public int Selected { get; private set; }

        private void Awake()
        {
            if (input == null || pause == null || database == null)
            {
                Debug.LogError("PlayerInventory : remplis les champs Input, Pause et Database.", this);
                enabled = false;
                return;
            }

            database.Initialize();
            Inventory = new Inventory(HotbarSize * Rows, database);
            foreach (ItemAmount start in startingItems)
            {
                if (start.item == null) continue;
                if (start.item.id == 0)
                    Debug.LogWarning($"{start.item.name} n'est pas dans la base d'objets : ajoute-le à sa liste Items.", this);
                else
                    Inventory.Add(start.item.id, Mathf.Max(1, start.count));
            }
        }

        private void Update()
        {
            if (pause.IsPaused) return;

            int slot = input.HotbarSlotPressed();
            if (slot >= 0) Selected = slot;

            int step = input.HotbarStep();
            if (step != 0) Selected = (Selected + step + HotbarSize) % HotbarSize;
        }

        /// <summary>Le bloc que la case choisie permet de poser, s'il y en a un.</summary>
        public bool TryGetBlockToPlace(out ushort blockId)
        {
            blockId = 0;
            if (Inventory == null) return false;

            ItemStack stack = Inventory.Get(Selected);
            if (stack.IsEmpty || !database.TryGet(stack.itemId, out ItemData item)
                || item.block == null || item.block.id == BlockId.Air)
                return false; // pas un bloc, ou un bloc absent de la base de blocs

            blockId = item.block.id;
            return true;
        }

        /// <summary>À appeler après la pose d'un bloc : consomme un objet (sauf en créatif).</summary>
        public void OnBlockPlaced()
        {
            if (Inventory != null && !creative) Inventory.RemoveAt(Selected, 1);
        }

        /// <summary>À appeler après la casse d'un bloc : l'objet correspondant entre dans l'inventaire.</summary>
        public void OnBlockBroken(ushort blockId)
        {
            if (Inventory == null || creative) return;
            if (database.TryGetForBlock(blockId, out ItemData item)) Inventory.Add(item.id, 1);
        }
    }
}
