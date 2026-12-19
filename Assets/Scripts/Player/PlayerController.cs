using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using ZombieSurvival.Audio;
using ZombieSurvival.Core;
using ZombieSurvival.UI;

namespace ZombieSurvival.Player
{
    /// <summary>
    /// First-person harakat. Faqat o'z o'yinchimizning (IsOwner) kamerasi va inputi yoqiladi.
    /// Pozitsiyani NetworkTransform (owner-authoritative) boshqalarga yetkazadi.
    /// Rang (qahramon) va chiroq holati NetworkVariable orqali hammaga sinxronlanadi.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : NetworkBehaviour
    {
        public static PlayerController Local { get; private set; }

        [Header("Havolalar")]
        [SerializeField] Transform cameraRoot;
        [SerializeField] Transform body;                 // boshqalarga ko'rinadigan tana
        [SerializeField] Camera playerCamera;
        [SerializeField] AudioListener audioListener;
        [SerializeField] Light flashlight;
        [SerializeField] GameObject viewModel;           // faqat o'zimizga ko'rinadigan qurol
        [SerializeField] Renderer[] tintRenderers;
        [SerializeField] Animator bodyAnimator;   // odam modeli animatori (ixtiyoriy)
        Vector3 animLastPos;
        float animSpeed;

        [Header("Harakat")]
        [SerializeField] float walkSpeed = 4f;
        [SerializeField] float sprintSpeed = 7f;
        [SerializeField] float jumpHeight = 1.1f;
        [SerializeField] float gravity = -20f;

        [Header("Stamina")]
        [SerializeField] float maxStamina = 100f;
        [SerializeField] float staminaDrain = 25f;
        [SerializeField] float staminaRegen = 15f;

        public NetworkVariable<int> ColorIndex = new NetworkVariable<int>(0);
        public NetworkVariable<bool> FlashlightOn = new NetworkVariable<bool>(
            true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public float Stamina { get; private set; }
        public float MaxStamina => maxStamina;
        public Transform CameraRoot => cameraRoot;
        public Camera PlayerCamera => playerCamera;

        CharacterController controller;
        PlayerHealth health;
        float verticalVelocity;
        float pitch;
        public void SetPitch(float p) { pitch = p; }
        float stepTimer;
        float camHeight = 1.6f;
        float camRoll;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            health = GetComponent<PlayerHealth>();
            Stamina = maxStamina;
        }

        public override void OnNetworkSpawn()
        {
            ColorIndex.OnValueChanged += (_, __) => ApplyColor();
            FlashlightOn.OnValueChanged += (_, __) => ApplyFlashlight();
            ApplyColor();
            ApplyFlashlight();

            bool mine = IsOwner;
            if (playerCamera != null) playerCamera.enabled = mine;
            if (audioListener != null) audioListener.enabled = mine;
            if (viewModel != null) viewModel.SetActive(mine);
            if (body != null) body.gameObject.SetActive(!mine); // o'z tanamizni ichkaridan ko'rmaymiz

            if (mine)
            {
                Local = this;
                playerCamera.tag = "MainCamera";
                var sceneCam = SurvivalSceneRefs.Instance != null ? SurvivalSceneRefs.Instance.sceneCamera : null;
                if (sceneCam != null) sceneCam.gameObject.SetActive(false);
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this) Local = null;
        }

        void ApplyColor()
        {
            Color c = GameSettings.HeroColor(ColorIndex.Value);
            foreach (var r in tintRenderers)
                if (r != null) r.material.color = c;
        }

        void ApplyFlashlight()
        {
            if (flashlight != null) flashlight.enabled = FlashlightOn.Value && health.IsUp;
        }

        void Update()
        {
            if (bodyAnimator != null)
            {
                float sp = (transform.position - animLastPos).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
                animLastPos = transform.position;
                animSpeed = Mathf.Lerp(animSpeed, sp, Time.deltaTime * 8f);
                bodyAnimator.SetFloat("Speed", animSpeed);
                bodyAnimator.speed = animSpeed > 0.3f ? Mathf.Clamp(animSpeed / 3.2f, 0.6f, 1.8f) : 1f;
            }
            // Hamma klientda: yiqilgan o'yinchining tanasi yotadi.
            if (body != null)
            {
                bool down = health != null && !health.IsUp;
                var target = down ? Quaternion.Euler(-82f, 0f, 0f) : Quaternion.identity;
                body.localRotation = Quaternion.Slerp(body.localRotation, target, Time.deltaTime * 6f);
                body.localPosition = Vector3.Lerp(body.localPosition, down ? new Vector3(0, 0.25f, 0) : Vector3.zero, Time.deltaTime * 6f);
            }
            if (flashlight != null) flashlight.enabled = FlashlightOn.Value && health.IsUp;

            if (!IsOwner) return;

            bool downOwner = !health.IsUp;
            camHeight = Mathf.Lerp(camHeight, downOwner ? 0.4f : 1.6f, Time.deltaTime * 4f);
            camRoll = Mathf.Lerp(camRoll, downOwner ? 55f : 0f, Time.deltaTime * 4f);
            cameraRoot.localPosition = new Vector3(0f, camHeight, 0f);

            if (downOwner || HudUI.InputBlocked)
            {
                cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, camRoll);
                return;
            }

            Look();
            Move();
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                FlashlightOn.Value = !FlashlightOn.Value;
                Sfx.Play2D(ProceduralAudio.Click, 0.5f);
            }
        }

        void Look()
        {
            if (Mouse.current == null) return;
            Vector2 delta = Mouse.current.delta.ReadValue() * GameSettings.Sensitivity;
            transform.Rotate(Vector3.up, delta.x);
            pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
            cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, camRoll);
        }

        void Move()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            Vector2 input = Vector2.zero;
            if (kb.wKey.isPressed) input.y += 1;
            if (kb.sKey.isPressed) input.y -= 1;
            if (kb.dKey.isPressed) input.x += 1;
            if (kb.aKey.isPressed) input.x -= 1;
            input = Vector2.ClampMagnitude(input, 1f);

            bool moving = input.sqrMagnitude > 0.01f;
            bool sprint = kb.leftShiftKey.isPressed && moving && Stamina > 5f;
            Stamina = Mathf.Clamp(Stamina + (sprint ? -staminaDrain : staminaRegen) * Time.deltaTime, 0f, maxStamina);
            float speed = sprint ? sprintSpeed : walkSpeed;

            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            if (controller.isGrounded && kb.spaceKey.wasPressedThisFrame)
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            verticalVelocity += gravity * Time.deltaTime;

            Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;
            move.y = verticalVelocity;
            controller.Move(move * Time.deltaTime);

            // Qadam tovushi
            if (moving && controller.isGrounded)
            {
                stepTimer -= Time.deltaTime;
                if (stepTimer <= 0f)
                {
                    stepTimer = sprint ? 0.3f : 0.45f;
                    Sfx.Play2D(ProceduralAudio.Step ?? ProceduralAudio.Click, sprint ? 0.55f : 0.35f);
                }
            }
        }
    }
}
