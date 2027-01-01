using StardustFalls.Controls;
using StardustFalls.Player;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>
    /// L'inventaire d'un joueur : 36 cases, dont les 9 premières forment la barre d'objets.
    /// Il est sur le prefab du joueur. Les règles (clics, pose, casse) sont ici ; en réseau,
    /// c'est l'hôte qui les applique (voir PlayerInventoryNetwork).
    /// </summary>
    public sealed class PlayerInventory : MonoBehaviour
    {
        public const int HotbarSize = 9;
        private const int Rows = 4; // 1 rangée de barre + 3 rangées de sac

        [SerializeField] private ItemDatabase database;
        [Tooltip("Créatif : poser ne consomme rien et casser ne donne rien.")]
        [SerializeField] private bool creative = true;
        [SerializeField] private ItemAmount[] startingItems;

        private InputService input;
        private PauseMenu pause;

        public Inventory Inventory { get; private set; }
        public ItemDatabase Database => database;
        public bool Creative => creative;

        /// <summary>La pile tenue par la souris. Décidée par l'hôte, recopiée chez le joueur.</summary>
        public ItemStack Held { get; set; }

        /// <summary>La case choisie dans la barre. Propre à chaque joueur, jamais envoyée.</summary>
        public int Selected { get; private set; }

        /// <summary>Identifiant du joueur dans les sauvegardes. Connu de l'hôte seulement.</summary>
        public string PlayerId { get; set; } = "";

        /// <summary>Le canal réseau, ou null hors ligne.</summary>
        public IInventoryGateway Gateway { get; set; }

        private void Awake()
        {
            if (database == null)
            {
                Debug.LogError("PlayerInventory : le champ Database est vide.", this);
                enabled = false;
                return;
            }

            database.Initialize();
            Inventory = new Inventory(HotbarSize * Rows, database);
        }

        /// <summary>Branche les touches et la pause. Seul le joueur local est branché.</summary>
        public void Bind(InputService inputService, PauseMenu pauseMenu)
        {
            input = inputService;
            pause = pauseMenu;
        }

        private void Update()
        {
            if (input == null || pause == null || pause.IsPaused) return;

            int slot = input.HotbarSlotPressed();
            if (slot >= 0) Selected = slot;

            int step = input.HotbarStep();
            if (step != 0) Selected = (Selected + step + HotbarSize) % HotbarSize;
        }

        // ------------------------------------------------------------ actions du joueur

        /// <summary>Un clic sur une case. open : le coffre ouvert ; onStorage : le clic est dans le coffre.</summary>
        public void RequestClick(StorageContainer open, bool onStorage, int slot, bool secondary, bool shift)
        {
            if (Gateway != null) Gateway.Click(open, onStorage, slot, secondary, shift);
            else ApplyClick(open, onStorage, slot, secondary, shift);
        }

        /// <summary>Créatif : prend une pile du catalogue, ou jette la pile tenue.</summary>
        public void RequestCatalog(string itemKey, bool single)
        {
            if (Gateway != null) Gateway.Catalog(itemKey, single);
            else ApplyCatalog(itemKey, single);
        }

        // ------------------------------------------------------------ règles (appliquées par celui qui décide)

        public void ApplyClick(StorageContainer open, bool onStorage, int slot, bool secondary, bool shift)
        {
            if (Inventory == null || (onStorage && open == null)) return;

            Inventory clicked = onStorage ? open.Inventory : Inventory;
            Inventory other = open == null ? null : (onStorage ? Inventory : open.Inventory);
            if (slot < 0 || slot >= clicked.Size) return;

            if (shift && !secondary)
            {
                clicked.QuickMove(slot, other);
                return;
            }

            ItemStack held = Held;
            clicked.Click(slot, ref held, secondary);
            Held = held;
        }

        public void ApplyCatalog(string itemKey, bool single)
        {
            if (!creative) return;
            if (!Held.IsEmpty) { Held = default; return; } // une pile tenue : on la jette

            ushort id = database.IdOf(itemKey ?? string.Empty);
            if (id != 0 && database.TryGet(id, out ItemData item))
                Held = new ItemStack(id, single ? 1 : database.MaxStack(id), item.InitialState);
        }

        /// <summary>Donne les objets de départ (nouveau joueur).</summary>
        public void GiveStartingItems()
        {
            foreach (ItemAmount start in startingItems)
            {
                if (start.item == null) continue;
                if (start.item.id == 0)
                    Debug.LogWarning($"{start.item.name} n'est pas dans la base d'objets : ajoute-le à sa liste Items.", this);
                else
                    Inventory.Add(start.item.id, Mathf.Max(1, start.count), start.item.InitialState);
            }
        }

        // ------------------------------------------------------------ poser et casser

        /// <summary>Le bloc que cette case permettrait de poser, s'il y en a un.</summary>
        public bool TryGetBlockInSlot(int slot, out ushort blockId)
        {
            blockId = 0;
            if (Inventory == null || slot < 0 || slot >= Inventory.Size) return false;

            ItemStack stack = Inventory.Get(slot);
            if (stack.IsEmpty || !database.TryGet(stack.itemId, out ItemData item)
                || item.block == null || item.block.id == BlockId.Air)
                return false; // pas un bloc, ou un bloc absent de la base de blocs

            blockId = item.block.id;
            return true;
        }

        public bool TryGetBlockToPlace(out ushort blockId) => TryGetBlockInSlot(Selected, out blockId);

        /// <summary>Après la pose d'un bloc : consomme un objet (sauf en créatif).</summary>
        public void ConsumeSlot(int slot)
        {
            if (Inventory != null && !creative) Inventory.RemoveAt(slot, 1);
        }

        /// <summary>Après la casse d'un bloc : l'objet correspondant entre dans l'inventaire.</summary>
        public void GiveBlockDrop(ushort blockId)
        {
            if (Inventory == null || creative) return;
            if (database.TryGetForBlock(blockId, out ItemData item)) Inventory.Add(item.id, 1);
        }

        // ------------------------------------------------------------ seau

        /// <summary>La case choisie contient-elle un seau (un objet qui verse et reprend du liquide) ?</summary>
        public bool SelectedIsLiquidContainer => TryGetContainer(Selected, out _, out _);

        /// <summary>Peut-on verser une couche avec le seau de cette case ?</summary>
        public bool CanPour(int slot) => TryGetContainer(slot, out _, out ItemStack s) && (creative || s.state > 0);

        /// <summary>Peut-on reprendre une couche avec le seau de cette case ?</summary>
        public bool CanScoop(int slot) =>
            TryGetContainer(slot, out ItemData item, out ItemStack s) && (creative || s.state < item.capacity);

        /// <summary>Après avoir versé une couche : le seau en contient une de moins (sauf en créatif).</summary>
        public void OnPoured(int slot) => ChangeFill(slot, -1);

        /// <summary>Après avoir repris une couche : le seau en contient une de plus (sauf en créatif).</summary>
        public void OnScooped(int slot) => ChangeFill(slot, +1);

        private void ChangeFill(int slot, int delta)
        {
            if (creative || !TryGetContainer(slot, out _, out ItemStack s)) return;
            Inventory.Set(slot, new ItemStack(s.itemId, s.count, (ushort)Mathf.Max(0, s.state + delta)));
        }

        private bool TryGetContainer(int slot, out ItemData item, out ItemStack stack)
        {
            item = null;
            stack = default;
            if (Inventory == null || slot < 0 || slot >= Inventory.Size) return false;

            stack = Inventory.Get(slot);
            return !stack.IsEmpty && database.TryGet(stack.itemId, out item) && item.use == ItemUse.Liquid;
        }

        // ------------------------------------------------------------ sauvegarde et réseau

        public byte[] Serialize() => InventoryCodec.Write(Inventory, Held, database);

        /// <summary>Remplace le contenu. En cas de données abîmées, ne change rien et lève une exception.</summary>
        public void Deserialize(byte[] data) => Held = InventoryCodec.Read(data, Inventory, database);
    }
}
