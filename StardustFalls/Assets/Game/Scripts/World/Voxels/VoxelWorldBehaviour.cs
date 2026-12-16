using System.Collections.Generic;
using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>À placer sur un GameObject vide, en (0,0,0).</summary>
    public sealed class VoxelWorldBehaviour : MonoBehaviour
    {
        [SerializeField] private Vector3Int sizeInChunks = new(2, 2, 2); // 32 x 16 x 32 m
        [SerializeField] private int groundHeight = 16;                  // en cellules (8 m)

        [SerializeField] private BlockDatabase database;

        public VoxelWorld World { get; private set; }

        private readonly Dictionary<Vector3Int, ChunkView> views = new();
        private readonly HashSet<Vector3Int> dirty = new();
        private Material material;

        private void Awake()
        {
            material = database.CreateMaterial();
            World = new VoxelWorld(sizeInChunks, database.Contains);
            Generate();
            CreateViews();
            World.CellChanged += OnCellChanged;
        }

        private void LateUpdate()
        {
            foreach (Vector3Int coord in dirty) views[coord].Rebuild();
            dirty.Clear();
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
                              : y >= groundHeight - 4 ? BlockId.Dirt
                              : BlockId.Stone;
                    World.SetRaw(new Vector3Int(x, y, z), id);
                }

                // Petit escalier de test pour voir les demi-blocs.
                if (x >= 20 && x < 28 && z >= 20 && z < 26)
                    for (int y = groundHeight; y <= groundHeight + (x - 20); y++)
                        World.SetRaw(new Vector3Int(x, y, z), BlockId.Stone);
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
                go.transform.localPosition = Vector3.Scale(coord * Chunk.Size, VoxelWorld.CellSize);

                var view = go.AddComponent<ChunkView>();
                view.Init(World, database, coord, material);
                view.Rebuild();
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
            if (material != null)
            {
                Destroy(material.GetTexture("_Blocks"));
                Destroy(material);
            }
        }
    }
}
