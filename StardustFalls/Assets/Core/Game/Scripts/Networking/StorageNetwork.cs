using System;
using FishNet.Connection;
using FishNet.Object;
using StardustFalls.Items;
using UnityEngine;

namespace StardustFalls.Networking
{
    /// <summary>
    /// Met un coffre en réseau. À mettre sur le même objet que StorageContainer,
    /// avec un NetworkObject. L'hôte est seul maître du contenu ; les joueurs reçoivent l'état à jour.
    /// </summary>
    [RequireComponent(typeof(StorageContainer), typeof(NetworkObject))]
    public sealed class StorageNetwork : NetworkBehaviour
    {
        private StorageContainer storage;
        private bool dirty;

        private void Awake() => storage = GetComponent<StorageContainer>();

        public override void OnStartServer()
        {
            if (storage.Inventory == null) return;
            storage.Inventory.Changed += MarkDirty;
            if (storage.StorageId.Length == 0)
                Debug.LogWarning("Ce coffre n'a pas d'identifiant : son contenu ne sera pas sauvegardé.", this);
        }

        public override void OnStopServer()
        {
            if (storage.Inventory != null) storage.Inventory.Changed -= MarkDirty;
        }

        private void MarkDirty() => dirty = true;

        // Une seule réponse par image, même après plusieurs changements.
        private void LateUpdate()
        {
            if (!dirty || !IsServerStarted) return;
            dirty = false;
            StateObserversRpc(storage.Serialize());
        }

        // Un joueur qui arrive reçoit le contenu actuel.
        public override void OnSpawnServer(NetworkConnection connection)
        {
            if (!connection.IsLocalClient && storage.Inventory != null)
                StateTargetRpc(connection, storage.Serialize());
        }

        [ObserversRpc]
        private void StateObserversRpc(byte[] data) => Apply(data);

        [TargetRpc]
        private void StateTargetRpc(NetworkConnection connection, byte[] data) => Apply(data);

        private void Apply(byte[] data)
        {
            if (IsServerStarted) return; // l'hôte a déjà le bon contenu
            try { storage.Deserialize(data); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
