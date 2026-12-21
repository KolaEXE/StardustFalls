using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using StardustFalls.Saving;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Networking
{
    /// <summary>
    /// Synchronise la parcelle. À mettre sur un objet de la scène avec un NetworkObject.
    /// L'hôte décide, les clients demandent : il vérifie chaque demande avant de l'appliquer.
    /// Un joueur qui arrive reçoit la parcelle complète, puis seulement les modifications.
    /// </summary>
    public sealed class WorldNetwork : NetworkBehaviour
    {
        [SerializeField] private VoxelWorldBehaviour world;
        [SerializeField] private SaveSystem save;
        [Tooltip("Distance maximale entre un joueur et une cellule qu'il modifie (la portée du jeu est plus courte).")]
        [SerializeField] private float maxEditDistance = 8f;
        [SerializeField] private int maxEditsPerSecond = 30;

        private struct RateWindow
        {
            public float start;
            public int count;
        }

        private readonly Dictionary<int, RateWindow> rates = new(); // par client : modifications sur la seconde en cours

        /// <summary>
        /// Le seul point d'entrée des modifications du joueur. Renvoie true si elle est acceptée.
        /// Pour un client, la réponse de l'hôte n'est pas encore connue : on suppose que oui.
        /// </summary>
        public bool Request(in EditRequest r)
        {
            if (!IsSpawned) return world.World.TryApply(r); // hors ligne
            if (IsServerStarted) return ApplyOnServer(r.Cell.x, r.Cell.y, r.Cell.z, r.BlockId, (byte)r.Shape, r.Part);

            EditServerRpc(r.Cell.x, r.Cell.y, r.Cell.z, r.BlockId, (byte)r.Shape, r.Part);
            return true;
        }

        public override void OnStartClient()
        {
            // Un client ne doit jamais écrire le monde de l'hôte sur son disque.
            if (!IsServerStarted && save != null) save.ReadOnly = true;
        }

        public override void OnStopServer() => rates.Clear();

        // Un nouveau joueur reçoit la parcelle complète, avec l'empreinte de nos blocs.
        public override void OnSpawnServer(NetworkConnection connection)
        {
            if (connection.IsLocalClient) return; // l'hôte a déjà le monde
            SnapshotTargetRpc(connection, WorldSerializer.Serialize(world.World, world.Blocks), world.Blocks.ContentHash);
        }

        // Applique la modification sur l'hôte, puis prévient tout le monde si elle est valide.
        private bool ApplyOnServer(int x, int y, int z, ushort blockId, byte shape, byte part)
        {
            var request = new EditRequest(new Vector3Int(x, y, z), blockId, (CellShape)shape, part);
            if (!world.World.TryApply(request)) return false;

            EditObserversRpc(x, y, z, blockId, shape, part);
            return true;
        }

        [ServerRpc(RequireOwnership = false)]
        private void EditServerRpc(int x, int y, int z, ushort blockId, byte shape, byte part,
                                   NetworkConnection sender = null)
        {
            if (sender == null || !IsAllowed(sender, new Vector3Int(x, y, z))) return;
            ApplyOnServer(x, y, z, blockId, shape, part);
        }

        // Une demande venue d'un client est refusée si elle est trop fréquente ou trop loin de son joueur.
        private bool IsAllowed(NetworkConnection sender, Vector3Int cell)
        {
            float now = Time.unscaledTime;
            rates.TryGetValue(sender.ClientId, out RateWindow window);
            if (now - window.start >= 1f) window = new RateWindow { start = now };
            window.count++;
            rates[sender.ClientId] = window;
            if (window.count > maxEditsPerSecond) return false;

            NetworkObject player = sender.FirstObject;
            if (player == null) return false;

            Vector3 center = world.transform.TransformPoint((Vector3)cell + Vector3.one * 0.5f);
            return (player.transform.position + Vector3.up - center).sqrMagnitude
                   <= maxEditDistance * maxEditDistance;
        }

        [ObserversRpc]
        private void EditObserversRpc(int x, int y, int z, ushort blockId, byte shape, byte part)
        {
            if (IsServerStarted) return; // l'hôte l'a déjà appliquée
            world.World.TryApply(new EditRequest(new Vector3Int(x, y, z), blockId, (CellShape)shape, part));
        }

        [TargetRpc]
        private void SnapshotTargetRpc(NetworkConnection connection, byte[] data, int contentHash)
        {
            // Mêmes blocs des deux côtés, sinon les numéros ne correspondent pas : on ne se connecte pas.
            if (contentHash != world.Blocks.ContentHash)
            {
                Debug.LogError("Contenu différent de celui de l'hôte (mods ou blocs). Connexion fermée.");
                NetworkManager.ClientManager.StopConnection();
                return;
            }

            try
            {
                WorldSerializer.Deserialize(data, world.World, world.Blocks);
                world.RebuildAll();
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
            }
        }
    }
}
