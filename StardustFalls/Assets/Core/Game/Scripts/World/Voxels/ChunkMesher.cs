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
    /// Transforme les données d'un chunk en mesh, avec Burst et sans allocation à chaque édition.
    /// Pour chaque face visible, il calcule aussi l'occlusion ambiante et les arêtes saillantes
    /// que le shader utilise pour le rendu (voir VoxelTerrain.shader).
    /// </summary>
    public sealed class ChunkMesher : IDisposable
    {
        private const int Padded = Chunk.Size + 2; // le chunk plus une cellule de bordure, pour voir les voisins
        private const int MaxBlockId = BlockDatabase.MaxId; // taille de la table couche-par-bloc

        private static readonly ProfilerMarker Marker = new("Voxels.BuildMesh");

        private NativeArray<Voxel> cells = new(Padded * Padded * Padded, Allocator.Persistent);
        private NativeArray<int> layers = new(MaxBlockId, Allocator.Persistent);
        private NativeList<Vertex> vertices = new(8192, Allocator.Persistent);
        private NativeList<int> indices = new(12288, Allocator.Persistent);

        // Un sommet. L'ordre des champs doit suivre celui des attributs déclarés dans Upload().
        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            public float3 position;
            public float3 normal;
            public Color32 color;  // r = occlusion (0 à 255), g = arêtes saillantes (4 bits)
            public float3 uv;      // xy = position sur la cellule en mètres, z = couche de texture
            public half4 bounds;   // étendue de la face en uv : u0, v0, u1, v1
        }

        public ChunkMesher(BlockDatabase database)
        {
            for (int id = 0; id < MaxBlockId; id++)
                layers[id] = database.Layer((ushort)id, 0);
        }

        /// <summary>Copie le chunk et sa bordure, construit le mesh avec Burst, puis l'envoie au GPU.</summary>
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
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 4));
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

            // Le bloc présent dans un huitième de cellule (coordonnées doublées).
            private ushort OctantId(int3 o)
            {
                Voxel v = Cell(o >> 1);
                return v.shape == CellShape.Full ? v.blockA : v.Part(o[(int)v.shape - 1] & 1);
            }

            private bool Solid(int3 o) => OctantId(o) != BlockId.Air;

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

                // La même boîte en huitièmes de cellule : c'est la précision de nos formes.
                int3 first = local * 2 + (int3)(min * 2f);
                int3 count = (int3)(size * 2f);

                for (int face = 0; face < 6; face++)
                {
                    int3 dir = Direction(face);
                    if (Hidden(first, count, dir)) continue;

                    int n = dir.x != 0 ? 0 : dir.y != 0 ? 1 : 2;
                    FaceAxes(face, out int ta, out int su, out int tb, out int sv);

                    // Étendue de la face dans l'espace uv, pour mesurer la distance aux arêtes.
                    float2 uRange = Range(min[ta], size[ta], su);
                    float2 vRange = Range(min[tb], size[tb], sv);
                    var bounds = new half4(new float4(uRange.x, vRange.x, uRange.y, vRange.y));

                    // Bit 0 : arête u0, bit 1 : v0, bit 2 : u1, bit 3 : v1.
                    int mask = (ConvexEdge(first, count, n, dir[n], ta, -su, tb) ? 1 : 0)
                             | (ConvexEdge(first, count, n, dir[n], tb, -sv, ta) ? 2 : 0)
                             | (ConvexEdge(first, count, n, dir[n], ta, su, tb) ? 4 : 0)
                             | (ConvexEdge(first, count, n, dir[n], tb, sv, ta) ? 8 : 0);

                    int start = Vertices.Length;
                    int layer = Layers[math.min(id, MaxBlockId - 1)] + math.min(face, 2);
                    int4 corners = Corners(face);
                    int4 ao = 0;

                    for (int i = 0; i < 4; i++)
                    {
                        int code = corners[i];
                        int3 bits = new int3(code & 1, (code >> 1) & 1, (code >> 2) & 1);
                        float3 p = min + size * (float3)bits;
                        int3 corner = first + bits * count; // le sommet, en huitièmes

                        ao[i] = Occlusion(corner, n, dir[n], ta, bits[ta], tb, bits[tb]);
                        Vertices.Add(new Vertex
                        {
                            position = local + p,
                            normal = dir,
                            color = new Color32((byte)(ao[i] * 85), (byte)mask, 0, 255),
                            uv = new float3(Uv(face, p), layer),
                            bounds = bounds
                        });
                    }

                    // On coupe le quad selon la diagonale qui évite les dégradés bancals.
                    if (ao[0] + ao[2] > ao[1] + ao[3])
                    {
                        Indices.Add(start + 1); Indices.Add(start + 2); Indices.Add(start + 3);
                        Indices.Add(start + 1); Indices.Add(start + 3); Indices.Add(start);
                    }
                    else
                    {
                        Indices.Add(start); Indices.Add(start + 1); Indices.Add(start + 2);
                        Indices.Add(start); Indices.Add(start + 2); Indices.Add(start + 3);
                    }
                }
            }

            // Cachée si tous les huitièmes de cellule collés à la face sont pleins.
            private bool Hidden(int3 first, int3 count, int3 dir)
            {
                int axis = dir.x != 0 ? 0 : dir.y != 0 ? 1 : 2;
                int beyond = dir[axis] > 0 ? first[axis] + count[axis] : first[axis] - 1;
                int a = (axis + 1) % 3, b = (axis + 2) % 3;

                for (int i = 0; i < count[a]; i++)
                for (int j = 0; j < count[b]; j++)
                {
                    int3 o = first;
                    o[axis] = beyond;
                    o[a] += i;
                    o[b] += j;
                    if (!Solid(o)) return false;
                }
                return true;
            }

            // Occlusion ambiante d'un sommet : 0 (très sombre) à 3 (aucune).
            // On regarde les trois huitièmes qui touchent ce sommet, juste devant la face.
            private int Occlusion(int3 p, int n, int sign, int a, int aMax, int b, int bMax)
            {
                int front = sign > 0 ? p[n] : p[n] - 1;
                int aOut = aMax == 1 ? p[a] : p[a] - 1, aIn = aMax == 1 ? p[a] - 1 : p[a];
                int bOut = bMax == 1 ? p[b] : p[b] - 1, bIn = bMax == 1 ? p[b] - 1 : p[b];

                bool side1 = Solid(Octant(n, front, a, aOut, b, bIn));
                bool side2 = Solid(Octant(n, front, a, aIn, b, bOut));
                bool diagonal = Solid(Octant(n, front, a, aOut, b, bOut));

                if (side1 && side2) return 0;
                return 3 - (side1 ? 1 : 0) - (side2 ? 1 : 0) - (diagonal ? 1 : 0);
            }

            private static int3 Octant(int n, int nv, int a, int av, int b, int bv)
            {
                int3 o = 0;
                o[n] = nv; o[a] = av; o[b] = bv;
                return o;
            }

            // Une arête est saillante si le bloc s'arrête là (rien dans le prolongement de la face)
            // et que rien ne la recouvre (rien devant). Sert au liseré et au biseau.
            private bool ConvexEdge(int3 first, int3 count, int n, int sign, int a, int outward, int b)
            {
                int inner = sign > 0 ? first[n] + count[n] - 1 : first[n];
                int front = sign > 0 ? inner + 1 : inner - 1;
                int across = outward > 0 ? first[a] + count[a] : first[a] - 1;

                for (int j = 0; j < count[b]; j++)
                {
                    int3 oInner = first, oFront = first;
                    oInner[n] = inner; oFront[n] = front;
                    oInner[a] = across; oFront[a] = across;
                    oInner[b] = first[b] + j; oFront[b] = first[b] + j;
                    if (Solid(oInner) || Solid(oFront)) return false;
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

            // Pour chaque face : les axes (x = 0, y = 1, z = 2) qui portent u et v, et leur sens.
            // Doit rester cohérent avec Uv() et avec FaceAxes() du shader.
            private static void FaceAxes(int face, out int ta, out int su, out int tb, out int sv)
            {
                ta = face >= 4 ? 2 : 0; su = face == 2 || face == 5 ? -1 : 1;
                tb = face < 2 ? 2 : 1;  sv = 1;
            }

            private static float2 Range(float min, float size, int sign) =>
                sign > 0 ? new float2(min, min + size) : new float2(1f - (min + size), 1f - min);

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
