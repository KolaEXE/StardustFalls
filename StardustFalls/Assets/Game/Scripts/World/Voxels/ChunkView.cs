using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>Affichage et collision d'un chunk.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public sealed class ChunkView : MonoBehaviour
    {
        private Mesh mesh;
        private MeshCollider meshCollider;
        private VoxelWorld world;
        private Vector3Int coord;
        private BlockDatabase database;

        public void Init(VoxelWorld voxelWorld, BlockDatabase blocks, Vector3Int chunkCoord, Material material)
        {
            database = blocks;
            world = voxelWorld;
            coord = chunkCoord;
            mesh = new Mesh { name = $"Chunk {coord}" };
            GetComponent<MeshFilter>().sharedMesh = mesh;
            GetComponent<MeshRenderer>().sharedMaterial = material;
            meshCollider = GetComponent<MeshCollider>();
        }

        public void Rebuild()
        {
            ChunkMesher.Build(world, database, coord, mesh);
            meshCollider.sharedMesh = null; // force la mise à jour de la collision
            if (mesh.vertexCount > 0) meshCollider.sharedMesh = mesh;
        }

        private void OnDestroy() => Destroy(mesh);
    }
}
