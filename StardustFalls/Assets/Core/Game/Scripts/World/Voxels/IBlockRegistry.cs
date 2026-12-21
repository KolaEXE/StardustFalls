namespace StardustFalls.Voxels
{
    /// <summary>
    /// Ce que le monde, les sauvegardes et le réseau ont besoin de savoir sur les blocs.
    /// Une interface (et non la base de blocs directement) pour pouvoir tester sans Unity.
    /// </summary>
    public interface IBlockRegistry
    {
        /// <summary>Ce numéro correspond-il à un bloc connu ?</summary>
        bool Contains(ushort id);

        /// <summary>Numéro d'un bloc d'après sa clé, ou 0 si inconnue.</summary>
        ushort IdOf(string key);

        /// <summary>Clé d'un bloc d'après son numéro, ou null si inconnu.</summary>
        string KeyOf(ushort id);

        /// <summary>
        /// Empreinte de la liste des blocs et de leurs numéros. Deux joueurs ont les mêmes numéros
        /// si et seulement si leurs empreintes sont égales.
        /// </summary>
        int ContentHash { get; }
    }
}
