using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>
    /// À mettre sur un objet avec un collider (coffre, armoire...).
    /// Le joueur l'ouvre en le visant et en appuyant sur Interagir.
    /// En réseau, l'objet doit aussi porter un NetworkObject et StorageNetwork.
    /// </summary>
    public sealed class StorageContainer : MonoBehaviour
    {
        [SerializeField] private ItemDatabase database;
        [SerializeField] private string title = "Coffre";
        [SerializeField, Range(1, 6)] private int rows = 3; // 9 cases par rangée
        [Tooltip("Identifiant unique, pour retrouver le contenu dans la sauvegarde. Vide = non sauvegardé.")]
        [SerializeField] private string storageId = "";
        [SerializeField] private ItemAmount[] startingItems;

        public Inventory Inventory { get; private set; }
        public ItemDatabase Database => database;
        public string Title => title;
        public string StorageId => storageId;

        private void Awake()
        {
            if (database == null)
            {
                Debug.LogError("StorageContainer : le champ Database est vide.", this);
                enabled = false;
                return;
            }

            database.Initialize();
            Inventory = new Inventory(rows * 9, database);
            foreach (ItemAmount start in startingItems)
            {
                if (start.item == null) continue;
                if (start.item.id == 0)
                    Debug.LogWarning($"{start.item.name} n'est pas dans la base d'objets : ajoute-le à sa liste Items.", this);
                else
                    Inventory.Add(start.item.id, Mathf.Max(1, start.count), start.item.InitialState);
            }
        }

        public byte[] Serialize() => InventoryCodec.Write(Inventory, default, database);

        /// <summary>Remplace le contenu. En cas de données abîmées, ne change rien et lève une exception.</summary>
        public void Deserialize(byte[] data) => InventoryCodec.Read(data, Inventory, database);
    }
}
