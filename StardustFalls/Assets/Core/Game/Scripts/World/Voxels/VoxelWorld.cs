using System;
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

        private readonly Chunk[] chunks;
        private readonly Func<ushort, bool> isKnownBlock;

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

            SetRaw(r.Cell, v);
            CellChanged?.Invoke(r.Cell);
            return true;
        }
    }
}
