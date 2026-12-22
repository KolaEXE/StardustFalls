using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>
    /// À mettre sur un objet avec un collider (coffre, armoire...).
    /// Le joueur l'ouvre en le visant et en appuyant sur Interagir.
    /// </summary>
    public sealed class StorageContainer : MonoBehaviour
    {
        [SerializeField] private ItemDatabase database;
        [SerializeField] private string title = "Coffre";
        [SerializeField, Range(1, 6)] private int rows = 3; // 9 cases par rangée
        [SerializeField] private ItemAmount[] startingItems;

        public Inventory Inventory { get; private set; }
        public string Title => title;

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
                    Inventory.Add(start.item.id, Mathf.Max(1, start.count));
            }
        }
    }
}
