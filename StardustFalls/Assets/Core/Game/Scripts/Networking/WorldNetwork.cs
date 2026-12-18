using FishNet.Connection;
using FishNet.Object;
using StardustFalls.Saving;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Networking
{
    /// <summary>
    /// À mettre sur un objet de la scène avec un NetworkObject.
    /// L'hôte décide, les clients demandent.
    /// </summary>
    public sealed class WorldNetwork : NetworkBehaviour
    {
        [SerializeField] private VoxelWorldBehaviour world;
        [SerializeField] private SaveSystem save;

        /// <summary>Le seul point d'entrée des modifications du joueur.</summary>
        public void Request(in EditRequest r)
        {
            if (!IsSpawned) { world.World.TryApply(r); return; } // hors ligne
            EditServerRpc(r.Cell.x, r.Cell.y, r.Cell.z, r.BlockId, (byte)r.Shape, r.Part);
        }

        public override void OnStartClient()
        {
            // Un client ne doit jamais écrire le monde de l'hôte sur son disque.
            if (!IsServerStarted && save != null) save.ReadOnly = true;
        }

        // Un nouveau joueur reçoit la parcelle complète.
        public override void OnSpawnServer(NetworkConnection connection)
        {
            if (connection.IsLocalClient) return; // l'hôte a déjà le monde
            SnapshotTargetRpc(connection, WorldSerializer.Serialize(world.World));
        }

        [ServerRpc(RequireOwnership = false)]
        private void EditServerRpc(int x, int y, int z, ushort blockId, byte shape, byte part)
        {
            var request = new EditRequest(new Vector3Int(x, y, z), blockId, (CellShape)shape, part);
            if (world.World.TryApply(request))
                EditObserversRpc(x, y, z, blockId, shape, part);
        }

        [ObserversRpc]
        private void EditObserversRpc(int x, int y, int z, ushort blockId, byte shape, byte part)
        {
            if (IsServerStarted) return; // l'hôte l'a déjà appliquée
            world.World.TryApply(new EditRequest(new Vector3Int(x, y, z), blockId, (CellShape)shape, part));
        }

        [TargetRpc]
        private void SnapshotTargetRpc(NetworkConnection connection, byte[] data)
        {
            try
            {
                WorldSerializer.Deserialize(data, world.World);
                world.RebuildAll();
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
            }
        }
    }
}
