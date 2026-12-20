using UnityEngine;
using UnityEngine.InputSystem;

namespace StardustFalls.Voxels
{
    /// <summary>Réglages graphiques du terrain. F1 : occlusion, F2 : liseré, F3 : biseau.</summary>
    public sealed class VoxelGraphics : MonoBehaviour
    {
        [Header("Occlusion ambiante")]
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

        // Appelée par Unity à chaque changement dans l'Inspector, même en jeu.
        private void OnValidate() => Apply();

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.f1Key.wasPressedThisFrame) ambientOcclusion = !ambientOcclusion;
            if (kb.f2Key.wasPressedThisFrame) edgeHighlight = !edgeHighlight;
            if (kb.f3Key.wasPressedThisFrame) bevel = !bevel;
            if (kb.f1Key.wasPressedThisFrame || kb.f2Key.wasPressedThisFrame || kb.f3Key.wasPressedThisFrame)
                Apply();
        }

        // Les valeurs sont globales : tous les shaders qui les déclarent les lisent.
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
