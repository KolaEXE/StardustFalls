using System.Collections.Generic;
using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>À placer sur un GameObject vide, en (0,0,0).</summary>
    public sealed class VoxelWorldBehaviour : MonoBehaviour
    {
        [SerializeField] private Vector3Int sizeInChunks = new(2, 1, 2); // 32 x 16 x 32 m
        [SerializeField] private int groundHeight = 8;                   // en mètres

        [SerializeField] private BlockDatabase database;

        public VoxelWorld World { get; private set; }

        private readonly Dictionary<Vector3Int, ChunkView> views = new();
        private readonly HashSet<Vector3Int> dirty = new();
        private Material material;
        private ChunkMesher mesher;

        private void Awake()
        {
            material = database.CreateMaterial();
            mesher = new ChunkMesher(database);
            World = new VoxelWorld(sizeInChunks, database.Contains);
            Generate();
            CreateViews();
            World.CellChanged += OnCellChanged;
        }

        private void LateUpdate()
        {
            foreach (Vector3Int coord in dirty) views[coord].Rebuild(mesher);
            dirty.Clear();
        }

        /// <summary>À appeler après un chargement (SetRaw ne prévient pas les vues).</summary>
        public void RebuildAll()
        {
            foreach (Vector3Int coord in views.Keys) dirty.Add(coord);
        }

        private void Generate()
        {
            Vector3Int size = World.SizeInCells;
            for (int x = 0; x < size.x; x++)
            for (int z = 0; z < size.z; z++)
            {
                for (int y = 0; y < groundHeight; y++)
                {
                    ushort id = y == groundHeight - 1 ? BlockId.Grass
                              : y >= groundHeight - 3 ? BlockId.Dirt
                              : BlockId.Stone;
                    World.SetRaw(new Vector3Int(x, y, z), new Voxel { blockA = id });
                }

                // Escalier de test : une demi-marche de plus à chaque colonne.
                if (x < 20 || x >= 28 || z < 20 || z >= 26) continue;

                int halves = x - 19;
                for (int i = 0; i < halves / 2; i++)
                    World.SetRaw(new Vector3Int(x, groundHeight + i, z), new Voxel { blockA = BlockId.Stone });
                if (halves % 2 == 1)
                    World.SetRaw(new Vector3Int(x, groundHeight + halves / 2, z),
                                 new Voxel { blockA = BlockId.Stone, shape = CellShape.SplitY });
            }
        }

        private void CreateViews()
        {
            for (int x = 0; x < sizeInChunks.x; x++)
            for (int y = 0; y < sizeInChunks.y; y++)
            for (int z = 0; z < sizeInChunks.z; z++)
            {
                var coord = new Vector3Int(x, y, z);
                var go = new GameObject($"Chunk {x},{y},{z}");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = coord * Chunk.Size;

                var view = go.AddComponent<ChunkView>();
                view.Init(World, coord, material);
                view.Rebuild(mesher);
                views.Add(coord, view);
            }
        }

        // Reconstruit le chunk modifié, et ses voisins si la cellule est au bord.
        private void OnCellChanged(Vector3Int cell)
        {
            MarkDirty(cell);
            MarkDirty(cell + Vector3Int.right); MarkDirty(cell + Vector3Int.left);
            MarkDirty(cell + Vector3Int.up);    MarkDirty(cell + Vector3Int.down);
            MarkDirty(cell + new Vector3Int(0, 0, 1));
            MarkDirty(cell + new Vector3Int(0, 0, -1));
        }

        private void MarkDirty(Vector3Int cell)
        {
            if (World.Contains(cell))
                dirty.Add(new Vector3Int(cell.x / Chunk.Size, cell.y / Chunk.Size, cell.z / Chunk.Size));
        }

        private void OnDestroy()
        {
            if (World != null) World.CellChanged -= OnCellChanged;
            mesher?.Dispose();
            if (material != null)
            {
                Destroy(material.GetTexture("_Blocks"));
                Destroy(material);
            }
        }
    }
}
