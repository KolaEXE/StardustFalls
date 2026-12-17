namespace StardustFalls.Voxels
{
    /// <summary>Données d'un chunk de 16x16x16 cellules. Aucun GameObject ici.</summary>
    public sealed class Chunk
    {
        public const int Size = 16;
        private readonly Voxel[] voxels = new Voxel[Size * Size * Size];

        private static int Index(int x, int y, int z) => x + z * Size + y * Size * Size;

        public Voxel Get(int x, int y, int z) => voxels[Index(x, y, z)];
        public void Set(int x, int y, int z, Voxel v) => voxels[Index(x, y, z)] = v;
    }
}
