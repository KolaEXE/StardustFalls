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
        private Mesh waterMesh;
        private MeshCollider meshCollider;
        private VoxelWorld world;
        private Vector3Int coord;

        public void Init(VoxelWorld voxelWorld, Vector3Int chunkCoord, Material material, Material waterMaterial)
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

            // L'eau a son propre mesh, transparent, sans collision : on la traverse.
            if (waterMaterial == null) return;
            var waterObject = new GameObject("Water");
            waterObject.transform.SetParent(transform, false);
            waterMesh = new Mesh { name = $"Water {coord}" };
            waterMesh.MarkDynamic();
            waterObject.AddComponent<MeshFilter>().sharedMesh = waterMesh;
            var waterRenderer = waterObject.AddComponent<MeshRenderer>();
            waterRenderer.sharedMaterial = waterMaterial;
            waterRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            waterRenderer.receiveShadows = false;
        }

        /// <summary>Reconstruit seulement le mesh de l'eau.</summary>
        public void RebuildWater(WaterMesher mesher)
        {
            if (waterMesh != null) mesher.Build(world, coord, waterMesh);
        }

        /// <summary>Reconstruit le mesh depuis les données, puis la collision.</summary>
        public void Rebuild(ChunkMesher mesher)
        {
            mesher.Build(world, coord, mesh);

            using var scope = ColliderMarker.Auto();
            meshCollider.sharedMesh = null; // force Unity à recalculer la collision
            if (mesh.vertexCount > 0) meshCollider.sharedMesh = mesh;
        }

        private void OnDestroy()
        {
            Destroy(mesh);
            if (waterMesh != null) Destroy(waterMesh);
        }
    }
}
