using UnityEngine;
using UnityEngine.Pool;

namespace StardustFalls.Voxels
{
    /// <summary>Transforme les données d'un chunk en mesh (faces visibles uniquement).</summary>
    public static class ChunkMesher
    {
        private static readonly Vector3Int[] Directions =
        {
            Vector3Int.up, Vector3Int.down,
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
            Vector3Int.right, Vector3Int.left
        };

        // 4 coins par face, dans le sens horaire vu de l'extérieur.
        private static readonly Vector3[][] Corners =
        {
            new[] { new Vector3(0,1,0), new Vector3(0,1,1), new Vector3(1,1,1), new Vector3(1,1,0) },
            new[] { new Vector3(0,0,0), new Vector3(1,0,0), new Vector3(1,0,1), new Vector3(0,0,1) },
            new[] { new Vector3(1,0,1), new Vector3(1,1,1), new Vector3(0,1,1), new Vector3(0,0,1) },
            new[] { new Vector3(0,0,0), new Vector3(0,1,0), new Vector3(1,1,0), new Vector3(1,0,0) },
            new[] { new Vector3(1,0,0), new Vector3(1,1,0), new Vector3(1,1,1), new Vector3(1,0,1) },
            new[] { new Vector3(0,0,1), new Vector3(0,1,1), new Vector3(0,1,0), new Vector3(0,0,0) },
        };

        private static readonly Vector2[] Uvs =
            { new(0, 0), new(0, 1), new(1, 1), new(1, 0) };
        private static readonly Vector2[] BottomUvs =
            { new(0, 0), new(1, 0), new(1, 1), new(0, 1) };

        public static void Build(VoxelWorld world, BlockDatabase database, Vector3Int chunkCoord, Mesh mesh)
        {
            // Listes réutilisées via le pool de Unity : aucun champ statique.
            using var v = ListPool<Vector3>.Get(out var vertices);
            using var n = ListPool<Vector3>.Get(out var normals);
            using var u = ListPool<Vector3>.Get(out var uvs);
            using var t = ListPool<int>.Get(out var triangles);

            Vector3Int origin = chunkCoord * Chunk.Size;

            for (int y = 0; y < Chunk.Size; y++)
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
            {
                var local = new Vector3Int(x, y, z);
                Voxel voxel = world.Get(origin + local);
                if (!voxel.IsSolid) continue;

                for (int face = 0; face < 6; face++)
                {
                    if (world.Get(origin + local + Directions[face]).IsSolid) continue;

                    int start = vertices.Count;
                    int layer = database.Layer(voxel.blockId, face);
                    Vector2[] faceUvs = face == 1 ? BottomUvs : Uvs;
                    float vScale = face >= 2 ? 0.5f : 1f; // côté : 24 x 12 pixels
                    for (int i = 0; i < 4; i++)
                    {
                        vertices.Add(Vector3.Scale((Vector3)local + Corners[face][i], VoxelWorld.CellSize));
                        normals.Add(Directions[face]);
                        uvs.Add(new Vector3(faceUvs[i].x, faceUvs[i].y * vScale, layer));
                    }
                    triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                    triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
                }
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }
    }
}
