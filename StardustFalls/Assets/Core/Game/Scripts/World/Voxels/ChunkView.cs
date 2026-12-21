using Unity.Profiling;
using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>L'affichage et la collision d'un chunk : un mesh, un renderer, un collider.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public sealed class ChunkView : MonoBehaviour
    {
        private static readonly ProfilerMarker ColliderMarker = new("Voxels.Collider");

        private Mesh mesh;
        private MeshCollider meshCollider;
        private VoxelWorld world;
        private Vector3Int coord;

        public void Init(VoxelWorld voxelWorld, Vector3Int chunkCoord, Material material)
        {
            world = voxelWorld;
            coord = chunkCoord;
            mesh = new Mesh { name = $"Chunk {coord}" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            GetComponent<MeshRenderer>().sharedMaterial = material;

            // Préparation de collision allégée : le mesh change souvent.
            meshCollider = GetComponent<MeshCollider>();
            meshCollider.cookingOptions = MeshColliderCookingOptions.UseFastMidphase
                                          | MeshColliderCookingOptions.WeldColocatedVertices;
        }

        /// <summary>Reconstruit le mesh depuis les données, puis la collision.</summary>
        public void Rebuild(ChunkMesher mesher)
        {
            mesher.Build(world, coord, mesh);

            using var scope = ColliderMarker.Auto();
            meshCollider.sharedMesh = null; // force Unity à recalculer la collision
            if (mesh.vertexCount > 0) meshCollider.sharedMesh = mesh;
        }

        private void OnDestroy() => Destroy(mesh);
    }
}
