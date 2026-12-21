namespace StardustFalls.Content
{
    /// <summary>
    /// Identifiant texte d'un contenu : "espace:nom", par exemple "stardust:dirt".
    /// L'espace est le nom du jeu de base ("stardust") ou celui d'un mod : deux mods
    /// ne peuvent donc jamais se marcher dessus. C'est cet identifiant qui est enregistré
    /// dans les sauvegardes, pas les numéros internes.
    /// </summary>
    public static class ContentKey
    {
        public const string BaseNamespace = "stardust";
        private const int MaxLength = 64;

        /// <summary>Valide un espace de noms seul, par exemple "monmod".</summary>
        public static bool IsValidNamespace(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 32) return false;
            foreach (char c in text)
                if (!IsAllowed(c)) return false;
            return true;
        }

        /// <summary>Valide une clé complète : minuscules, chiffres, "_" et "-", avec un seul ":".</summary>
        public static bool IsValid(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Length > MaxLength) return false;
            int colon = key.IndexOf(':');
            if (colon <= 0 || colon == key.Length - 1 || key.IndexOf(':', colon + 1) >= 0) return false;

            for (int i = 0; i < key.Length; i++)
                if (i != colon && !IsAllowed(key[i])) return false;
            return true;
        }

        public static string NamespaceOf(string key) => key.Substring(0, key.IndexOf(':'));

        /// <summary>Clé d'un asset du jeu de base qui n'en a pas : "stardust:" + son nom en minuscules.</summary>
        public static string FromAssetName(string assetName) =>
            BaseNamespace + ":" + assetName.Trim().ToLowerInvariant().Replace(' ', '_');

        private static bool IsAllowed(char c) =>
            (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
    }
}
