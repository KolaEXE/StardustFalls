using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>Un changement d'eau dans une cellule, envoyé aux clients.</summary>
    public readonly struct LiquidChange
    {
        public readonly Vector3Int Cell;
        public readonly byte Liquid;

        public LiquidChange(Vector3Int cell, byte liquid)
        {
            Cell = cell;
            Liquid = liquid;
        }
    }

    /// <summary>
    /// Les règles de l'eau. Le niveau d'une cellule va de 0 à 8 « couches » : une couche fait 1/8 m,
    /// soit 3 pixels sur une texture de 24 pixels par mètre. Le bit 7 marque une source (lac, océan),
    /// qui ne se vide jamais.
    /// L'eau occupe l'espace libre de la cellule : au-dessus d'une dalle basse, sous une dalle haute,
    /// ou à côté d'une dalle verticale. Le niveau est compté depuis le plancher de cet espace.
    /// </summary>
    public static class Liquid
    {
        public const int Layers = 8;
        public const byte SourceFlag = 0x80;
        private const byte LevelMask = 0x0F;

        public static int Level(byte liquid) => liquid & LevelMask;
        public static bool IsSource(byte liquid) => (liquid & SourceFlag) != 0;
        public static byte Make(int level, bool source) => (byte)(level | (source ? SourceFlag : 0));

        /// <summary>
        /// L'espace libre d'une cellule en huitièmes de hauteur : plancher et plafond (0 à 8).
        /// Une cellule pleine a un plafond égal au plancher.
        /// </summary>
        public static void FreeSpace(in Voxel v, out int floor, out int ceiling)
        {
            floor = 0;
            ceiling = Layers;
            if (v.IsEmpty) return;
            if (v.shape == CellShape.Full) { ceiling = 0; return; }

            bool a = v.blockA != BlockId.Air, b = v.blockB != BlockId.Air;
            if (a && b) { ceiling = 0; return; }
            if (v.shape == CellShape.SplitY)
            {
                if (a) floor = Layers / 2;   // dalle basse : l'eau est posée dessus
                else ceiling = Layers / 2;   // dalle haute : l'eau est dessous
            }
            // Dalle verticale : toute la hauteur reste libre.
        }

        /// <summary>Combien de couches la cellule peut contenir.</summary>
        public static int Capacity(in Voxel v)
        {
            FreeSpace(v, out int floor, out int ceiling);
            return ceiling - floor;
        }

        /// <summary>L'eau peut-elle passer par la face de ce côté ? axis : 0 = X, 2 = Z ; sign : -1 ou +1.</summary>
        public static bool SideOpen(in Voxel v, int axis, int sign)
        {
            if (Capacity(v) <= 0) return false;
            if (v.IsEmpty || v.shape == CellShape.Full || v.shape == CellShape.SplitY) return true;

            // Dalle verticale : la face du côté plein est fermée.
            int splitAxis = (int)v.shape == 1 ? 0 : 2;
            if (splitAxis != axis) return true;
            bool lowSolid = v.blockA != BlockId.Air;
            return lowSolid ? sign > 0 : sign < 0;
        }

        public static bool TopOpen(in Voxel v)
        {
            FreeSpace(v, out int floor, out int ceiling);
            return ceiling > floor && ceiling == Layers;
        }

        public static bool BottomOpen(in Voxel v)
        {
            FreeSpace(v, out int floor, out int ceiling);
            return ceiling > floor && floor == 0;
        }

        /// <summary>Largeur libre de la cellule, en demi-mètres (0 à 2) : réduite à côté d'une dalle verticale.</summary>
        public static void HorizontalExtent(in Voxel v, out int minX, out int maxX, out int minZ, out int maxZ)
        {
            minX = 0; maxX = 2; minZ = 0; maxZ = 2;
            if (v.IsEmpty || v.shape == CellShape.Full || v.shape == CellShape.SplitY) return;

            bool lowSolid = v.blockA != BlockId.Air, highSolid = v.blockB != BlockId.Air;
            if (lowSolid == highSolid) return;
            if ((int)v.shape == 1)
            {
                if (lowSolid) minX = 1; else maxX = 1;
            }
            else
            {
                if (lowSolid) minZ = 1; else maxZ = 1;
            }
        }

        /// <summary>Le niveau d'eau qui tient dans cette cellule (l'eau est écrasée si l'espace disparaît).</summary>
        public static byte Fit(in Voxel v, byte liquid)
        {
            int capacity = Capacity(v);
            if (capacity <= 0) return 0;
            int level = Mathf.Min(Level(liquid), capacity);
            return level == 0 ? (byte)0 : Make(level, IsSource(liquid));
        }
    }
}
