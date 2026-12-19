using UnityEngine;
using UnityEngine.InputSystem;

namespace StardustFalls.Player
{
    /// <summary>
    /// Libère la souris et bloque le joueur : soit par le menu pause (Échap),
    /// soit par une fenêtre ouverte (inventaire). Le reste du jeu lit IsPaused.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField] private bool startPaused = true;

        private bool menuOpen;
        private int uiOpen; // nombre de fenêtres ouvertes

        public bool IsMenuOpen => menuOpen;
        public bool IsPaused => menuOpen || uiOpen > 0;

        private void Start()
        {
            menuOpen = startPaused;
            Refresh();
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            // Quand une fenêtre est ouverte, c'est elle qui gère Échap.
            if (kb != null && kb.escapeKey.wasPressedThisFrame && uiOpen == 0)
            {
                menuOpen = !menuOpen;
                Refresh();
            }
        }

        public void OpenUi()
        {
            uiOpen++;
            Refresh();
        }

        public void CloseUi()
        {
            uiOpen = Mathf.Max(0, uiOpen - 1);
            Refresh();
        }

        private void Refresh()
        {
            Cursor.lockState = IsPaused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = IsPaused;
        }

        private void OnGUI()
        {
            if (!menuOpen) return;

            float x = Screen.width / 2f - 100f, y = Screen.height / 2f - 50f;
            GUI.Box(new Rect(x - 10, y - 30, 220, 130), "Pause");
            if (GUI.Button(new Rect(x, y, 200, 40), "Reprendre"))
            {
                menuOpen = false;
                Refresh();
            }
            if (GUI.Button(new Rect(x, y + 50, 200, 40), "Quitter"))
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
