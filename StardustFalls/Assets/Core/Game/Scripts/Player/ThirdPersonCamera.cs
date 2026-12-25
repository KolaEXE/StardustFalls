using StardustFalls.Controls;
using UnityEngine;
using UnityEngine.Rendering;

namespace StardustFalls.Player
{
    /// <summary>
    /// La caméra du joueur, à la troisième personne (par-dessus l'épaule) ou à la première personne.
    /// Le choix se change avec l'action « Changer de vue » et il est gardé d'une partie à l'autre.
    /// </summary>
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        private const string ViewPref = "stardust.firstPerson";

        [SerializeField] private InputService input;
        [SerializeField] private PauseMenu pause;
        [SerializeField] private Transform target; // le joueur, donné par SetTarget

        [Header("Troisième personne")]
        [SerializeField] private float distance = 4.5f;
        [SerializeField] private float height = 1.7f;   // hauteur du point visé au-dessus des pieds
        [SerializeField] private float shoulder = 0.6f; // décalage vers la droite

        [Header("Première personne")]
        [SerializeField] private float eyeHeight = 1.62f;
        [SerializeField] private float firstPersonNearClip = 0.05f;

        private Camera cam;
        private PlayerController controller;
        private Renderer[] body = System.Array.Empty<Renderer>(); // le corps du joueur, masqué à la première personne
        private float defaultNearClip;
        private bool firstPerson;
        private float yaw, pitch = 20f;
        private float smoothedY, velocityY;

        public bool IsFirstPerson => firstPerson;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            defaultNearClip = cam.nearClipPlane;
            firstPerson = PlayerPrefs.GetInt(ViewPref, 0) == 1;
        }

        public void SetTarget(Transform t)
        {
            target = t;
            smoothedY = t.position.y;
            controller = t.GetComponent<PlayerController>();
            body = t.GetComponentsInChildren<Renderer>();
            ApplyView();
        }

        private void LateUpdate()
        {
            if (target == null) return;

            if (!pause.IsPaused)
            {
                if (input.Pressed(GameAction.ToggleView))
                {
                    firstPerson = !firstPerson;
                    PlayerPrefs.SetInt(ViewPref, firstPerson ? 1 : 0);
                    ApplyView();
                }

                Vector2 look = input.ReadLook(Time.deltaTime);
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, firstPerson ? -89f : -60f, firstPerson ? 89f : 75f);
            }

            // La hauteur est lissée pour éviter les à-coups quand on monte une dalle.
            smoothedY = Mathf.SmoothDamp(smoothedY, target.position.y, ref velocityY, 0.08f);
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);

            if (firstPerson)
            {
                transform.SetPositionAndRotation(
                    new Vector3(target.position.x, smoothedY + eyeHeight, target.position.z), rotation);
                return;
            }

            Vector3 pivot = new Vector3(target.position.x, smoothedY + height, target.position.z)
                            + rotation * Vector3.right * shoulder;

            // Un mur derrière le joueur rapproche la caméra.
            Vector3 back = rotation * Vector3.back;
            float d = Physics.SphereCast(pivot, 0.2f, back, out RaycastHit hit, distance)
                ? hit.distance : distance;

            transform.SetPositionAndRotation(pivot + back * d, rotation);
        }

        // Applique le choix de vue : plan proche, corps visible ou non, direction du corps.
        private void ApplyView()
        {
            cam.nearClipPlane = firstPerson ? firstPersonNearClip : defaultNearClip;

            // À la première personne le corps est invisible, mais son ombre reste.
            ShadowCastingMode shadows = firstPerson ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            foreach (Renderer r in body)
                if (r != null) r.shadowCastingMode = shadows;

            if (controller != null) controller.FaceCamera = firstPerson;
        }
    }
}
