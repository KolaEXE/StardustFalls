using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>Full = bloc entier ; Split = cellule coupée en deux selon un axe.</summary>
    public enum CellShape : byte { Full = 0, SplitX = 1, SplitY = 2, SplitZ = 3 }

    /// <summary>Une cellule de 1 x 1 x 1 m.</summary>
    public struct Voxel
    {
        public ushort blockA; // bloc entier, ou moitié basse (côté négatif)
        public ushort blockB; // moitié haute (côté positif)
        public CellShape shape;
        public byte liquid;   // plus tard : 0 = sec, 8 = plein

        public bool IsEmpty => blockA == BlockId.Air && blockB == BlockId.Air;
        public int PartCount => shape == CellShape.Full ? 1 : 2;
        public ushort Part(int part) => part == 0 ? blockA : blockB;

        /// <summary>Boîte occupée par une partie, en unités de cellule.</summary>
        public static void GetBox(CellShape shape, int part, out Vector3 min, out Vector3 size)
        {
            min = Vector3.zero;
            size = Vector3.one;
            if (shape == CellShape.Full) return;

            int axis = (int)shape - 1;
            size[axis] = 0.5f;
            min[axis] = part * 0.5f;
        }
    }

    // Mêmes valeurs que les assets.
    public static class BlockId
    {
        public const ushort Air = 0;
        public const ushort Dirt = 1;
        public const ushort Grass = 2;
        public const ushort Stone = 3;
    }
}
