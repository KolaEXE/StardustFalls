using System.Collections.Generic;
using System.IO;
using FishNet.Connection;
using FishNet.Object;
using StardustFalls.Items;
using StardustFalls.Saving;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Networking
{
    /// <summary>
    /// Synchronise la parcelle. À mettre sur un objet de la scène avec un NetworkObject.
    /// L'hôte décide, les clients demandent : il vérifie chaque demande avant de l'appliquer,
    /// et c'est lui qui retire l'objet posé ou donne l'objet du bloc cassé.
    /// Un joueur qui arrive reçoit la parcelle complète, puis seulement les modifications.
    /// </summary>
    public sealed class WorldNetwork : NetworkBehaviour
    {
        [SerializeField] private VoxelWorldBehaviour world;
        [SerializeField] private SaveSystem save;
        [SerializeField] private LiquidSimulator simulator;
        [Tooltip("Distance maximale entre un joueur et une cellule qu'il modifie (la portée du jeu est plus courte).")]
        [SerializeField] private float maxEditDistance = 8f;
        [SerializeField] private int maxEditsPerSecond = 30;

        private const int MaxLiquidPerMessage = 4000; // 7 octets par changement

        private struct RateWindow
        {
            public float start;
            public int count;
        }

        private readonly Dictionary<int, RateWindow> rates = new(); // par client : modifications sur la seconde en cours

        /// <summary>
        /// Le seul point d'entrée des modifications du joueur. Renvoie true si elle est acceptée.
        /// Pour un client, la réponse de l'hôte n'est pas encore connue : on suppose que oui.
        /// who : l'inventaire du joueur, dont la case choisie sert à poser.
        /// </summary>
        public bool Request(in EditRequest r, PlayerInventory who)
        {
            if (!IsSpawned) return world.World.TryApply(r); // hors ligne : pas d'objets à gérer
            if (IsServerStarted)
                return ApplyOnServer(who, who.Selected, r.Cell.x, r.Cell.y, r.Cell.z, r.BlockId, (byte)r.Shape, r.Part);

            EditServerRpc(r.Cell.x, r.Cell.y, r.Cell.z, r.BlockId, (byte)r.Shape, r.Part, (byte)who.Selected);
            return true;
        }

        /// <summary>
        /// Verse (pour = true) ou reprend une couche d'eau avec le seau de la case choisie.
        /// Même règle que Request : l'hôte décide, le client suppose que c'est accepté.
        /// </summary>
        public bool RequestLiquid(Vector3Int cell, bool pour, PlayerInventory who)
        {
            if (!IsSpawned) return false;
            if (IsServerStarted) return ApplyLiquidOnServer(who, who.Selected, cell, pour);

            LiquidServerRpc(cell.x, cell.y, cell.z, pour, (byte)who.Selected);
            return true;
        }

        public override void OnStartServer()
        {
            if (simulator == null)
            {
                Debug.LogError("WorldNetwork : le champ Simulator est vide, l'eau ne sera pas synchronisée.", this);
                return;
            }
            simulator.StartSimulation();
            simulator.Changed += SendLiquid;
        }

        public override void OnStartClient()
        {
            // Un client ne doit jamais écrire le monde de l'hôte sur son disque.
            if (!IsServerStarted && save != null) save.ReadOnly = true;
        }

        public override void OnStopServer()
        {
            rates.Clear();
            if (simulator == null) return;
            simulator.Changed -= SendLiquid;
            simulator.StopSimulation();
        }

        // Un nouveau joueur reçoit la parcelle complète, avec l'empreinte de nos blocs.
        public override void OnSpawnServer(NetworkConnection connection)
        {
            if (connection.IsLocalClient) return; // l'hôte a déjà le monde
            SnapshotTargetRpc(connection, WorldSerializer.Serialize(world.World, world.Blocks), world.Blocks.ContentHash);
        }

        // Applique la modification sur l'hôte, puis prévient tout le monde si elle est valide.
        private bool ApplyOnServer(PlayerInventory who, int slot, int x, int y, int z,
                                   ushort blockId, byte shape, byte part)
        {
            bool placing = blockId != BlockId.Air;

            // Poser : le joueur doit avoir ce bloc dans la case annoncée (sauf en créatif).
            if (placing && !who.Creative && (!who.TryGetBlockInSlot(slot, out ushort owned) || owned != blockId))
                return false;

            var cell = new Vector3Int(x, y, z);
            ushort broken = BlockId.Air;
            if (!placing)
            {
                Voxel v = world.World.Get(cell);
                broken = v.shape == CellShape.Full ? v.blockA : v.Part(part);
            }

            if (!world.World.TryApply(new EditRequest(cell, blockId, (CellShape)shape, part))) return false;

            if (placing) who.ConsumeSlot(slot);
            else who.GiveBlockDrop(broken);

            EditObserversRpc(x, y, z, blockId, shape, part);
            return true;
        }

        // L'eau : le seau doit contenir (ou pouvoir recevoir) une couche, et la cellule l'accepter.
        private bool ApplyLiquidOnServer(PlayerInventory who, int slot, Vector3Int cell, bool pour)
        {
            if (pour)
            {
                if (!who.CanPour(slot) || !world.World.TryAddLiquid(cell, 1)) return false;
                who.OnPoured(slot);
            }
            else
            {
                if (!who.CanScoop(slot) || !world.World.TryRemoveLiquid(cell)) return false;
                who.OnScooped(slot);
            }
            return true;
        }

        [ServerRpc(RequireOwnership = false)]
        private void LiquidServerRpc(int x, int y, int z, bool pour, byte slot, NetworkConnection sender = null)
        {
            if (sender == null) return;
            NetworkObject playerObject = sender.FirstObject;
            if (playerObject == null || !playerObject.TryGetComponent(out PlayerInventory who)) return;
            if (!IsAllowed(sender, playerObject, new Vector3Int(x, y, z))) return;

            ApplyLiquidOnServer(who, slot, new Vector3Int(x, y, z), pour);
        }

        // Envoie aux clients les changements d'eau du dernier pas (position et niveau de chaque cellule).
        private void SendLiquid(List<LiquidChange> changes)
        {
            for (int start = 0; start < changes.Count; start += MaxLiquidPerMessage)
            {
                int count = Mathf.Min(MaxLiquidPerMessage, changes.Count - start);
                using var stream = new MemoryStream(4 + count * 7);
                using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
                {
                    writer.Write(count);
                    for (int i = start; i < start + count; i++)
                    {
                        LiquidChange change = changes[i];
                        writer.Write((ushort)change.Cell.x);
                        writer.Write((ushort)change.Cell.y);
                        writer.Write((ushort)change.Cell.z);
                        writer.Write(change.Liquid);
                    }
                }
                LiquidObserversRpc(stream.ToArray());
            }
        }

        [ObserversRpc]
        private void LiquidObserversRpc(byte[] data)
        {
            if (IsServerStarted) return; // l'hôte a déjà l'eau à jour

            using var reader = new BinaryReader(new MemoryStream(data));
            int count = reader.ReadInt32();
            if (count < 0 || count > (data.Length - 4) / 7) return; // données invalides

            for (int i = 0; i < count; i++)
            {
                var cell = new Vector3Int(reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16());
                world.World.SetLiquid(cell, reader.ReadByte());
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void EditServerRpc(int x, int y, int z, ushort blockId, byte shape, byte part, byte slot,
                                   NetworkConnection sender = null)
        {
            if (sender == null) return;
            NetworkObject playerObject = sender.FirstObject;
            if (playerObject == null || !playerObject.TryGetComponent(out PlayerInventory who)) return;
            if (!IsAllowed(sender, playerObject, new Vector3Int(x, y, z))) return;

            ApplyOnServer(who, slot, x, y, z, blockId, shape, part);
        }

        // Une demande venue d'un client est refusée si elle est trop fréquente ou trop loin de son joueur.
        private bool IsAllowed(NetworkConnection sender, NetworkObject playerObject, Vector3Int cell)
        {
            float now = Time.unscaledTime;
            rates.TryGetValue(sender.ClientId, out RateWindow window);
            if (now - window.start >= 1f) window = new RateWindow { start = now };
            window.count++;
            rates[sender.ClientId] = window;
            if (window.count > maxEditsPerSecond) return false;

            Vector3 center = world.transform.TransformPoint((Vector3)cell + Vector3.one * 0.5f);
            return (playerObject.transform.position + Vector3.up - center).sqrMagnitude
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
