using System.Collections.Generic;
using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>
    /// Fait vivre la parcelle dans la scène : génère le terrain de test, crée un ChunkView par chunk
    /// et reconstruit ceux qui ont changé. À placer sur un objet vide en (0, 0, 0).
    /// </summary>
    public sealed class VoxelWorldBehaviour : MonoBehaviour
    {
        [SerializeField] private Vector3Int sizeInChunks = new(2, 1, 2); // 32 x 16 x 32 m
        [SerializeField] private int groundHeight = 8;                   // en mètres
        [SerializeField] private BlockDatabase database;

        public VoxelWorld World { get; private set; }
        public IBlockRegistry Blocks => database;

        private readonly Dictionary<Vector3Int, ChunkView> views = new();
        private readonly HashSet<Vector3Int> dirty = new(); // chunks à reconstruire
        private Material material;
        private ChunkMesher mesher;

        public event System.Action Rebuilt;

        private void Awake()
        {
            if (database == null)
            {
                Debug.LogError("VoxelWorldBehaviour : le champ Database est vide.", this);
                enabled = false;
                return;
            }

            material = database.CreateMaterial();
            mesher = new ChunkMesher(database); // après CreateMaterial : il lit les couches de textures
            World = new VoxelWorld(sizeInChunks, database.Contains);
            Generate();
            CreateViews();
            World.CellChanged += OnCellChanged;
        }

        // Une seule reconstruction par chunk et par frame, même après plusieurs modifications.
        private void LateUpdate()
        {
            if (dirty.Count == 0) return;
            foreach (Vector3Int coord in dirty) views[coord].Rebuild(mesher);
            dirty.Clear();
        }

        /// <summary>À appeler après un chargement : SetRaw ne prévient pas les vues.</summary>
        public void RebuildAll()
        {
            foreach (Vector3Int coord in views.Keys) dirty.Add(coord);
            Rebuilt?.Invoke();
        }

        // Terrain de test : sol plat et un escalier. Sera remplacé par la vraie parcelle.
        private void Generate()
        {
            ushort grass = database.IdOf("stardust:grass");
            ushort dirt = database.IdOf("stardust:dirt");
            ushort stone = database.IdOf("stardust:stone");
            if (grass == BlockId.Air || dirt == BlockId.Air || stone == BlockId.Air)
            {
                Debug.LogError("Terrain de test : il faut les blocs stardust:grass, stardust:dirt et stardust:stone. "
                               + $"Blocs enregistrés : {database.DescribeKeys()}", this);
                return;
            }

            Vector3Int size = World.SizeInCells;
            for (int x = 0; x < size.x; x++)
            for (int z = 0; z < size.z; z++)
            {
                for (int y = 0; y < groundHeight; y++)
                {
                    ushort id = y == groundHeight - 1 ? grass : y >= groundHeight - 3 ? dirt : stone;
                    World.SetRaw(new Vector3Int(x, y, z), new Voxel { blockA = id });
                }

                if (x < 20 || x >= 28 || z < 20 || z >= 26) continue;

                // Escalier : une demi-hauteur de plus à chaque colonne.
                int halves = x - 19;
                for (int i = 0; i < halves / 2; i++)
                    World.SetRaw(new Vector3Int(x, groundHeight + i, z), new Voxel { blockA = stone });
                if (halves % 2 == 1)
                    World.SetRaw(new Vector3Int(x, groundHeight + halves / 2, z),
                                 new Voxel { blockA = stone, shape = CellShape.SplitY });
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

        // Marque le chunk modifié, et les voisins dont une face touche la cellule.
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
