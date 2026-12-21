using StardustFalls.Controls;
using UnityEngine;

namespace StardustFalls.Player
{
    /// <summary>
    /// Gère la souris et le blocage du joueur. Deux causes de pause :
    /// le menu pause, ou une fenêtre ouverte (inventaire, touches).
    /// Le reste du jeu lit IsPaused avant d'agir.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField] private InputService input;
        [SerializeField] private KeyBindingsUI keyBindings;
        [SerializeField] private bool startPaused = true;

        private bool menuOpen;
        private int openWindows;

        public bool IsMenuOpen => menuOpen;
        public bool IsPaused => menuOpen || openWindows > 0;

        private void Start()
        {
            menuOpen = startPaused;
            RefreshCursor();
        }

        private void Update()
        {
            // Quand une fenêtre est ouverte, c'est elle qui gère la touche Pause.
            if (openWindows > 0 || !input.Pressed(GameAction.Pause)) return;
            menuOpen = !menuOpen;
            RefreshCursor();
        }

        /// <summary>Une fenêtre s'ouvre : la souris est libérée et le joueur bloqué.</summary>
        public void OpenUi()
        {
            openWindows++;
            RefreshCursor();
        }

        public void CloseUi()
        {
            openWindows = Mathf.Max(0, openWindows - 1);
            RefreshCursor();
        }

        private void RefreshCursor()
        {
            Cursor.lockState = IsPaused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = IsPaused;
        }

        private void OnGUI()
        {
            // Le menu se cache derrière les fenêtres qu'il ouvre.
            if (!menuOpen || openWindows > 0) return;

            float x = Screen.width / 2f - 100f, y = Screen.height / 2f - 75f;
            GUI.Box(new Rect(x - 10f, y - 30f, 220f, 190f), "Pause");

            if (GUI.Button(new Rect(x, y, 200f, 40f), "Reprendre"))
            {
                menuOpen = false;
                RefreshCursor();
            }
            if (GUI.Button(new Rect(x, y + 50f, 200f, 40f), "Touches")) keyBindings.Open();
            if (GUI.Button(new Rect(x, y + 100f, 200f, 40f), "Quitter"))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }
    }
}
