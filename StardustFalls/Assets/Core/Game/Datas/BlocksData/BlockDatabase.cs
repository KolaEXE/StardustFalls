using System.Collections.Generic;
using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>Liste des blocs ; assemble leurs textures en un seul Texture2DArray.</summary>
    [CreateAssetMenu(menuName = "DataBase/BlockDatabase")]
    public sealed class BlockDatabase : ScriptableObject
    {
        private const int Pixels = 24;

        [SerializeField] private Shader shader;
        [SerializeField] private BlockData[] blocks;

        private readonly Dictionary<ushort, int> firstLayer = new();

        public bool Contains(ushort id) => firstLayer.ContainsKey(id);

        /// <summary>Couche de la texture. face : 0 = dessus, 1 = dessous, 2 à 5 = côtés.</summary>
        public int Layer(ushort id, int face)
        {
            int first = firstLayer.TryGetValue(id, out int layer) ? layer : 0;
            return first + Mathf.Min(face, 2); // 0 dessus, 1 dessous, 2 côté
        }

        public Material CreateMaterial()
        {
            var array = new Texture2DArray(Pixels, Pixels, blocks.Length * 3, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            firstLayer.Clear();
            for (int i = 0; i < blocks.Length; i++)
            {
                BlockData block = blocks[i];
                if (!firstLayer.TryAdd(block.id, i * 3))
                    Debug.LogError($"Identifiant {block.id} en double : {block.name}", block);

                Fill(array, i * 3, block.top, block);
                Fill(array, i * 3 + 1, block.bottom, block);
                Fill(array, i * 3 + 2, block.side, block);
            }
            array.Apply(true);

            var material = new Material(shader);
            material.SetTexture("_Blocks", array);
            return material;
        }

        private static void Fill(Texture2DArray array, int layer, Texture2D source, BlockData block)
        {
            var pixels = new Color32[Pixels * Pixels];

            if (source != null && source.width == Pixels && source.isReadable)
            {
                // Une image de 24 x 12 est répétée deux fois en hauteur.
                Color32[] src = source.GetPixels32();
                for (int y = 0; y < Pixels; y++)
                for (int x = 0; x < Pixels; x++)
                    pixels[y * Pixels + x] = src[(y % source.height) * Pixels + x];
            }
            else
            {
                if (source != null)
                    Debug.LogWarning($"{source.name} : 24 px de large et Read/Write requis.", source);

                var random = new System.Random(block.id * 3 + layer);
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color c = block.placeholderColor * (0.85f + 0.3f * (float)random.NextDouble());
                    c.a = 1f;
                    pixels[i] = c;
                }
            }

            array.SetPixels32(pixels, layer, 0);
        }
    }
}