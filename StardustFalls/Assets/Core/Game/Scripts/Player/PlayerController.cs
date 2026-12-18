using UnityEngine;
using UnityEngine.InputSystem;

namespace StardustFalls.Player
{
    /// <summary>Déplacement du joueur. Le pivot du GameObject est aux pieds.</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private float walkSpeed = 4f;
        [SerializeField] private float sprintSpeed = 7f;
        [SerializeField] private float jumpHeight = 1.15f;
        [SerializeField] private float gravity = -22f;

        [SerializeField] private PauseMenu pause;
        public void Bind(Transform cam, PauseMenu pauseMenu) { cameraTransform = cam; pause = pauseMenu; }

        private const float StepHeight = 0.55f; // une dalle

        private CharacterController controller;
        private Vector3 spawn;
        private float verticalSpeed;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.skinWidth = 0.03f;
            controller.minMoveDistance = 0f;

            gameObject.layer = 2; // Ignore Raycast : la visée traverse le joueur
            spawn = transform.position;
        }

        private void Update()
        {
            if (cameraTransform == null || pause == null) return;
            
            Vector2 input = Vector2.zero;
            bool sprint = false, jump = false;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                // Positions physiques : ZQSD en AZERTY, WASD en QWERTY/QWERTZ.
                if (kb.wKey.isPressed) input.y += 1;
                if (kb.sKey.isPressed) input.y -= 1;
                if (kb.dKey.isPressed) input.x += 1;
                if (kb.aKey.isPressed) input.x -= 1;
                sprint = kb.leftShiftKey.isPressed;
                jump = kb.spaceKey.wasPressedThisFrame;
            }

            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                input += pad.leftStick.ReadValue();
                sprint |= pad.leftStickButton.isPressed;
                jump |= pad.buttonSouth.wasPressedThisFrame;
            }
            input = Vector2.ClampMagnitude(input, 1f);
            if (pause.IsPaused) { input = Vector2.zero; sprint = false; jump = false; }

            Quaternion yaw = Quaternion.Euler(0f, cameraTransform.eulerAngles.y, 0f);
            Vector3 move = yaw * new Vector3(input.x, 0f, input.y);
            if (move.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(move), 15f * Time.deltaTime);

            if (controller.isGrounded)
            {
                verticalSpeed = -2f; // garde le contact avec le sol
                if (jump) verticalSpeed = Mathf.Sqrt(-2f * gravity * jumpHeight);
            }
            verticalSpeed += gravity * Time.deltaTime;

            Vector3 velocity = move * (sprint ? sprintSpeed : walkSpeed);
            velocity.y = verticalSpeed;
            // La marche automatique n'est active que devant une marche,
            // sinon le joueur ne passe pas dans une ouverture de 2 m.
            controller.stepOffset = LowCeiling(move) ? 0f : StepHeight;
            controller.Move(velocity * Time.deltaTime);

            if (transform.position.y < -10f) Respawn();
        }

        private bool LowCeiling(Vector3 move)
        {
            Vector3 dir = move.sqrMagnitude > 0.01f ? move.normalized : transform.forward;
            Vector3 center = transform.position + dir * 0.15f + Vector3.up * 2.15f;
            return Physics.CheckBox(center, new Vector3(0.28f, 0.25f, 0.5f),
                Quaternion.LookRotation(dir), ~(1 << 2), QueryTriggerInteraction.Ignore);
        }

        private void Respawn()
        {
            controller.enabled = false;
            transform.position = spawn;
            controller.enabled = true;
            verticalSpeed = 0f;
        }
    }
}