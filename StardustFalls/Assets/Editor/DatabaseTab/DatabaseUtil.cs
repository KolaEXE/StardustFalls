using System.Collections.Generic;
using System.IO;
using StardustFalls.Items;
using StardustFalls.Voxels;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace StardustFalls.EditorTools
{
    /// <summary>Petits outils partagés par les pages de la fenêtre Base de données.</summary>
    internal static class DatabaseUtil
    {
        /// <summary>Le premier asset de ce type trouvé dans le projet, ou null.</summary>
        public static T FindFirst<T>() where T : Object
        {
            string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name);
            return guids.Length == 0 ? null : AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        /// <summary>Le dossier d'un asset. Les nouveaux éléments sont créés à côté de leur base.</summary>
        public static string FolderOf(Object asset) =>
            Path.GetDirectoryName(AssetDatabase.GetAssetPath(asset)).Replace('\\', '/');

        /// <summary>Les noms des objets qui posent ce bloc.</summary>
        public static List<string> ItemsUsing(BlockData block)
        {
            var names = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:ItemData"))
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
                if (item != null && item.block == block) names.Add(item.name);
            }
            return names;
        }

        /// <summary>Crée l'objet qui pose ce bloc, dans le dossier de la base d'objets, et l'y ajoute.</summary>
        public static void CreateItemFor(BlockData block)
        {
            EditorApplication.delayCall += () =>
            {
                var db = FindFirst<ItemDatabase>();
                if (db == null)
                {
                    EditorUtility.DisplayDialog("Base d'objets introuvable",
                        "Crée d'abord une base d'objets (onglet Objets).", "OK");
                    return;
                }

                string path = AssetDatabase.GenerateUniqueAssetPath($"{FolderOf(db)}/{block.name}.asset");
                var item = ScriptableObject.CreateInstance<ItemData>();
                item.key = block.Key; // un bloc et son objet peuvent porter la même clé
                item.displayName = block.name;
                item.block = block;
                AssetDatabase.CreateAsset(item, path);

                var so = new SerializedObject(db);
                SerializedProperty array = so.FindProperty("items");
                array.arraySize++;
                array.GetArrayElementAtIndex(array.arraySize - 1).objectReferenceValue = item;
                so.ApplyModifiedProperties();

                EditorUtility.SetDirty(db);
                AssetDatabase.SaveAssets();
                InternalEditorUtility.RepaintAllViews();
            };
        }
    }
}
