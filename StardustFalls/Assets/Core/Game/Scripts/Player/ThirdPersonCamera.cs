using UnityEngine;
using UnityEngine.InputSystem;

namespace StardustFalls.Player
{
    /// <summary>Caméra orbitale. La souris est gérée par PauseMenu.</summary>
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] private PauseMenu pause;
        [SerializeField] private Transform target;
        [SerializeField] private float distance = 4.5f;
        [SerializeField] private float height = 1.7f;
        [SerializeField] private float shoulder = 0.6f;
        [SerializeField] private float mouseSensitivity = 0.1f;
        [SerializeField] private float stickSpeed = 150f;

        private float yaw, pitch = 20f, smoothedY, velocityY;

        public void SetTarget(Transform t) { target = t; smoothedY = t.position.y; }
        private void Start() { if (target != null) smoothedY = target.position.y; }

        private void LateUpdate()
        {
            if (target == null) return;

            Vector2 look = Vector2.zero;
            if (!pause.IsPaused)
            {
                Mouse mouse = Mouse.current;
                if (mouse != null) look = mouse.delta.ReadValue() * mouseSensitivity;
                if (Gamepad.current != null)
                    look += Gamepad.current.rightStick.ReadValue() * (stickSpeed * Time.deltaTime);
            }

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
    }
}
