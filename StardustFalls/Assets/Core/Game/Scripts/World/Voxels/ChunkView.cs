using Unity.Profiling;
using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>Affichage et collision d'un chunk.</summary>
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

            meshCollider = GetComponent<MeshCollider>();
            // Préparation de collision allégée, car le mesh change souvent.
            meshCollider.cookingOptions = MeshColliderCookingOptions.UseFastMidphase
                                          | MeshColliderCookingOptions.WeldColocatedVertices;
        }

        public void Rebuild(ChunkMesher mesher)
        {
            mesher.Build(world, coord, mesh);

            using var scope = ColliderMarker.Auto();
            meshCollider.sharedMesh = null; // force la mise à jour de la collision
            if (mesh.vertexCount > 0) meshCollider.sharedMesh = mesh;
        }

        private void OnDestroy() => Destroy(mesh);
    }
}
