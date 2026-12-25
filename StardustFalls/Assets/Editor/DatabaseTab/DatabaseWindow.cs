using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace StardustFalls.EditorTools
{
    /// <summary>
    /// La fenêtre « Base de données » (menu Stardust Falls) : une page par type de contenu.
    /// Pour ajouter une page : créer une classe qui hérite de ContentTab, puis l'ajouter dans OnEnable.
    /// </summary>
    public sealed class DatabaseWindow : EditorWindow
    {
        private readonly List<DatabaseTab> tabs = new();
        private int current;

        [MenuItem("Stardust Falls/Base de données")]
        private static void Open() => GetWindow<DatabaseWindow>("Base de données").minSize = new Vector2(900f, 520f);

        private void OnEnable()
        {
            tabs.Clear();
            tabs.Add(new BlocksTab());
            tabs.Add(new ItemsTab());
            foreach (DatabaseTab tab in tabs) tab.Open();
        }

        private void OnDisable()
        {
            foreach (DatabaseTab tab in tabs) tab.Close();
        }

        private void OnGUI()
        {
            var titles = new string[tabs.Count];
            for (int i = 0; i < tabs.Count; i++) titles[i] = tabs[i].Title;

            current = GUILayout.Toolbar(Mathf.Clamp(current, 0, tabs.Count - 1), titles, GUILayout.Height(28f));
            EditorGUILayout.Space();
            tabs[current].Draw();
        }
    }
}
