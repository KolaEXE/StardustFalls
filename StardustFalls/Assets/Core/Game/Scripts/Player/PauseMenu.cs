using UnityEngine;
using UnityEngine.InputSystem;

namespace StardustFalls.Player
{
    /// <summary>Échap : libère la souris et bloque le joueur. Le reste du jeu lit IsPaused.</summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField] private bool startPaused = true;

        public bool IsPaused { get; private set; }

        private void Start() => SetPaused(startPaused);

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) SetPaused(!IsPaused);
        }

        private void SetPaused(bool paused)
        {
            IsPaused = paused;
            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
        }

        private void OnGUI()
        {
            if (!IsPaused) return;

            float x = Screen.width / 2f - 100f, y = Screen.height / 2f - 50f;
            GUI.Box(new Rect(x - 10, y - 30, 220, 130), "Pause");
            if (GUI.Button(new Rect(x, y, 200, 40), "Reprendre")) SetPaused(false);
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
