using System;
using UnityEngine;

namespace StardustFalls.Networking
{
    /// <summary>
    /// L'identifiant du joueur sur cet ordinateur, créé une seule fois.
    /// L'hôte s'en sert pour retrouver l'inventaire de ce joueur dans la sauvegarde.
    /// </summary>
    public static class PlayerIdentity
    {
        private const string Key = "stardust.playerId";

        public static string Get()
        {
            string id = PlayerPrefs.GetString(Key, string.Empty);
            if (string.IsNullOrEmpty(id))
            {
                id = Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString(Key, id);
                PlayerPrefs.Save();
            }
            return id;
        }
    }
}
