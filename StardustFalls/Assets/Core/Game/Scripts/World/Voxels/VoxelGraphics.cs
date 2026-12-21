using StardustFalls.Controls;
using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>
    /// Réglages graphiques du terrain, envoyés au shader comme valeurs globales.
    /// Modifiables dans l'Inspector en jeu, ou avec les touches d'affichage.
    /// </summary>
    public sealed class VoxelGraphics : MonoBehaviour
    {
        [SerializeField] private InputService input;

        [Header("Occlusion ambiante (ombres dans les creux)")]
        [SerializeField] private bool ambientOcclusion = true;
        [SerializeField, Range(0f, 1f)] private float aoStrength = 0.75f;
        [SerializeField, Range(0.5f, 3f)] private float aoContrast = 1.6f;

        [Header("Liseré clair sur les arêtes")]
        [SerializeField] private bool edgeHighlight = true;
        [SerializeField, Range(0.01f, 0.15f)] private float edgeWidth = 0.05f;
        [SerializeField, Range(0f, 0.6f)] private float edgeStrength = 0.18f;
        [SerializeField] private Color edgeColor = Color.white;

        [Header("Biseau (arêtes arrondies)")]
        [SerializeField] private bool bevel = true;
        [SerializeField, Range(0.01f, 0.2f)] private float bevelWidth = 0.06f;

        private void Start() => Apply();

        // Appelée à chaque changement dans l'Inspector, même pendant le jeu.
        private void OnValidate() => Apply();

        private void Update()
        {
            bool changed = false;
            if (input.Pressed(GameAction.ToggleOcclusion)) { ambientOcclusion = !ambientOcclusion; changed = true; }
            if (input.Pressed(GameAction.ToggleEdge)) { edgeHighlight = !edgeHighlight; changed = true; }
            if (input.Pressed(GameAction.ToggleBevel)) { bevel = !bevel; changed = true; }
            if (changed) Apply();
        }

        // Valeurs globales : tous les shaders qui les déclarent les lisent, 0 = effet coupé.
        private void Apply()
        {
            Shader.SetGlobalFloat("_VoxelAO", ambientOcclusion ? aoStrength : 0f);
            Shader.SetGlobalFloat("_VoxelAOPower", aoContrast);
            Shader.SetGlobalFloat("_VoxelEdge", edgeHighlight ? edgeStrength : 0f);
            Shader.SetGlobalFloat("_VoxelEdgeWidth", edgeWidth);
            Shader.SetGlobalColor("_VoxelEdgeColor", edgeColor);
            Shader.SetGlobalFloat("_VoxelBevel", bevel ? bevelWidth : 0f);
        }
    }
}
