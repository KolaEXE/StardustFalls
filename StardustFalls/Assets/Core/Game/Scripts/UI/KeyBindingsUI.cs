using StardustFalls.Player;
using UnityEngine;

namespace StardustFalls.Controls
{
    /// <summary>
    /// Écran où le joueur change ses touches (ouvert depuis le menu pause).
    /// Clic sur une touche, puis appui sur la nouvelle ; Échap annule.
    /// </summary>
    public sealed class KeyBindingsUI : MonoBehaviour
    {
        [SerializeField] private InputService input;
        [SerializeField] private PauseMenu pause;

        private bool open;
        private Vector2 scroll;
        private GUIStyle labelStyle, buttonStyle, headerStyle;

        public void Open()
        {
            if (open) return;
            open = true;
            pause.OpenUi();
        }

        private void Close()
        {
            if (!open || input.IsRebinding) return;
            open = false;
            input.Save(); // enregistre aussi la sensibilité
            pause.CloseUi();
        }

        private void OnGUI()
        {
            if (!open) return;
            EnsureStyles();

            // Dessin sur une grille de 1080 px de haut, mise à l'échelle de l'écran.
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s, h = Screen.height / s;

            var area = new Rect(w / 2f - 450f, 50f, 900f, h - 100f);
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 24f, area.y + 20f, area.width - 48f, area.height - 40f));

            GUILayout.Label("Touches", headerStyle);
            scroll = GUILayout.BeginScrollView(scroll);

            string category = null;
            foreach (ActionEntry entry in input.Entries)
            {
                if (!entry.Rebindable) continue;
                if (entry.Category != category)
                {
                    category = entry.Category;
                    GUILayout.Space(12f);
                    GUILayout.Label(category, headerStyle);
                }

                GUILayout.BeginHorizontal();
                GUILayout.Label(entry.Label, labelStyle, GUILayout.Width(320f));
                SlotButton(entry, InputService.KeyboardSlot);
                SlotButton(entry, InputService.GamepadSlot);
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(16f);
            GUILayout.Label("Caméra", headerStyle);
            Slider("Sensibilité souris", input.MouseSensitivity, 0.02f, 0.5f, v => input.MouseSensitivity = v);
            Slider("Vitesse du stick", input.StickSpeed, 30f, 400f, v => input.StickSpeed = v);
            input.InvertY = GUILayout.Toggle(input.InvertY, "  Inverser l'axe vertical", labelStyle);

            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Tout réinitialiser", buttonStyle, GUILayout.Width(220f))) input.ResetAll();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Retour", buttonStyle, GUILayout.Width(220f))) Close();
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void SlotButton(ActionEntry entry, int slot)
        {
            bool waiting = input.IsRebinding && input.RebindingAction == entry.Id && input.RebindingSlot == slot;
            string text = waiting ? "Appuie sur une touche..." : input.Display(entry.Id, slot);

            if (GUILayout.Button(text, buttonStyle, GUILayout.Width(250f)) && !input.IsRebinding)
                input.StartRebind(entry.Id, slot);
        }

        private void Slider(string label, float value, float min, float max, System.Action<float> apply)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, labelStyle, GUILayout.Width(320f));
            apply(GUILayout.HorizontalSlider(value, min, max, GUILayout.Width(300f)));
            GUILayout.EndHorizontal();
        }

        private void EnsureStyles()
        {
            if (labelStyle != null) return;
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 18 };
            labelStyle.normal.textColor = Color.white;
            headerStyle = new GUIStyle(labelStyle) { fontSize = 22, fontStyle = FontStyle.Bold };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 17 };
        }
    }
}
