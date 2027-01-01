using System;
using System.Collections.Generic;
using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>
    /// Une demande de modification (poser ou casser). Toute modification du monde passe par elle,
    /// ce qui permet de la vérifier, de l'envoyer sur le réseau et de la rejouer.
    /// </summary>
    public readonly struct EditRequest
    {
        public readonly Vector3Int Cell;
        public readonly ushort BlockId; // Air = casser
        public readonly CellShape Shape;
        public readonly byte Part;      // 0 = moitié du côté négatif, 1 = du côté positif

        public EditRequest(Vector3Int cell, ushort blockId, CellShape shape = CellShape.Full, int part = 0)
        {
            Cell = cell;
            BlockId = blockId;
            Shape = shape;
            Part = (byte)part;
        }
    }

    /// <summary>La parcelle modifiable : des chunks de données, sans MonoBehaviour.</summary>
    public sealed class VoxelWorld
    {
        public Vector3Int SizeInChunks { get; }
        public Vector3Int SizeInCells => SizeInChunks * Chunk.Size;

        /// <summary>Déclenché après chaque modification acceptée, avec la cellule modifiée.</summary>
        public event Action<Vector3Int> CellChanged;

        /// <summary>Déclenché quand le niveau d'eau d'une cellule change.</summary>
        public event Action<Vector3Int> LiquidChanged;

        /// <summary>Si vrai, les changements d'eau sont gardés pour être envoyés aux clients (hôte seulement).</summary>
        public bool RecordLiquidChanges { get; set; }

        private readonly Chunk[] chunks;
        private readonly Func<ushort, bool> isKnownBlock;
        private readonly Dictionary<Vector3Int, byte> pendingLiquid = new();

        public VoxelWorld(Vector3Int sizeInChunks, Func<ushort, bool> isKnownBlock)
        {
            this.isKnownBlock = isKnownBlock;
            SizeInChunks = sizeInChunks;
            chunks = new Chunk[sizeInChunks.x * sizeInChunks.y * sizeInChunks.z];
            for (int i = 0; i < chunks.Length; i++) chunks[i] = new Chunk();
        }

        public bool Contains(Vector3Int c)
        {
            Vector3Int s = SizeInCells;
            return c.x >= 0 && c.y >= 0 && c.z >= 0 && c.x < s.x && c.y < s.y && c.z < s.z;
        }

        private Chunk ChunkAt(Vector3Int c)
        {
            int x = c.x / Chunk.Size, y = c.y / Chunk.Size, z = c.z / Chunk.Size;
            return chunks[x + z * SizeInChunks.x + y * SizeInChunks.x * SizeInChunks.z];
        }

        /// <summary>La cellule en c. Hors des limites : de l'air.</summary>
        public Voxel Get(Vector3Int c) =>
            Contains(c)
                ? ChunkAt(c).Get(c.x % Chunk.Size, c.y % Chunk.Size, c.z % Chunk.Size)
                : default;

        /// <summary>Écriture directe, sans vérification ni événement. Réservée à la génération et au chargement.</summary>
        public void SetRaw(Vector3Int c, Voxel voxel)
        {
            if (!Contains(c)) return;
            ChunkAt(c).Set(c.x % Chunk.Size, c.y % Chunk.Size, c.z % Chunk.Size, voxel);
        }

        /// <summary>La porte unique pour toute modification en jeu. Renvoie false si elle est refusée.</summary>
        public bool TryApply(in EditRequest r)
        {
            if (!Contains(r.Cell) || r.Part > 1 || r.Shape > CellShape.SplitZ) return false;
            Voxel v = Get(r.Cell);
            byte liquid = v.liquid;

            if (r.BlockId == BlockId.Air)
            {
                // Casser : tout le bloc, ou seulement la moitié visée.
                if (v.IsEmpty) return false;
                if (v.shape == CellShape.Full) v = default;
                else
                {
                    if (v.Part(r.Part) == BlockId.Air) return false;
                    if (r.Part == 0) v.blockA = BlockId.Air; else v.blockB = BlockId.Air;
                    if (v.IsEmpty) v = default;
                }
            }
            else
            {
                // Poser : dans une cellule vide, ou dans la moitié libre d'une cellule coupée pareil.
                if (!isKnownBlock(r.BlockId)) return false;
                if (v.IsEmpty) v = new Voxel { shape = r.Shape };
                else if (r.Shape == CellShape.Full || v.shape != r.Shape) return false;

                int part = r.Shape == CellShape.Full ? 0 : r.Part;
                if (v.Part(part) != BlockId.Air) return false;
                if (part == 0) v.blockA = r.BlockId; else v.blockB = r.BlockId;
            }

            // L'eau garde sa place, ou disparaît si l'espace libre devient trop petit.
            v.liquid = Liquid.Fit(v, liquid);
            if (RecordLiquidChanges && v.liquid != liquid) pendingLiquid[r.Cell] = v.liquid;

            SetRaw(r.Cell, v);
            CellChanged?.Invoke(r.Cell);
            return true;
        }

        // ------------------------------------------------------------ eau

        /// <summary>Écrit le niveau d'eau d'une cellule (simulation, réseau). Il est ramené à ce qui tient dans la cellule.</summary>
        public void SetLiquid(Vector3Int c, byte liquid)
        {
            if (!Contains(c)) return;
            Voxel v = Get(c);
            liquid = Liquid.Fit(v, liquid);
            if (v.liquid == liquid) return;

            v.liquid = liquid;
            SetRaw(c, v);
            if (RecordLiquidChanges) pendingLiquid[c] = liquid;
            LiquidChanged?.Invoke(c);
        }

        /// <summary>Ajoute des couches d'eau (seau). Refusé si la cellule est pleine ou si c'est une source.</summary>
        public bool TryAddLiquid(Vector3Int c, int layers)
        {
            if (!Contains(c)) return false;
            Voxel v = Get(c);
            int capacity = Liquid.Capacity(v), level = Liquid.Level(v.liquid);
            if (level >= capacity || Liquid.IsSource(v.liquid)) return false;

            SetLiquid(c, Liquid.Make(Mathf.Min(capacity, level + layers), false));
            return true;
        }

        /// <summary>Retire une couche d'eau (seau). Une source ne se vide pas.</summary>
        public bool TryRemoveLiquid(Vector3Int c)
        {
            if (!Contains(c)) return false;
            Voxel v = Get(c);
            int level = Liquid.Level(v.liquid);
            if (level == 0 || Liquid.IsSource(v.liquid)) return false;

            SetLiquid(c, Liquid.Make(level - 1, false));
            return true;
        }

        /// <summary>Vide la liste des changements d'eau en attente dans output.</summary>
        public void DrainPendingLiquid(List<LiquidChange> output)
        {
            foreach (KeyValuePair<Vector3Int, byte> pair in pendingLiquid)
                output.Add(new LiquidChange(pair.Key, pair.Value));
            pendingLiquid.Clear();
        }

        /// <summary>Hauteur d'eau au-dessus des pieds (en mètres), dans le repère de la parcelle. 0 = au sec.</summary>
        public float WaterDepthAt(Vector3 feet)
        {
            Vector3Int cell = Vector3Int.FloorToInt(feet);
            float surface = float.NegativeInfinity;
            for (int dy = 0; dy <= 2; dy++) // les pieds, la taille, la tête
            {
                var c = new Vector3Int(cell.x, cell.y + dy, cell.z);
                Voxel v = Get(c);
                int level = Liquid.Level(v.liquid);
                if (level == 0) continue;

                Liquid.FreeSpace(v, out int floor, out _);
                surface = Mathf.Max(surface, c.y + (floor + level) / (float)Liquid.Layers);
            }
            return float.IsNegativeInfinity(surface) ? 0f : Mathf.Max(0f, surface - feet.y);
        }

        /// <summary>
        /// Cherche la première cellule d'eau sur un rayon (repère de la parcelle).
        /// S'arrête sur un bloc plein.
        /// </summary>
        public bool RaycastLiquid(Vector3 origin, Vector3 direction, float maxDistance, out Vector3Int cell)
        {
            cell = default;
            direction.Normalize();
            Vector3Int c = Vector3Int.FloorToInt(origin);
            var step = new Vector3Int(direction.x > 0f ? 1 : -1, direction.y > 0f ? 1 : -1, direction.z > 0f ? 1 : -1);
            var tDelta = new Vector3(Mathf.Abs(1f / direction.x), Mathf.Abs(1f / direction.y), Mathf.Abs(1f / direction.z));
            var tMax = new Vector3(
                NextBoundary(origin.x, c.x, direction.x),
                NextBoundary(origin.y, c.y, direction.y),
                NextBoundary(origin.z, c.z, direction.z));

            float t = 0f;
            while (t <= maxDistance)
            {
                Voxel v = Get(c);
                if (Liquid.Level(v.liquid) > 0) { cell = c; return true; }
                if (!v.IsEmpty && v.shape == CellShape.Full) return false;

                if (tMax.x < tMax.y && tMax.x < tMax.z) { c.x += step.x; t = tMax.x; tMax.x += tDelta.x; }
                else if (tMax.y < tMax.z) { c.y += step.y; t = tMax.y; tMax.y += tDelta.y; }
                else { c.z += step.z; t = tMax.z; tMax.z += tDelta.z; }
            }
            return false;
        }

        // Distance (le long du rayon) jusqu'à la prochaine frontière de cellule sur un axe.
        private static float NextBoundary(float origin, int cell, float direction)
        {
            if (direction > 0f) return (cell + 1 - origin) / direction;
            if (direction < 0f) return (origin - cell) / -direction;
            return float.PositiveInfinity;
        }
    }
}
