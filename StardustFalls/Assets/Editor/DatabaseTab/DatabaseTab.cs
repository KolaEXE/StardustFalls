using System.Collections.Generic;
using System.IO;
using StardustFalls.Content;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace StardustFalls.EditorTools
{
    /// <summary>Une page de la fenêtre Base de données.</summary>
    internal abstract class DatabaseTab
    {
        public abstract string Title { get; }
        public virtual void Open() { }
        public virtual void Close() { }
        public abstract void Draw();
    }

    /// <summary>
    /// Une page qui gère une liste d'assets (blocs, objets...) rangée dans une base :
    /// liste ordonnée avec glisser-déposer, ajout, copie, suppression, et édition de l'élément choisi.
    /// Pour une nouvelle page : hériter de cette classe et remplir les méthodes abstraites.
    /// </summary>
    internal abstract class ContentTab<T, TDb> : DatabaseTab
        where T : ScriptableObject
        where TDb : ScriptableObject
    {
        private const float RowHeight = 44f;

        private readonly string arrayName; // le nom du tableau dans la base (champ sérialisé)
        private readonly HashSet<string> duplicates = new();
        private TDb database;
        private SerializedObject so;
        private SerializedProperty array;
        private ReorderableList list;
        private Editor detail;
        private Vector2 listScroll, detailScroll;
        private string newName = "";
        private GUIStyle idStyle, nameStyle, keyStyle, infoStyle;

        protected ContentTab(string arrayName) => this.arrayName = arrayName;

        // ------------------------------------------------------------ à remplir par chaque page

        protected abstract string KeyOf(T asset);
        protected abstract void SetKey(T asset, string key);
        protected abstract void Describe(T asset, out Texture icon, out Color color, out string info);

        /// <summary>Valeurs de départ d'un nouvel élément.</summary>
        protected virtual void Initialize(T asset, string displayName) { }

        /// <summary>Texte d'avertissement avant suppression si l'élément est utilisé ailleurs, sinon null.</summary>
        protected virtual string FindUsages(T asset) => null;

        /// <summary>Boutons ou informations supplémentaires sous le détail d'un élément.</summary>
        protected virtual void DrawExtra(T asset) { }

        // ------------------------------------------------------------ ouverture

        private string PrefKey => "StardustFalls.Database." + GetType().Name;

        public override void Open()
        {
            string guid = EditorPrefs.GetString(PrefKey, string.Empty);
            if (!string.IsNullOrEmpty(guid))
                database = AssetDatabase.LoadAssetAtPath<TDb>(AssetDatabase.GUIDToAssetPath(guid));
            if (database == null) database = DatabaseUtil.FindFirst<TDb>();
            Rebuild();
        }

        public override void Close()
        {
            if (detail != null) Object.DestroyImmediate(detail);
        }

        private void SetDatabase(TDb picked)
        {
            database = picked;
            if (database != null)
                EditorPrefs.SetString(PrefKey, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(database)));
            Rebuild();
        }

        private void Rebuild()
        {
            so = null;
            array = null;
            list = null;
            if (database == null) return;

            so = new SerializedObject(database);
            array = so.FindProperty(arrayName);
            if (array == null)
            {
                Debug.LogError($"Le champ « {arrayName} » est introuvable dans {database.name}.");
                return;
            }

            // draggable = true : on change l'ordre en faisant glisser la poignée d'une ligne.
            list = new ReorderableList(so, array, true, true, false, false) { elementHeight = RowHeight };
            list.drawHeaderCallback = DrawHeader;
            list.drawElementCallback = DrawRow;
            list.onReorderCallback = _ => SaveChanges();
        }

        // ------------------------------------------------------------ dessin

        public override void Draw()
        {
            DrawPicker();
            if (database == null || so == null || array == null || list == null)
            {
                DrawNoDatabase();
                return;
            }

            so.Update();
            FindDuplicates();
            EnsureStyles();

            float leftWidth = Mathf.Clamp(EditorGUIUtility.currentViewWidth * 0.5f, 420f, 700f);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(leftWidth))) DrawListPanel();
                using (new EditorGUILayout.VerticalScope()) DrawDetailPanel();
            }
            so.ApplyModifiedProperties();
        }

        private void DrawPicker()
        {
            EditorGUI.BeginChangeCheck();
            var picked = (TDb)EditorGUILayout.ObjectField("Base", database, typeof(TDb), false);
            if (!EditorGUI.EndChangeCheck()) return;

            SetDatabase(picked);
            GUIUtility.ExitGUI();
        }

        private void DrawNoDatabase()
        {
            EditorGUILayout.HelpBox("Aucune base choisie. Choisis-en une ci-dessus, ou crée-en une.", MessageType.Info);
            if (!GUILayout.Button("Créer une base...", GUILayout.Width(160f))) return;

            string path = EditorUtility.SaveFilePanelInProject("Créer la base", typeof(TDb).Name, "asset",
                "Choisis le dossier de la base : les nouveaux éléments y seront créés.");
            if (string.IsNullOrEmpty(path)) return;

            var created = ScriptableObject.CreateInstance<TDb>();
            AssetDatabase.CreateAsset(created, path);
            SetDatabase(created);
            GUIUtility.ExitGUI();
        }

        private void DrawListPanel()
        {
            EditorGUILayout.LabelField(
                $"{array.arraySize} élément(s). Glisse la poignée à gauche d'une ligne pour changer l'ordre. "
                + "Le numéro # est automatique, il suit l'ordre.", EditorStyles.wordWrappedMiniLabel);

            listScroll = EditorGUILayout.BeginScrollView(listScroll);
            list.DoLayoutList();
            EditorGUILayout.EndScrollView();

            DrawAddRow();
            DrawProblems();
        }

        private void DrawAddRow()
        {
            bool nameOk = CheckName(newName, out string problem);

            using (new EditorGUILayout.HorizontalScope())
            {
                newName = EditorGUILayout.TextField(newName);
                using (new EditorGUI.DisabledScope(!nameOk))
                {
                    if (GUILayout.Button("Ajouter", GUILayout.Width(80f))) Add(newName.Trim());
                }
            }
            if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Warning);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(SelectedAsset == null))
                {
                    if (GUILayout.Button("Dupliquer")) Duplicate();
                }
                using (new EditorGUI.DisabledScope(!HasSelection))
                {
                    if (GUILayout.Button("Supprimer")) Delete();
                }
            }
        }

        private void DrawProblems()
        {
            if (duplicates.Count > 0)
                EditorGUILayout.HelpBox(
                    $"Clés en double : {string.Join(", ", duplicates)}. Chaque clé doit être unique dans cette liste.",
                    MessageType.Error);

            for (int i = 0; i < array.arraySize; i++)
                if (array.GetArrayElementAtIndex(i).objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox("Une ligne est vide : sélectionne-la et clique sur Supprimer.", MessageType.Warning);
                    break;
                }
        }

        private void DrawHeader(Rect rect)
        {
            GUI.Label(new Rect(rect.x + 14f, rect.y, 36f, rect.height), "N°", EditorStyles.miniBoldLabel);
            GUI.Label(new Rect(rect.x + 100f, rect.y, rect.width - 100f, rect.height), "Nom, clé et informations",
                EditorStyles.miniBoldLabel);
        }

        private void DrawRow(Rect rect, int index, bool active, bool focused)
        {
            if (index >= array.arraySize) return;
            var asset = array.GetArrayElementAtIndex(index).objectReferenceValue as T;
            rect.y += 4f;
            rect.height = RowHeight - 8f;

            // Le numéro de travail : lecture seule, il suit l'ordre de la liste.
            GUI.Label(new Rect(rect.x, rect.y, 36f, rect.height), $"#{index + 1}", idStyle);

            if (asset == null)
            {
                GUI.Label(new Rect(rect.x + 44f, rect.y, rect.width - 44f, rect.height), "(ligne vide)", nameStyle);
                return;
            }

            string key = KeyOf(asset);
            bool problem = duplicates.Contains(key) || !ContentKey.IsValid(key);
            if (problem)
                EditorGUI.DrawRect(new Rect(rect.x - 2f, rect.y - 2f, rect.width + 4f, rect.height + 4f),
                    new Color(1f, 0.2f, 0.2f, 0.18f));

            Describe(asset, out Texture icon, out Color color, out string info);
            var iconRect = new Rect(rect.x + 44f, rect.y, rect.height, rect.height);
            if (icon != null) GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit);
            else EditorGUI.DrawRect(iconRect, color);

            float textX = iconRect.xMax + 8f, textWidth = rect.xMax - textX;
            GUI.Label(new Rect(textX, rect.y - 1f, textWidth, 18f), asset.name, nameStyle);
            GUI.Label(new Rect(textX, rect.y + 16f, textWidth * 0.45f, 16f), key, keyStyle);
            GUI.Label(new Rect(textX + textWidth * 0.45f, rect.y + 16f, textWidth * 0.55f, 16f), info, infoStyle);
        }

        private void DrawDetailPanel()
        {
            T asset = SelectedAsset;
            if (asset == null)
            {
                EditorGUILayout.HelpBox("Sélectionne un élément dans la liste pour le modifier.", MessageType.Info);
                return;
            }

            detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
            EditorGUILayout.LabelField(asset.name, EditorStyles.boldLabel);
            if (GUILayout.Button("Afficher dans le projet", GUILayout.Width(180f))) EditorGUIUtility.PingObject(asset);
            DrawRename(asset);

            EditorGUILayout.Space();
            Editor.CreateCachedEditor(asset, null, ref detail);
            detail.OnInspectorGUI();
            DrawExtra(asset);
            EditorGUILayout.EndScrollView();
        }

        private void DrawRename(T asset)
        {
            EditorGUI.BeginChangeCheck();
            string renamed = EditorGUILayout.DelayedTextField("Nom du fichier", asset.name);
            if (!EditorGUI.EndChangeCheck() || renamed == asset.name) return;
            if (!ContentKey.IsValid(ContentKey.FromAssetName(renamed)))
            {
                Debug.LogWarning("Nom invalide : lettres sans accent, chiffres, espaces, _ et - seulement.");
                return;
            }

            EditorApplication.delayCall += () =>
            {
                // On fige d'abord la clé : renommer le fichier ne doit jamais la changer.
                SetKey(asset, KeyOf(asset));
                EditorUtility.SetDirty(asset);
                string error = AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(asset), renamed.Trim());
                if (!string.IsNullOrEmpty(error)) Debug.LogWarning(error);
                AssetDatabase.SaveAssets();
                InternalEditorUtility.RepaintAllViews();
            };
        }

        // ------------------------------------------------------------ actions

        private bool HasSelection => list != null && list.index >= 0 && list.index < array.arraySize;

        private T SelectedAsset =>
            HasSelection ? array.GetArrayElementAtIndex(list.index).objectReferenceValue as T : null;

        // Un nom est valable s'il donne une clé valide qui n'existe pas déjà.
        private bool CheckName(string raw, out string problem)
        {
            problem = null;
            string name = raw.Trim();
            if (name.Length == 0) return false;

            string key = ContentKey.FromAssetName(name);
            if (!ContentKey.IsValid(key))
            {
                problem = "Nom invalide : lettres sans accent, chiffres, espaces, _ et - seulement.";
                return false;
            }
            for (int i = 0; i < array.arraySize; i++)
                if (array.GetArrayElementAtIndex(i).objectReferenceValue is T other && KeyOf(other) == key)
                {
                    problem = $"La clé {key} existe déjà.";
                    return false;
                }
            return true;
        }

        private void Add(string name)
        {
            newName = string.Empty;
            GUI.FocusControl(null);

            // Les changements de structure se font après le dessin : sinon la mise en page se brouille.
            EditorApplication.delayCall += () =>
            {
                string path = AssetDatabase.GenerateUniqueAssetPath($"{DatabaseUtil.FolderOf(database)}/{name}.asset");
                var asset = ScriptableObject.CreateInstance<T>();
                Initialize(asset, name);
                AssetDatabase.CreateAsset(asset, path);
                SetKey(asset, ContentKey.FromAssetName(Path.GetFileNameWithoutExtension(path))); // clé figée
                EditorUtility.SetDirty(asset);
                Append(asset);
            };
        }

        private void Duplicate()
        {
            T source = SelectedAsset;
            EditorApplication.delayCall += () =>
            {
                string sourcePath = AssetDatabase.GetAssetPath(source);
                string newPath = AssetDatabase.GenerateUniqueAssetPath(
                    $"{DatabaseUtil.FolderOf(source)}/{source.name} copie.asset");
                if (!AssetDatabase.CopyAsset(sourcePath, newPath)) return;

                var copy = AssetDatabase.LoadAssetAtPath<T>(newPath);
                SetKey(copy, ContentKey.FromAssetName(Path.GetFileNameWithoutExtension(newPath)));
                EditorUtility.SetDirty(copy);
                Append(copy);
            };
        }

        private void Delete()
        {
            int index = list.index;
            EditorApplication.delayCall += () =>
            {
                so.Update();
                if (index < 0 || index >= array.arraySize) return;

                var asset = array.GetArrayElementAtIndex(index).objectReferenceValue as T;
                if (asset != null)
                {
                    string usage = FindUsages(asset);
                    string message = $"Supprimer « {asset.name} » ? Le fichier sera supprimé du projet."
                                     + (usage != null ? $"\n\nAttention : {usage}" : string.Empty);
                    if (!EditorUtility.DisplayDialog("Supprimer", message, "Supprimer", "Annuler")) return;
                }

                string path = asset != null ? AssetDatabase.GetAssetPath(asset) : null;

                // Pour un tableau de références, il faut vider la case avant de la retirer.
                array.GetArrayElementAtIndex(index).objectReferenceValue = null;
                array.DeleteArrayElementAtIndex(index);
                list.index = Mathf.Min(index, array.arraySize - 1);
                SaveChanges();

                if (!string.IsNullOrEmpty(path)) AssetDatabase.DeleteAsset(path);
                InternalEditorUtility.RepaintAllViews();
            };
        }

        // Ajoute un asset en fin de liste et le sélectionne.
        private void Append(T asset)
        {
            so.Update();
            int index = array.arraySize;
            array.arraySize++;
            array.GetArrayElementAtIndex(index).objectReferenceValue = asset;
            list.index = index;
            SaveChanges();
            InternalEditorUtility.RepaintAllViews();
        }

        private void SaveChanges()
        {
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------ vérifications et styles

        private void FindDuplicates()
        {
            duplicates.Clear();
            var seen = new HashSet<string>();
            for (int i = 0; i < array.arraySize; i++)
                if (array.GetArrayElementAtIndex(i).objectReferenceValue is T asset && !seen.Add(KeyOf(asset)))
                    duplicates.Add(KeyOf(asset));
        }

        private void EnsureStyles()
        {
            if (idStyle != null) return;
            idStyle = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter };
            nameStyle = new GUIStyle(EditorStyles.boldLabel);
            keyStyle = new GUIStyle(EditorStyles.miniLabel);
            infoStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight };
        }
    }
}
