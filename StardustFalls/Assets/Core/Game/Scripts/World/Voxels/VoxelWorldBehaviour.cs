using System;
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

        [Header("Eau")]
        [SerializeField] private Shader waterShader;
        [SerializeField] private Color waterColor = new(0.25f, 0.5f, 0.85f, 0.6f);
        [Tooltip("Crée un bassin d'eau de source dans un monde neuf, pour tester.")]
        [SerializeField] private bool testLake = true;

        public VoxelWorld World { get; private set; }
        public IBlockRegistry Blocks => database;

        /// <summary>Déclenché après un chargement de la parcelle (sauvegarde, backup).</summary>
        public event Action Reloaded;

        private readonly Dictionary<Vector3Int, ChunkView> views = new();
        private readonly HashSet<Vector3Int> dirty = new();      // chunks dont le terrain est à reconstruire
        private readonly HashSet<Vector3Int> dirtyWater = new(); // chunks dont l'eau est à reconstruire
        private Material material;
        private Material waterMaterial;
        private ChunkMesher mesher;
        private WaterMesher waterMesher;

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
            CreateWaterMaterial();
            World = new VoxelWorld(sizeInChunks, database.Contains);
            Generate();
            CreateViews();
            World.CellChanged += OnCellChanged;
            World.LiquidChanged += OnLiquidChanged;
        }

        // Une seule reconstruction par chunk et par frame, même après plusieurs modifications.
        private void LateUpdate()
        {
            if (dirty.Count > 0)
            {
                foreach (Vector3Int coord in dirty) views[coord].Rebuild(mesher);
                dirty.Clear();
            }
            if (dirtyWater.Count > 0)
            {
                foreach (Vector3Int coord in dirtyWater) views[coord].RebuildWater(waterMesher);
                dirtyWater.Clear();
            }
        }

        /// <summary>À appeler après un chargement : SetRaw ne prévient pas les vues.</summary>
        public void RebuildAll()
        {
            foreach (Vector3Int coord in views.Keys)
            {
                dirty.Add(coord);
                dirtyWater.Add(coord);
            }
            Reloaded?.Invoke();
        }

        private void CreateWaterMaterial()
        {
            if (waterShader == null)
            {
                Debug.LogWarning("VoxelWorldBehaviour : le champ Water Shader est vide, l'eau ne sera pas affichée.", this);
                return;
            }
            waterMaterial = new Material(waterShader);
            waterMaterial.SetColor("_BaseColor", waterColor);
            waterMesher = new WaterMesher();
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

            if (testLake) CreateTestLake();
        }

        // Un bassin creusé dans le sol et rempli d'eau de source, comme un petit lac.
        private void CreateTestLake()
        {
            const int x0 = 4, z0 = 4, width = 12, depth = 3;
            for (int x = x0; x < x0 + width; x++)
            for (int z = z0; z < z0 + width; z++)
            for (int y = groundHeight - depth; y < groundHeight; y++)
                World.SetRaw(new Vector3Int(x, y, z), new Voxel { liquid = Liquid.Make(Liquid.Layers, true) });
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
                view.Init(World, coord, material, waterMaterial);
                view.Rebuild(mesher);
                view.RebuildWater(waterMesher);
                views.Add(coord, view);
            }
        }

        // Un bloc a changé : le terrain et l'eau du chunk (et des voisins au bord) sont à refaire.
        private void OnCellChanged(Vector3Int cell) => MarkAround(cell, dirty, dirtyWater);

        // L'eau a changé : seul son mesh est à refaire.
        private void OnLiquidChanged(Vector3Int cell) => MarkAround(cell, null, dirtyWater);

        private void MarkAround(Vector3Int cell, HashSet<Vector3Int> terrain, HashSet<Vector3Int> water)
        {
            Mark(cell, terrain, water);
            Mark(cell + Vector3Int.right, terrain, water); Mark(cell + Vector3Int.left, terrain, water);
            Mark(cell + Vector3Int.up, terrain, water);    Mark(cell + Vector3Int.down, terrain, water);
            Mark(cell + new Vector3Int(0, 0, 1), terrain, water);
            Mark(cell + new Vector3Int(0, 0, -1), terrain, water);
        }

        private void Mark(Vector3Int cell, HashSet<Vector3Int> terrain, HashSet<Vector3Int> water)
        {
            if (!World.Contains(cell)) return;
            var chunk = new Vector3Int(cell.x / Chunk.Size, cell.y / Chunk.Size, cell.z / Chunk.Size);
            terrain?.Add(chunk);
            water?.Add(chunk);
        }

        private void OnDestroy()
        {
            if (World != null)
            {
                World.CellChanged -= OnCellChanged;
                World.LiquidChanged -= OnLiquidChanged;
            }
            mesher?.Dispose();
            waterMesher?.Dispose();
            if (waterMaterial != null) Destroy(waterMaterial);
            if (material != null)
            {
                Destroy(material.GetTexture("_Blocks"));
                Destroy(material);
            }
        }
    }
}
