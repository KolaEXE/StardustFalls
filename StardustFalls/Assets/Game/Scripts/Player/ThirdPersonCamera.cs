using UnityEngine;
using UnityEngine.InputSystem;

namespace StardustFalls.Player
{
    /// <summary>Caméra orbitale. Échap libère la souris, un clic la reprend.</summary>
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float distance = 4.5f;
        [SerializeField] private float height = 1.7f;
        [SerializeField] private float shoulder = 0.6f;
        [SerializeField] private float mouseSensitivity = 0.1f;
        [SerializeField] private float stickSpeed = 150f;

        private float yaw, pitch = 20f, smoothedY, velocityY;

        private void Start()
        {
            smoothedY = target.position.y;
            SetCursor(true);
        }

        private void LateUpdate()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) SetCursor(false);
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame) SetCursor(true);

            Vector2 look = Vector2.zero;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
                look = mouse.delta.ReadValue() * mouseSensitivity;
            if (Gamepad.current != null)
                look += Gamepad.current.rightStick.ReadValue() * (stickSpeed * Time.deltaTime);

            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -60f, 75f);

            // Lisse la hauteur pour éviter les à-coups sur les demi-blocs.
            smoothedY = Mathf.SmoothDamp(smoothedY, target.position.y, ref velocityY, 0.08f);

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = new Vector3(target.position.x, smoothedY + height, target.position.z)
                            + rotation * Vector3.right * shoulder;

            // Rapproche la caméra si un mur est derrière le joueur.
            Vector3 back = rotation * Vector3.back;
            float d = Physics.SphereCast(pivot, 0.2f, back, out RaycastHit hit, distance)
                ? hit.distance : distance;

            transform.SetPositionAndRotation(pivot + back * d, rotation);
        }

        private static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
