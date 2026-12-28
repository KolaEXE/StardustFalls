using System;
using System.Collections.Generic;
using StardustFalls.Voxels;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StardustFalls.Map
{
    /// <summary>
    /// L'image vue de dessus de la parcelle : 2 pixels par cellule, pour montrer les demi-blocs.
    /// Seules les colonnes modifiées sont recalculées.
    /// </summary>
    public sealed class WorldMap : IDisposable
    {
        public const int PixelsPerCell = 2;

        private readonly VoxelWorld world;
        private readonly Color32[] blockColors = new Color32[BlockDatabase.MaxId];
        private readonly ushort[] tops;   // bloc visible dans chaque colonne
        private readonly int[] heights;   // en demi-cellules, 0 = vide
        private readonly Color32[] pixels;
        private readonly int width, depth, maxHeight;
        private bool dirty;

        public Texture2D Texture { get; }

        public WorldMap(VoxelWorld world, IReadOnlyList<BlockData> blocks)
        {
            this.world = world;
            Vector3Int size = world.SizeInCells;
            width = size.x * PixelsPerCell;
            depth = size.z * PixelsPerCell;
            maxHeight = size.y * PixelsPerCell;

            tops = new ushort[width * depth];
            heights = new int[width * depth];
            pixels = new Color32[width * depth];
            foreach (BlockData block in blocks) blockColors[block.id] = ColorOf(block);

            // linear : les couleurs passent telles quelles dans le shader de la carte.
            Texture = new Texture2D(width, depth, TextureFormat.RGBA32, false, true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            world.CellChanged += OnCellChanged;
            RefreshAll();
        }

        public void RefreshAll()
        {
            for (int z = 0; z < depth; z++)
            for (int x = 0; x < width; x++)
                Sample(x, z);

            for (int z = 0; z < depth; z++)
            for (int x = 0; x < width; x++)
                Shade(x, z);
        }

        /// <summary>Envoie l'image au GPU si elle a changé.</summary>
        public void Upload()
        {
            if (!dirty) return;
            dirty = false;
            Texture.SetPixels32(pixels);
            Texture.Apply(false);
        }

        private void OnCellChanged(Vector3Int cell)
        {
            int x0 = cell.x * PixelsPerCell, z0 = cell.z * PixelsPerCell;

            for (int z = z0; z < z0 + PixelsPerCell; z++)
            for (int x = x0; x < x0 + PixelsPerCell; x++)
                Sample(x, z);

            // La rangée au sud est aussi ombrée d'après la colonne modifiée.
            for (int z = Mathf.Max(0, z0 - 1); z < z0 + PixelsPerCell; z++)
            for (int x = x0; x < x0 + PixelsPerCell; x++)
                Shade(x, z);
        }

        // Descend la colonne jusqu'au premier demi-bloc plein.
        private void Sample(int x, int z)
        {
            int i = x + z * width;
            for (int h = maxHeight - 1; h >= 0; h--)
            {
                Voxel v = world.Get(new Vector3Int(x / 2, h / 2, z / 2));
                if (v.IsEmpty)
                {
                    h &= ~1; // saute toute la cellule
                    continue;
                }

                int axisBit = v.shape == CellShape.SplitX ? x : v.shape == CellShape.SplitY ? h : z;
                ushort id = v.shape == CellShape.Full ? v.blockA : v.Part(axisBit & 1);
                if (id == BlockId.Air) continue;

                tops[i] = id;
                heights[i] = h + 1;
                return;
            }
            tops[i] = BlockId.Air;
            heights[i] = 0;
        }

        // Ombrage à la Minecraft : plus clair si plus haut que le voisin nord, plus sombre si plus bas.
        private void Shade(int x, int z)
        {
            int i = x + z * width;
            int h = heights[i];
            dirty = true;

            if (h == 0)
            {
                pixels[i] = default;
                return;
            }

            float light = Mathf.Lerp(0.8f, 1.1f, h / (float)maxHeight);
            if (z + 1 < depth)
            {
                int north = heights[i + width];
                if (h > north) light *= 1.2f;
                else if (h < north) light *= 0.78f;
            }

            Color32 c = blockColors[tops[i]];
            pixels[i] = new Color32(Scale(c.r, light), Scale(c.g, light), Scale(c.b, light), 255);
        }

        private static byte Scale(byte value, float factor) => (byte)Mathf.Min(255f, value * factor);

        // Couleur moyenne du dessus, ou couleur de remplacement.
        private static Color32 ColorOf(BlockData block)
        {
            Texture2D top = block.top;
            if (top == null || !top.isReadable) return block.placeholderColor;

            Color32[] source = top.GetPixels32();
            int r = 0, g = 0, b = 0;
            foreach (Color32 c in source)
            {
                r += c.r;
                g += c.g;
                b += c.b;
            }
            int n = source.Length;
            return new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
        }

        public void Dispose()
        {
            world.CellChanged -= OnCellChanged;
            Object.Destroy(Texture);
        }
    }
}
