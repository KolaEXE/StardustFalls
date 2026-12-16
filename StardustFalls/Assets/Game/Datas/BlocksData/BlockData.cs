using UnityEngine;

namespace StardustFalls.Voxels
{
    [CreateAssetMenu(menuName = "Data/New Bloc")]
    public sealed class BlockData : ScriptableObject
    {
        [Min(1)] public ushort id = 1; // unique, ne plus le changer (sauvegardes)
        public Texture2D top;          // 24 x 24
        public Texture2D side;         // 24 x 12
        public Texture2D bottom;       // 24 x 24
        public Color placeholderColor = Color.gray; // si une texture manque
    }
}
