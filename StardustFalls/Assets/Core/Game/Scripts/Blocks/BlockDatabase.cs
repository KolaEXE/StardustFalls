using System.Collections.Generic;
using StardustFalls.Content;
using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>
    /// Le registre de tous les blocs : ceux du jeu de base (assets) et ceux des mods.
    /// Donne à chaque bloc un numéro de travail automatique, et assemble toutes les textures dans un
    /// seul Texture2DArray pour dessiner le terrain avec un seul matériau.
    /// </summary>
    [CreateAssetMenu(menuName = "DataBase/BlockDatabase")]
    public sealed class BlockDatabase : ScriptableObject, IBlockRegistry
    {
        /// <summary>Nombre maximal de numéros. 3 couches par bloc : reste sous les 2048 couches d'un tableau.</summary>
        public const int MaxId = 640;

        private const int Pixels = 24;      // largeur et hauteur d'une texture de face

        [SerializeField] private Shader shader;
        [SerializeField] private BlockData[] blocks;

        private readonly List<BlockData> ordered = new();
        private readonly Dictionary<ushort, BlockData> byId = new();
        private readonly Dictionary<string, BlockData> byKey = new();
        private int[] firstLayer = new int[MaxId]; // numéro -> première couche de texture
        private bool initialized;
        private int hash;

        public IReadOnlyList<BlockData> All => ordered;

        /// <summary>Les clés enregistrées, pour les messages d'erreur.</summary>
        public string DescribeKeys()
        {
            Initialize();
            if (ordered.Count == 0) return "(aucun : la liste Blocks de la base de blocs est vide)";
            var keys = new List<string>(ordered.Count);
            foreach (BlockData block in ordered) keys.Add(block.Key);
            return string.Join(", ", keys);
        }

        // Le registre est reconstruit à chaque chargement : rien n'est gardé d'une partie à l'autre.
        private void OnEnable() => Clear();
        private void OnValidate()
        {
            if (Application.isPlaying) return; // pendant le jeu, on garde les mods chargés
            Clear();
            CheckKeys();
        }

        // Dans l'éditeur : signale une clé invalide ou en double dès qu'on modifie la liste.
        private void CheckKeys()
        {
            if (blocks == null) return;
            var seen = new HashSet<string>();
            foreach (BlockData block in blocks)
            {
                if (block == null) continue;
                string key = block.Key;
                if (!ContentKey.IsValid(key)) Debug.LogError($"Clé de bloc invalide « {key} » ({block.name}).", block);
                else if (!seen.Add(key)) Debug.LogError($"Clé de bloc en double : {key} ({block.name}).", block);
            }
        }

        private void Clear()
        {
            ordered.Clear();
            byId.Clear();
            byKey.Clear();
            firstLayer = new int[MaxId];
            initialized = false;
            hash = 0;
        }

        /// <summary>Enregistre les blocs du jeu de base. Sans effet si déjà fait.</summary>
        public void Initialize()
        {
            if (initialized) return;
            initialized = true;

            if (blocks == null) return;
            foreach (BlockData block in blocks)
                if (block != null) Register(block);
        }

        /// <summary>
        /// Ajoute un bloc et lui donne le numéro suivant. Les numéros suivent l'ordre d'enregistrement :
        /// la liste du jeu de base d'abord, puis les mods.
        /// Renvoie false, avec une erreur dans la console, si la clé est invalide ou déjà prise.
        /// </summary>
        public bool Register(BlockData block)
        {
            Initialize();

            string key = block.Key;
            if (!ContentKey.IsValid(key)) return Fail($"Clé de bloc invalide « {key} ».", block);
            if (byKey.ContainsKey(key)) return Fail($"Clé de bloc en double : {key}.", block);

            int next = ordered.Count + 1; // 0 est réservé à l'air
            if (next >= MaxId) return Fail($"Trop de blocs (maximum {MaxId - 1}).", block);
            block.id = (ushort)next;

            byId.Add(block.id, block);
            byKey.Add(key, block);
            ordered.Add(block);
            hash = 0; // à recalculer
            return true;
        }

        private static bool Fail(string message, Object context)
        {
            Debug.LogError(message, context);
            return false;
        }

        // ------------------------------------------------------------ recherche

        public bool Contains(ushort id) => byId.ContainsKey(id);
        public bool TryGetByKey(string key, out BlockData block) => byKey.TryGetValue(key, out block);
        public ushort IdOf(string key) => byKey.TryGetValue(key, out BlockData block) ? block.id : BlockId.Air;
        public string KeyOf(ushort id) => byId.TryGetValue(id, out BlockData block) ? block.Key : null;

        /// <summary>FNV-1a sur les couples (numéro, clé) dans l'ordre des numéros.</summary>
        public int ContentHash
        {
            get
            {
                if (hash != 0) return hash;

                var ids = new List<ushort>(byId.Keys);
                ids.Sort();
                unchecked
                {
                    uint h = 2166136261;
                    foreach (ushort id in ids)
                    {
                        h = (h ^ id) * 16777619;
                        foreach (char c in byId[id].Key) h = (h ^ c) * 16777619;
                    }
                    hash = (int)h == 0 ? 1 : (int)h;
                }
                return hash;
            }
        }

        // ------------------------------------------------------------ textures

        /// <summary>
        /// Couche de texture d'une face. Chaque bloc occupe 3 couches : dessus, dessous, côté.
        /// face : 0 = dessus, 1 = dessous, 2 à 5 = côtés. À utiliser après CreateMaterial.
        /// </summary>
        public int Layer(ushort id, int face)
        {
            int first = id < firstLayer.Length ? firstLayer[id] : 0;
            return first + Mathf.Min(face, 2);
        }

        /// <summary>Construit le tableau de textures et le matériau du terrain.</summary>
        public Material CreateMaterial()
        {
            Initialize();
            if (ordered.Count == 0)
                Debug.LogError("Aucun bloc enregistré : le terrain sera invisible.", this);

            var array = new Texture2DArray(Pixels, Pixels, Mathf.Max(1, ordered.Count * 3), TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            for (int i = 0; i < ordered.Count; i++)
            {
                BlockData block = ordered[i];
                firstLayer[block.id] = i * 3;
                Fill(array, i * 3, block.top, block);
                Fill(array, i * 3 + 1, block.bottom, block);
                Fill(array, i * 3 + 2, block.side, block);
            }
            array.Apply(true);

            var material = new Material(shader);
            material.SetTexture("_Blocks", array);
            return material;
        }

        // Copie une texture dans une couche. Sans texture valide, génère un bruit de la couleur du bloc.
        private static void Fill(Texture2DArray array, int layer, Texture2D source, BlockData block)
        {
            var pixels = new Color32[Pixels * Pixels];

            if (source != null && source.width == Pixels && source.height > 0 && source.isReadable)
            {
                // Une image plus basse (24 x 12) est répétée pour remplir les 24 pixels de haut.
                Color32[] src = source.GetPixels32();
                for (int y = 0; y < Pixels; y++)
                for (int x = 0; x < Pixels; x++)
                    pixels[y * Pixels + x] = src[(y % source.height) * Pixels + x];
            }
            else
            {
                if (source != null)
                    Debug.LogWarning($"{source.name} : 24 px de large et Read/Write requis.", source);

                var random = new System.Random(block.id * 3 + layer); // même bruit à chaque lancement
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
