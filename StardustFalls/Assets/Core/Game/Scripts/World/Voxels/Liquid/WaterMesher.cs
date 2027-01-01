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
    /// <summary>
    /// Construit le mesh de l'eau d'un chunk, avec Burst. Chaque cellule d'eau devient une boîte
    /// qui remplit l'espace libre de la cellule jusqu'à son niveau. Seules les faces visibles sont créées :
    /// le dessus, et sur les côtés la partie qui dépasse de l'eau voisine.
    /// </summary>
    public sealed class WaterMesher : IDisposable
    {
        private const int Padded = Chunk.Size + 2; // le chunk plus une cellule de bordure

        private static readonly ProfilerMarker Marker = new("Voxels.BuildWater");

        private NativeArray<Voxel> cells = new(Padded * Padded * Padded, Allocator.Persistent);
        private NativeList<WaterVertex> vertices = new(2048, Allocator.Persistent);
        private NativeList<int> indices = new(3072, Allocator.Persistent);

        [StructLayout(LayoutKind.Sequential)]
        private struct WaterVertex
        {
            public float3 position;
            public float3 normal;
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
            new WaterJob { Cells = cells, Vertices = vertices, Indices = indices }.Run();
            Upload(mesh);
        }

        private void Upload(Mesh mesh)
        {
            mesh.Clear();
            if (vertices.Length == 0) return;

            mesh.SetVertexBufferParams(vertices.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3));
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
            vertices.Dispose();
            indices.Dispose();
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct WaterJob : IJob
        {
            [ReadOnly] public NativeArray<Voxel> Cells;
            public NativeList<WaterVertex> Vertices;
            public NativeList<int> Indices;

            public void Execute()
            {
                for (int y = 0; y < Chunk.Size; y++)
                for (int z = 0; z < Chunk.Size; z++)
                for (int x = 0; x < Chunk.Size; x++)
                {
                    var local = new int3(x, y, z);
                    Voxel v = Cell(local);
                    if (Liquid.Level(v.liquid) > 0) AddWater(local, v);
                }
            }

            private Voxel Cell(int3 c) =>
                Cells[c.x + 1 + (c.z + 1) * Padded + (c.y + 1) * Padded * Padded];

            private void AddWater(int3 local, Voxel v)
            {
                Liquid.FreeSpace(v, out int floor, out int ceiling);
                int capacity = ceiling - floor;
                if (capacity <= 0) return;

                int level = math.min(Liquid.Level(v.liquid), capacity);
                int top = floor + level; // en huitièmes de la cellule
                Liquid.HorizontalExtent(v, out int minXh, out int maxXh, out int minZh, out int maxZh);

                float x0 = minXh * 0.5f, x1 = maxXh * 0.5f, z0 = minZh * 0.5f, z1 = maxZh * 0.5f;
                float y1 = top / (float)Liquid.Layers;
                float3 o = new float3(local.x, local.y, local.z);

                // Le dessus. Caché si l'eau continue juste au-dessus, ou si un bloc la recouvre.
                Voxel above = Cell(local + new int3(0, 1, 0));
                Liquid.FreeSpace(above, out int aboveFloor, out int aboveCeiling);
                bool aboveClosed = aboveCeiling <= aboveFloor;
                bool aboveWet = !aboveClosed && aboveFloor == 0 && Liquid.Level(above.liquid) > 0;
                if (top < Liquid.Layers || (!aboveClosed && !aboveWet))
                    AddQuad(o + new float3(x0, y1, z0), o + new float3(x0, y1, z1),
                            o + new float3(x1, y1, z1), o + new float3(x1, y1, z0), new float3(0, 1, 0));

                AddSide(local, v, o, floor, top, 0, 1, x1, x0, z0, z1, maxXh == 2);
                AddSide(local, v, o, floor, top, 0, -1, x1, x0, z0, z1, minXh == 0);
                AddSide(local, v, o, floor, top, 2, 1, x1, x0, z0, z1, maxZh == 2);
                AddSide(local, v, o, floor, top, 2, -1, x1, x0, z0, z1, minZh == 0);
            }

            // Un côté : seulement la partie qui dépasse de l'eau voisine, et seulement s'il touche le bord de la cellule.
            private void AddSide(int3 local, Voxel v, float3 o, int floor, int top, int axis, int sign,
                                 float x1, float x0, float z0, float z1, bool atBoundary)
            {
                if (!atBoundary) return; // la face est contre une dalle verticale

                int3 offset = axis == 0 ? new int3(sign, 0, 0) : new int3(0, 0, sign);
                Voxel n = Cell(local + offset);
                Liquid.FreeSpace(n, out int nFloor, out int nCeiling);
                if (nCeiling <= nFloor || !Liquid.SideOpen(n, axis, -sign)) return; // un bloc ferme ce côté

                int nTop = nFloor + math.min(Liquid.Level(n.liquid), nCeiling - nFloor);
                if (nTop >= top) return; // l'eau voisine est au moins aussi haute : face cachée

                float yb = math.max(floor, nTop) / (float)Liquid.Layers;
                float yt = top / (float)Liquid.Layers;

                if (axis == 0 && sign > 0)
                    AddQuad(o + new float3(x1, yb, z0), o + new float3(x1, yt, z0),
                            o + new float3(x1, yt, z1), o + new float3(x1, yb, z1), new float3(1, 0, 0));
                else if (axis == 0)
                    AddQuad(o + new float3(x0, yb, z1), o + new float3(x0, yt, z1),
                            o + new float3(x0, yt, z0), o + new float3(x0, yb, z0), new float3(-1, 0, 0));
                else if (sign > 0)
                    AddQuad(o + new float3(x1, yb, z1), o + new float3(x1, yt, z1),
                            o + new float3(x0, yt, z1), o + new float3(x0, yb, z1), new float3(0, 0, 1));
                else
                    AddQuad(o + new float3(x0, yb, z0), o + new float3(x0, yt, z0),
                            o + new float3(x1, yt, z0), o + new float3(x1, yb, z0), new float3(0, 0, -1));
            }

            private void AddQuad(float3 a, float3 b, float3 c, float3 d, float3 normal)
            {
                int start = Vertices.Length;
                Vertices.Add(new WaterVertex { position = a, normal = normal });
                Vertices.Add(new WaterVertex { position = b, normal = normal });
                Vertices.Add(new WaterVertex { position = c, normal = normal });
                Vertices.Add(new WaterVertex { position = d, normal = normal });
                Indices.Add(start); Indices.Add(start + 1); Indices.Add(start + 2);
                Indices.Add(start); Indices.Add(start + 2); Indices.Add(start + 3);
            }
        }
    }
}
