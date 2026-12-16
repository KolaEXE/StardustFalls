using System;
using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>Demande de modification : c'est elle qui transitera sur le réseau.</summary>
    public readonly struct EditRequest
    {
        public readonly Vector3Int Cell;
        public readonly ushort BlockId;

        public EditRequest(Vector3Int cell, ushort blockId)
        {
            Cell = cell;
            BlockId = blockId;
        }
    }

    /// <summary>La parcelle modifiable (données pures, sans MonoBehaviour).</summary>
    public sealed class VoxelWorld
    {
        /// <summary>Une dalle : 1 m de large, 0,5 m de haut.</summary>
        public static readonly Vector3 CellSize = new(1f, 0.5f, 1f);

        public Vector3Int SizeInChunks { get; }
        public Vector3Int SizeInCells => SizeInChunks * Chunk.Size;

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

        /// <summary>Hors limites = air.</summary>
        public Voxel Get(Vector3Int c) =>
            Contains(c)
                ? ChunkAt(c).Get(c.x % Chunk.Size, c.y % Chunk.Size, c.z % Chunk.Size)
                : default;

        /// <summary>Écriture directe, réservée à la génération et au chargement.</summary>
        public void SetRaw(Vector3Int c, ushort blockId)
        {
            if (!Contains(c)) return;
            ChunkAt(c).Set(c.x % Chunk.Size, c.y % Chunk.Size, c.z % Chunk.Size,
                           new Voxel { blockId = blockId });
        }

        /// <summary>La porte unique pour toute modification en jeu.</summary>
        public bool TryApply(in EditRequest request)
        {
            if (!Contains(request.Cell)) return false;

            bool placing = request.BlockId != BlockId.Air;
            if (placing && !isKnownBlock(request.BlockId)) return false;
            if (placing == Get(request.Cell).IsSolid) return false; // déjà occupé ou déjà vide

            SetRaw(request.Cell, request.BlockId);
            CellChanged?.Invoke(request.Cell);
            return true;
        }
    }
}
