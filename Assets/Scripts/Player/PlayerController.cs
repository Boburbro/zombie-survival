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
        [SerializeField] HeroRig[] heroes;               // GameSettings.HeroNames tartibida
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

        /// <summary>O'yinchi topshiriq ekranini yopgan. Hamma yopmaguncha birinchi to'lqin taymeri turadi.</summary>
        public NetworkVariable<bool> Briefed = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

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
        const float EyeHeight = 1.6f;
        PlayerCombat combat;
        HeroRig hero;
        Light downLight;      // yiqilganda gavdani yoritadigan kuchsiz nur (faqat o'zimizda)
        float downView;       // 0 = ko'zdan, 1 = tashqaridan ko'rinish
        float downYaw;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            health = GetComponent<PlayerHealth>();
            combat = GetComponent<PlayerCombat>();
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
            if (heroes == null || heroes.Length == 0) return;
            int k = Mathf.Abs(ColorIndex.Value) % heroes.Length;
            for (int i = 0; i < heroes.Length; i++) heroes[i].gameObject.SetActive(i == k);
            hero = heroes[k];
        }

        public void PlaySwing() { if (hero != null) hero.PlaySwing(); }

        void ApplyFlashlight()
        {
            if (flashlight != null) flashlight.enabled = FlashlightOn.Value && health.IsUp;
        }

        void Update()
        {
            bool down = !health.IsUp;
            // O'z tanamiz faqat yiqilganda ko'rinadi (kamera tashqariga chiqadi)
            bool showBody = down && downView > 0.15f; // kamera boshdan chiqqach
            if (IsOwner && body.gameObject.activeSelf != showBody) body.gameObject.SetActive(showBody);
            if (hero != null && body.gameObject.activeInHierarchy)
            {
                Vector3 step = transform.position - animLastPos; step.y = 0f;
                animSpeed = Mathf.Lerp(animSpeed, step.magnitude / Mathf.Max(Time.deltaTime, 0.0001f), Time.deltaTime * 8f);
                hero.SetState(animSpeed, health.IsDown.Value, health.IsDead.Value, IsReviving(), combat.HeldSlot.Value);
            }
            animLastPos = transform.position;
            if (flashlight != null) flashlight.enabled = FlashlightOn.Value && !down;

            if (!IsOwner) return;

            if (viewModel != null && viewModel.activeSelf == down) viewModel.SetActive(!down);
            UpdateDownView(down);
            if (down || HudUI.InputBlocked) return;

            Look();
            Move();
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                FlashlightOn.Value = !FlashlightOn.Value;
                Sfx.Play2D(ProceduralAudio.Click, 0.5f);
            }
        }

        /// <summary>Yonidagi yiqilgan sherigini tiriltirayotgan o'yinchi cho'kkalab o'tiradi.</summary>
        bool IsReviving()
        {
            if (!health.IsUp || animSpeed > 0.5f) return false;
            foreach (var p in PlayerHealth.All)
                if (p != health && p.IsDown.Value && p.GetComponent<RevivalSystem>().Progress.Value > 0f &&
                    Vector3.Distance(p.transform.position, transform.position) < RevivalSystem.ReviveRange) return true;
            return false;
        }

        /// <summary>Yiqilganda kamera ag'darilmaydi: ko'zdan silliq chiqib, tik holda qahramon atrofida sekin aylanadi.</summary>
        void UpdateDownView(bool down)
        {
            if (down && downView <= 0f) downYaw = 150f; // orqaga tortiladi: qahramon doim kadrda qoladi
            downView = Mathf.MoveTowards(downView, down ? 1f : 0f, Time.deltaTime / (down ? 1.1f : 0.35f));
            Vector3 eye = transform.position + Vector3.up * EyeHeight;
            Quaternion eyeRot = transform.rotation * Quaternion.Euler(pitch, 0f, 0f);
            if (downLight != null) downLight.enabled = downView > 0f;
            if (downView <= 0f) { cameraRoot.SetPositionAndRotation(eye, eyeRot); return; }

            if (downLight == null)
            {
                downLight = new GameObject("DownLight").AddComponent<Light>();
                downLight.transform.SetParent(transform, false);
                downLight.transform.localPosition = new Vector3(0.8f, 2.6f, 1.4f);
                downLight.type = LightType.Point; downLight.range = 7f; downLight.color = new Color(0.85f, 0.9f, 1f); downLight.shadows = LightShadows.Soft;
            }
            downLight.intensity = 9f * downView;

            bool dead = health.IsDead.Value;
            downYaw += Time.deltaTime * 10f;
            Vector3 focus = transform.position + Vector3.up * (dead ? 0.35f : 0.75f);
            // Orqadan, biroz tepadan boshlab atrofida aylanamiz; yo'lda devor bo'lsa kamera unga kirmaydi
            Vector3 dir = transform.rotation * Quaternion.Euler(0f, downYaw, 0f) * new Vector3(0f, dead ? 0.85f : 0.42f, 1f).normalized;
            float dist = dead ? 3.4f : 2.9f;
            foreach (var h in Physics.SphereCastAll(focus, 0.2f, dir, dist, ~0, QueryTriggerInteraction.Ignore))
                if (h.distance > 0f && h.collider.GetComponentInParent<NetworkObject>() == null) dist = Mathf.Min(dist, h.distance);
            Vector3 pos = focus + dir * Mathf.Max(0.9f, dist);
            float t = Mathf.SmoothStep(0f, 1f, downView);
            cameraRoot.SetPositionAndRotation(Vector3.Lerp(eye, pos, t), Quaternion.Slerp(eyeRot, Quaternion.LookRotation(focus - pos), t));
        }

        void Look()
        {
            if (Mouse.current == null) return;
            Vector2 delta = Mouse.current.delta.ReadValue() * GameSettings.Sensitivity;
            transform.Rotate(Vector3.up, delta.x);
            pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
            cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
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
