using System;
using System.Runtime.InteropServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace StardustFalls.Voxels
{
    /// <summary>Construit les meshes de chunks avec Burst, sans allocation à chaque édition.</summary>
    public sealed class ChunkMesher : IDisposable
    {
        private const int Padded = Chunk.Size + 2; // le chunk plus une cellule de bordure
        private const int MaxBlockId = 1024;

        private static readonly ProfilerMarker Marker = new("Voxels.BuildMesh");

        private NativeArray<Voxel> cells = new(Padded * Padded * Padded, Allocator.Persistent);
        private NativeArray<int> layers = new(MaxBlockId, Allocator.Persistent);
        private NativeList<Vertex> vertices = new(8192, Allocator.Persistent);
        private NativeList<int> indices = new(12288, Allocator.Persistent);

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            public float3 position, normal, uv;
        }

        public ChunkMesher(BlockDatabase database)
        {
            for (int id = 0; id < MaxBlockId; id++)
                layers[id] = database.Layer((ushort)id, 0);
        }

        public void Build(VoxelWorld world, Vector3Int chunkCoord, Mesh mesh)
        {
            using var scope = Marker.Auto();
            Vector3Int origin = chunkCoord * Chunk.Size - Vector3Int.one;

            int index = 0;
            for (int y = 0; y < Padded; y++)
            for (int z = 0; z < Padded; z++)
            for (int x = 0; x < Padded; x++)
                cells[index++] = world.Get(origin + new Vector3Int(x, y, z));

            vertices.Clear();
            indices.Clear();
            new MeshJob { Cells = cells, Layers = layers, Vertices = vertices, Indices = indices }.Run();
            Upload(mesh);
        }

        private void Upload(Mesh mesh)
        {
            mesh.Clear();
            if (vertices.Length == 0) return;

            mesh.SetVertexBufferParams(vertices.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3));
            mesh.SetVertexBufferData(vertices.AsArray(), 0, 0, vertices.Length);
            mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt32);
            mesh.SetIndexBufferData(indices.AsArray(), 0, 0, indices.Length);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices.Length));
            mesh.RecalculateBounds();
        }

        public void Dispose()
        {
            cells.Dispose();
            layers.Dispose();
            vertices.Dispose();
            indices.Dispose();
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct MeshJob : IJob
        {
            [ReadOnly] public NativeArray<Voxel> Cells;
            [ReadOnly] public NativeArray<int> Layers;
            public NativeList<Vertex> Vertices;
            public NativeList<int> Indices;

            public void Execute()
            {
                for (int y = 0; y < Chunk.Size; y++)
                for (int z = 0; z < Chunk.Size; z++)
                for (int x = 0; x < Chunk.Size; x++)
                {
                    var local = new int3(x, y, z);
                    Voxel voxel = Cell(local);
                    if (voxel.IsEmpty || Buried(local)) continue;

                    for (int part = 0; part < voxel.PartCount; part++)
                        if (voxel.Part(part) != BlockId.Air)
                            AddPart(local, voxel.shape, part, voxel.Part(part));
                }
            }

            private Voxel Cell(int3 c) =>
                Cells[c.x + 1 + (c.z + 1) * Padded + (c.y + 1) * Padded * Padded];

            private bool IsFull(int3 c)
            {
                Voxel v = Cell(c);
                return v.shape == CellShape.Full && !v.IsEmpty;
            }

            // Raccourci : un bloc entier entouré de blocs entiers n'a aucune face visible.
            private bool Buried(int3 c) =>
                IsFull(c)
                && IsFull(c + new int3(1, 0, 0)) && IsFull(c - new int3(1, 0, 0))
                && IsFull(c + new int3(0, 1, 0)) && IsFull(c - new int3(0, 1, 0))
                && IsFull(c + new int3(0, 0, 1)) && IsFull(c - new int3(0, 0, 1));

            private void AddPart(int3 local, CellShape shape, int part, ushort id)
            {
                float3 min = 0f, size = 1f;
                if (shape != CellShape.Full)
                {
                    int axis = (int)shape - 1;
                    size[axis] = 0.5f;
                    min[axis] = part * 0.5f;
                }

                for (int face = 0; face < 6; face++)
                {
                    int3 dir = Direction(face);
                    if (Hidden(local, min, size, dir)) continue;

                    int start = Vertices.Length;
                    int layer = Layers[math.min(id, MaxBlockId - 1)] + math.min(face, 2);
                    int4 corners = Corners(face);
                    for (int i = 0; i < 4; i++)
                    {
                        int code = corners[i];
                        float3 p = min + size * new float3(code & 1, (code >> 1) & 1, (code >> 2) & 1);
                        Vertices.Add(new Vertex
                        {
                            position = local + p,
                            normal = dir,
                            uv = new float3(Uv(face, p), layer)
                        });
                    }
                    Indices.Add(start); Indices.Add(start + 1); Indices.Add(start + 2);
                    Indices.Add(start); Indices.Add(start + 2); Indices.Add(start + 3);
                }
            }

            private bool Hidden(int3 cell, float3 min, float3 size, int3 dir)
            {
                int axis = dir.x != 0 ? 0 : dir.y != 0 ? 1 : 2;
                int3 first = cell * 2 + (int3)(min * 2f);
                int3 count = (int3)(size * 2f);
                int beyond = dir[axis] > 0 ? first[axis] + count[axis] : first[axis] - 1;
                int a = (axis + 1) % 3, b = (axis + 2) % 3;

                for (int i = 0; i < count[a]; i++)
                for (int j = 0; j < count[b]; j++)
                {
                    int3 o = first;
                    o[axis] = beyond;
                    o[a] += i;
                    o[b] += j;

                    Voxel v = Cell(o >> 1);
                    ushort id = v.shape == CellShape.Full ? v.blockA : v.Part(o[(int)v.shape - 1] & 1);
                    if (id == BlockId.Air) return false;
                }
                return true;
            }

            // Ordre : dessus, dessous, +Z, -Z, +X, -X.
            private static int3 Direction(int face) => face switch
            {
                0 => new int3(0, 1, 0),
                1 => new int3(0, -1, 0),
                2 => new int3(0, 0, 1),
                3 => new int3(0, 0, -1),
                4 => new int3(1, 0, 0),
                _ => new int3(-1, 0, 0)
            };

            // Coins codés x + 2y + 4z, dans le sens horaire vu de l'extérieur.
            private static int4 Corners(int face) => face switch
            {
                0 => new int4(2, 6, 7, 3),
                1 => new int4(0, 1, 5, 4),
                2 => new int4(5, 7, 6, 4),
                3 => new int4(0, 2, 3, 1),
                4 => new int4(1, 3, 7, 5),
                _ => new int4(4, 6, 2, 0)
            };

            private static float2 Uv(int face, float3 p) => face switch
            {
                0 or 1 => new float2(p.x, p.z),
                2 => new float2(1f - p.x, p.y),
                3 => new float2(p.x, p.y),
                4 => new float2(p.z, p.y),
                _ => new float2(1f - p.z, p.y)
            };
        }
    }
}
