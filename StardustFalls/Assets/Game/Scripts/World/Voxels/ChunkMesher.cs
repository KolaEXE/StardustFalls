using UnityEngine;
using UnityEngine.Pool;
using IndexFormat = UnityEngine.Rendering.IndexFormat;

namespace StardustFalls.Voxels
{
    /// <summary>Transforme les données d'un chunk en mesh (faces visibles uniquement).</summary>
    public static class ChunkMesher
    {
        // Ordre : dessus, dessous, +Z, -Z, +X, -X.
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

        public static void Build(VoxelWorld world, BlockDatabase database, Vector3Int chunkCoord, Mesh mesh)
        {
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
                if (voxel.IsEmpty) continue;

                for (int part = 0; part < voxel.PartCount; part++)
                {
                    ushort id = voxel.Part(part);
                    if (id == BlockId.Air) continue;
                    Voxel.GetBox(voxel.shape, part, out Vector3 min, out Vector3 size);

                    for (int face = 0; face < 6; face++)
                    {
                        if (Hidden(world, origin + local, min, size, face)) continue;

                        int start = vertices.Count;
                        int layer = database.Layer(id, face);
                        for (int i = 0; i < 4; i++)
                        {
                            Vector3 p = min + Vector3.Scale(Corners[face][i], size);
                            Vector2 uv = Uv(face, p);
                            vertices.Add((Vector3)local + p);
                            normals.Add(Directions[face]);
                            uvs.Add(new Vector3(uv.x, uv.y, layer));
                        }
                        triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                        triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
                    }
                }
            }

            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        // La texture suit la position dans la cellule : une dalle en montre la moitié.
        private static Vector2 Uv(int face, Vector3 p) => face switch
        {
            0 or 1 => new Vector2(p.x, p.z),
            2 => new Vector2(1f - p.x, p.y),
            3 => new Vector2(p.x, p.y),
            4 => new Vector2(p.z, p.y),
            _ => new Vector2(1f - p.z, p.y)
        };

        // Cachée si tous les huitièmes de cellule collés à la face sont pleins.
        private static bool Hidden(VoxelWorld world, Vector3Int cell, Vector3 min, Vector3 size, int face)
        {
            Vector3Int dir = Directions[face];
            int axis = dir.x != 0 ? 0 : dir.y != 0 ? 1 : 2;
            Vector3Int first = cell * 2 + Vector3Int.RoundToInt(min * 2f);
            Vector3Int count = Vector3Int.RoundToInt(size * 2f);
            int beyond = dir[axis] > 0 ? first[axis] + count[axis] : first[axis] - 1;
            int a = (axis + 1) % 3, b = (axis + 2) % 3;

            for (int i = 0; i < count[a]; i++)
            for (int j = 0; j < count[b]; j++)
            {
                Vector3Int o = first;
                o[axis] = beyond;
                o[a] += i;
                o[b] += j;
                if (world.GetOctant(o) == BlockId.Air) return false;
            }
            return true;
        }
    }
}
