namespace StardustFalls.Voxels
{
    /// <summary>Les données d'un cube de 16 x 16 x 16 cellules. Aucun objet Unity ici.</summary>
    public sealed class Chunk
    {
        public const int Size = 16;
        private readonly Voxel[] voxels = new Voxel[Size * Size * Size];

        private static int Index(int x, int y, int z) => x + z * Size + y * Size * Size;

        public Voxel Get(int x, int y, int z) => voxels[Index(x, y, z)];
        public void Set(int x, int y, int z, Voxel v) => voxels[Index(x, y, z)] = v;
    }
}
