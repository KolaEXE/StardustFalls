namespace StardustFalls.Voxels
{
    /// <summary>Une cellule : une dalle de 1 x 0,5 x 1 m.</summary>
    public struct Voxel
    {
        public ushort blockId;
        public byte state;   // plus tard : rotation, forme
        public byte liquid;  // plus tard : 0 = sec, 8 = plein

        public bool IsSolid => blockId != BlockId.Air;
    }

    // Identifiants utilisés par le terrain de test (mêmes valeurs que les assets).
    public static class BlockId
    {
        public const ushort Air = 0;
        public const ushort Grass = 1;
        public const ushort Dirt = 2;
        public const ushort Stone = 3;
    }
}
