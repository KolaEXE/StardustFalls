using StardustFalls.Controls;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Player
{
    /// <summary>
    /// Déplacement du joueur local avec un CharacterController. Le pivot est aux pieds.
    /// Le joueur est un prefab : la caméra, le menu pause et les touches lui sont donnés par Bind.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        private const float StepHeight = 0.55f;   // hauteur franchie sans sauter : une dalle
        private const int IgnoreRaycastLayer = 2; // la visée traverse le joueur

        [SerializeField] private float walkSpeed = 4f;
        [SerializeField] private float sprintSpeed = 7f;
        [SerializeField] private float jumpHeight = 1.15f;
        [SerializeField] private float gravity = -22f;

        [Header("Eau")]
        [SerializeField] private float swimDepth = 0.6f;        // profondeur à partir de laquelle on nage
        [SerializeField] private float swimSpeedFactor = 0.55f; // la marche est freinée dans l'eau
        [SerializeField] private float swimUpSpeed = 3f;
        [SerializeField] private float sinkSpeed = 1f;

        private CharacterController controller;
        private Transform cameraTransform;
        private PauseMenu pause;
        private InputService input;
        private VoxelWorldBehaviour world;
        private Vector3 spawn;
        private float verticalSpeed;

        /// <summary>Vrai en vue à la première personne : le corps suit la direction du regard.</summary>
        public bool FaceCamera { get; set; }

        /// <summary>Branche le joueur sur la scène. Tant que ce n'est pas fait, il ne bouge pas.</summary>
        public void Bind(Transform cam, PauseMenu pauseMenu, InputService inputService, VoxelWorldBehaviour voxelWorld)
        {
            cameraTransform = cam;
            pause = pauseMenu;
            input = inputService;
            world = voxelWorld;
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.skinWidth = 0.03f;
            controller.minMoveDistance = 0f;

            gameObject.layer = IgnoreRaycastLayer;
            spawn = transform.position;
        }

        private void Update()
        {
            if (cameraTransform == null || pause == null || input == null) return;

            // Fenêtre ouverte : plus d'ordres, mais la gravité continue.
            bool blocked = pause.IsPaused;
            Vector2 axis = blocked ? Vector2.zero : input.Move;
            bool sprint = !blocked && input.Held(GameAction.Sprint);
            bool jump = !blocked && input.Pressed(GameAction.Jump);

            // Direction de marche relative à la caméra.
            Quaternion yaw = Quaternion.Euler(0f, cameraTransform.eulerAngles.y, 0f);
            Vector3 move = yaw * new Vector3(axis.x, 0f, axis.y);

            // Le corps regarde où l'on regarde (première personne) ou se tourne vers la marche (troisième).
            if (FaceCamera)
                transform.rotation = yaw;
            else if (move.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(move), 15f * Time.deltaTime);

            // Dans l'eau on nage : la touche de saut fait remonter, sinon on coule doucement
            // (ou on remonte si la tête est sous l'eau).
            float depth = world != null && world.World != null
                ? world.World.WaterDepthAt(world.transform.InverseTransformPoint(transform.position))
                : 0f;
            bool swimming = depth > swimDepth;

            if (swimming)
            {
                bool up = !blocked && input.Held(GameAction.Jump);
                float target = up ? swimUpSpeed : (depth > 1.5f ? 0.8f : -sinkSpeed);
                verticalSpeed = Mathf.MoveTowards(verticalSpeed, target, 14f * Time.deltaTime);
            }
            else
            {
                if (controller.isGrounded)
                {
                    verticalSpeed = -2f; // petit appui vers le sol pour rester collé
                    if (jump) verticalSpeed = Mathf.Sqrt(-2f * gravity * jumpHeight);
                }
                verticalSpeed += gravity * Time.deltaTime;
            }

            float speed = sprint ? sprintSpeed : walkSpeed;
            if (swimming) speed *= swimSpeedFactor;
            Vector3 velocity = move * speed;
            velocity.y = verticalSpeed;

            // La montée automatique est coupée sous un plafond bas : sinon le joueur,
            // soulevé de la hauteur d'une marche, ne passerait pas dans une ouverture de 2 m.
            controller.stepOffset = LowCeiling(move) ? 0f : StepHeight;
            controller.Move(velocity * Time.deltaTime);

            if (transform.position.y < -10f) Respawn();
        }

        // Y a-t-il un plafond juste au-dessus de la tête, dans la direction du déplacement ?
        private bool LowCeiling(Vector3 move)
        {
            Vector3 dir = move.sqrMagnitude > 0.01f ? move.normalized : transform.forward;
            Vector3 center = transform.position + dir * 0.15f + Vector3.up * 2.15f;
            return Physics.CheckBox(center, new Vector3(0.28f, 0.25f, 0.5f),
                Quaternion.LookRotation(dir), ~(1 << IgnoreRaycastLayer), QueryTriggerInteraction.Ignore);
        }

        // Tombé hors de la parcelle : retour au point de départ.
        private void Respawn()
        {
            controller.enabled = false; // nécessaire pour téléporter un CharacterController
            transform.position = spawn;
            controller.enabled = true;
            verticalSpeed = 0f;
        }
    }
}
