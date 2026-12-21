using StardustFalls.Controls;
using UnityEngine;

namespace StardustFalls.Player
{
    /// <summary>Caméra à la troisième personne, qui tourne autour du joueur (par-dessus l'épaule).</summary>
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] private InputService input;
        [SerializeField] private PauseMenu pause;
        [SerializeField] private Transform target; // le joueur, donné par SetTarget
        [SerializeField] private float distance = 4.5f;
        [SerializeField] private float height = 1.7f;   // hauteur du point visé au-dessus des pieds
        [SerializeField] private float shoulder = 0.6f; // décalage vers la droite

        private float yaw, pitch = 20f;
        private float smoothedY, velocityY;

        public void SetTarget(Transform t)
        {
            target = t;
            smoothedY = t.position.y;
        }

        private void LateUpdate()
        {
            if (target == null) return;

            if (!pause.IsPaused)
            {
                Vector2 look = input.ReadLook(Time.deltaTime);
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, -60f, 75f);
            }

            // La hauteur est lissée pour éviter les à-coups quand on monte une dalle.
            smoothedY = Mathf.SmoothDamp(smoothedY, target.position.y, ref velocityY, 0.08f);

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = new Vector3(target.position.x, smoothedY + height, target.position.z)
                            + rotation * Vector3.right * shoulder;

            // Un mur derrière le joueur rapproche la caméra.
            Vector3 back = rotation * Vector3.back;
            float d = Physics.SphereCast(pivot, 0.2f, back, out RaycastHit hit, distance)
                ? hit.distance : distance;

            transform.SetPositionAndRotation(pivot + back * d, rotation);
        }
    }
}
