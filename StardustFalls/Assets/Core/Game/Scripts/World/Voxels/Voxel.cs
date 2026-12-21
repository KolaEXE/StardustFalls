using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>Forme d'une cellule : bloc entier, ou coupée en deux moitiés selon un axe.</summary>
    public enum CellShape : byte { Full = 0, SplitX = 1, SplitY = 2, SplitZ = 3 }

    /// <summary>
    /// Une cellule de 1 x 1 x 1 m. Si elle est coupée, blockA est la moitié du côté négatif
    /// de l'axe (basse, gauche, arrière) et blockB celle du côté positif.
    /// </summary>
    public struct Voxel
    {
        public ushort blockA;
        public ushort blockB;
        public CellShape shape;
        public byte liquid; // réservé aux liquides : 0 = sec, 8 = plein

        public bool IsEmpty => blockA == BlockId.Air && blockB == BlockId.Air;
        public int PartCount => shape == CellShape.Full ? 1 : 2;
        public ushort Part(int part) => part == 0 ? blockA : blockB;

        /// <summary>Boîte occupée par une partie, en unités de cellule (0 à 1).</summary>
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

    /// <summary>
    /// Seul identifiant fixe : l'air. Les autres blocs sont retrouvés par leur clé texte
    /// (voir BlockDatabase), jamais par un numéro écrit dans le code.
    /// </summary>
    public static class BlockId
    {
        public const ushort Air = 0;
    }
}
