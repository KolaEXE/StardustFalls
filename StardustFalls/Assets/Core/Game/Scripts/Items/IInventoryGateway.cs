namespace StardustFalls.Items
{
    /// <summary>
    /// Le canal par lequel les actions du joueur sur son inventaire arrivent à celui qui décide.
    /// Hors ligne, il n'y en a pas : l'action s'applique directement. En réseau, c'est
    /// PlayerInventoryNetwork qui la transmet à l'hôte.
    /// </summary>
    public interface IInventoryGateway
    {
        void Click(StorageContainer open, bool onStorage, int slot, bool secondary, bool shift);
        void Catalog(string itemKey, bool single);
    }
}
