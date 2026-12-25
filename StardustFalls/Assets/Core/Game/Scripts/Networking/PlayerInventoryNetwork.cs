using System;
using FishNet.Connection;
using FishNet.Object;
using StardustFalls.Items;
using StardustFalls.Saving;
using UnityEngine;

namespace StardustFalls.Networking
{
    /// <summary>
    /// Met l'inventaire d'un joueur en réseau. À mettre sur le prefab du joueur, avec PlayerInventory.
    /// L'hôte est seul maître : le joueur lui envoie ses clics, l'hôte les applique puis lui renvoie
    /// l'état complet. Les clients ne modifient jamais leur inventaire eux-mêmes.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    public sealed class PlayerInventoryNetwork : NetworkBehaviour, IInventoryGateway
    {
        private const float MaxStorageDistance = 8f; // distance maximale entre le joueur et un coffre

        private PlayerInventory player;
        private bool dirty; // l'hôte doit renvoyer l'état au joueur

        private void Awake() => player = GetComponent<PlayerInventory>();

        // ------------------------------------------------------------ côté hôte

        public override void OnStartServer()
        {
            if (player.Inventory != null) player.Inventory.Changed += MarkDirty;
        }

        public override void OnStopServer()
        {
            if (player.Inventory != null) player.Inventory.Changed -= MarkDirty;

            // Le joueur part : on garde son inventaire pour la prochaine sauvegarde.
            var save = FindFirstObjectByType<SaveSystem>();
            if (save != null && player.PlayerId.Length > 0 && player.Inventory != null)
                save.StorePlayerData(player.PlayerId, player.Serialize());
        }

        private void MarkDirty() => dirty = true;

        // Une seule réponse par image, même après plusieurs changements.
        private void LateUpdate()
        {
            if (!dirty || !IsServerStarted) return;
            dirty = false;
            if (Owner.IsValid && !Owner.IsLocalClient) StateTargetRpc(Owner, player.Serialize());
        }

        // Le joueur se présente : l'hôte retrouve son inventaire, ou lui donne celui de départ.
        [ServerRpc]
        private void SubmitIdentityServerRpc(string id)
        {
            if (player.PlayerId.Length > 0 || player.Inventory == null) return; // une seule fois

            id = (id ?? string.Empty).Trim();
            if (id.Length == 0 || id.Length > 64) id = "anonyme-" + OwnerId;

            // Deux joueurs avec le même identifiant (même ordinateur) : le second repart de zéro.
            foreach (PlayerInventory other in FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
                if (other != player && other.PlayerId == id)
                {
                    id += "-" + OwnerId;
                    break;
                }
            player.PlayerId = id;

            var save = FindFirstObjectByType<SaveSystem>();
            bool restored = false;
            if (save != null && save.TryGetPlayerData(id, out byte[] data))
            {
                try
                {
                    player.Deserialize(data);
                    restored = true;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"Inventaire de « {id} » illisible : {e.Message}");
                }
            }
            if (!restored) player.GiveStartingItems();
            dirty = true;
        }

        [ServerRpc]
        private void ClickServerRpc(NetworkObject storageObject, bool onStorage, int slot, bool secondary, bool shift)
        {
            StorageContainer storage = null;
            if (storageObject != null)
            {
                storage = storageObject.GetComponentInChildren<StorageContainer>();
                if (storage == null || storage.Inventory == null) return;

                // Le coffre doit être près du joueur.
                float max = MaxStorageDistance;
                if ((transform.position - storage.transform.position).sqrMagnitude > max * max) return;
            }

            player.ApplyClick(storage, onStorage, slot, secondary, shift);
            dirty = true;
        }

        [ServerRpc]
        private void CatalogServerRpc(string itemKey, bool single)
        {
            player.ApplyCatalog(itemKey, single);
            dirty = true;
        }

        // ------------------------------------------------------------ côté joueur

        public override void OnStartClient()
        {
            if (!IsOwner) return;
            player.Gateway = this;
            SubmitIdentityServerRpc(PlayerIdentity.Get());
        }

        public override void OnStopClient()
        {
            if (IsOwner) player.Gateway = null;
        }

        public void Click(StorageContainer open, bool onStorage, int slot, bool secondary, bool shift)
        {
            NetworkObject storageObject = open != null ? open.GetComponent<NetworkObject>() : null;
            ClickServerRpc(storageObject, onStorage, slot, secondary, shift);
        }

        public void Catalog(string itemKey, bool single) => CatalogServerRpc(itemKey, single);

        // L'hôte envoie l'état à jour. Pour l'hôte lui-même, l'objet est déjà le bon.
        [TargetRpc]
        private void StateTargetRpc(NetworkConnection connection, byte[] data)
        {
            if (IsServerStarted) return;
            try { player.Deserialize(data); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
