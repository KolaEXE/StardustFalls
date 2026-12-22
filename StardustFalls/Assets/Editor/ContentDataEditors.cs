using StardustFalls.Content;
using StardustFalls.Items;
using StardustFalls.Voxels;
using UnityEditor;

namespace StardustFalls.EditorTools
{
    /// <summary>Affiche sous un bloc ou un objet la clé réellement utilisée, et signale les problèmes.</summary>
    internal static class KeyHelp
    {
        public static void Draw(string effectiveKey, bool derivedFromName)
        {
            EditorGUILayout.Space();

            if (!ContentKey.IsValid(effectiveKey))
                EditorGUILayout.HelpBox(
                    $"Clé invalide : « {effectiveKey} ». Format : espace:nom, en minuscules (a-z, 0-9, _ et -).",
                    MessageType.Error);
            else if (derivedFromName)
                EditorGUILayout.HelpBox(
                    $"Clé utilisée : {effectiveKey}\nElle est déduite du nom de l'asset : le renommer changerait la clé " +
                    "et les anciennes sauvegardes ne reconnaîtraient plus ce contenu. Écris-la dans le champ Key pour la figer.",
                    MessageType.Warning);
            else
                EditorGUILayout.HelpBox($"Clé utilisée : {effectiveKey}", MessageType.Info);
        }
    }

    [CustomEditor(typeof(BlockData))]
    internal sealed class BlockDataEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var block = (BlockData)target;
            KeyHelp.Draw(block.Key, string.IsNullOrWhiteSpace(block.key));
        }
    }

    [CustomEditor(typeof(ItemData))]
    internal sealed class ItemDataEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var item = (ItemData)target;
            KeyHelp.Draw(item.Key, string.IsNullOrWhiteSpace(item.key));
        }
    }
}
