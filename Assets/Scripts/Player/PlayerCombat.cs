using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using ZombieSurvival.Audio;
using ZombieSurvival.Core;
using ZombieSurvival.Inventory;
using ZombieSurvival.UI;
using ZombieSurvival.Zombies;

namespace ZombieSurvival.Player
{
    /// <summary>
    /// Jang: 1 = o'qotar qurol, 2 = lom (ikkalasi ham chap tugma), qayta o'qlash (R), medkit (H).
    /// Klient faqat "otdim" deb so'rov yuboradi; o'qning tegishi, zarar va o'q-dori hisobini SERVER qiladi.
    /// </summary>
    public class PlayerCombat : NetworkBehaviour
    {
        const float FireInterval = 0.12f;
        const float GunDamage = 20f;
        const float GunRange = 90f;
        const float AxeInterval = 0.85f;
        const float AxeWindup = 0.2f;   // qo'l ko'tarilgach zarba boshlanadigan payt (ovoz shu yerda)
        const float AxeImpact = 0.37f;  // lom nishonga tegadigan payt (zarar shu yerda)
        const float AxeDamage = 55f;
        const float AxeReach = 3.2f;

        [SerializeField] Transform gunModel;
        [SerializeField] Transform axeModel;
        [SerializeField] Animator meleeAnimator;   // qo'l + lom (birinchi shaxs)
        [SerializeField] Light muzzleLight;
        [SerializeField] Material tracerMaterial;

        /// <summary>Boshqalarga ko'rinadigan qurol: 1 = miltiq, 2 = lom.</summary>
        public NetworkVariable<int> HeldSlot = new NetworkVariable<int>(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        PlayerHealth health;
        PlayerController controller;
        InventoryManager inventory;

        // Mahalliy (owner) holat
        float nextFireLocal;
        float nextAxeLocal;
        float gunKick;
        float axeSwingT = -1f;
        bool axeSounded, axeStruck, slashNext;
        float hitStop, camKick, camKickSide;
        int slot = 1; // 1 = miltiq, 2 = lom
        float muzzleTimer;
        Vector3 gunBasePos;

        // Server holat
        float nextFireServer;
        float nextAxeServer;

        public int Slot => slot; // interfeys uchun: 1 = miltiq, 2 = lom
        public void DebugSlot(int s) { slot = s; }
        public void DebugSwing() { if (axeSwingT < 0f) StartSwing(); }
        /// <summary>Sinov uchun: animatsiyani berilgan fazada muzlatadi (phase &lt; 0 bo'lsa davom ettiradi).</summary>
        public void DebugPose(string state, float phase)
        {
            if (meleeAnimator == null) return;
            meleeAnimator.speed = phase < 0f ? 1f : 0f;
            meleeAnimator.Play(state, 0, Mathf.Max(0f, phase));
        }

        void Awake()
        {
            health = GetComponent<PlayerHealth>();
            controller = GetComponent<PlayerController>();
            inventory = GetComponent<InventoryManager>();
            if (gunModel != null) gunBasePos = gunModel.localPosition;
            if (axeModel != null) axeModel.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!IsOwner) return;
            if (HeldSlot.Value != slot) HeldSlot.Value = slot;
            AnimateViewModel();

            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (mouse == null || kb == null) return;
            if (!health.IsUp || HudUI.InputBlocked) return;

            var cam = controller.PlayerCamera.transform;

            // Qurol
            if (kb.digit1Key.wasPressedThisFrame) slot = 1;
            if (kb.digit2Key.wasPressedThisFrame) slot = 2;
            if (kb.qKey.wasPressedThisFrame) slot = slot == 1 ? 2 : 1;
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll > 0.1f || scroll < -0.1f) slot = slot == 1 ? 2 : 1;

            if (slot == 1 && mouse.leftButton.isPressed && Time.time >= nextFireLocal && !inventory.Reloading.Value)
            {
                if (inventory.Mag.Value > 0)
                {
                    nextFireLocal = Time.time + FireInterval;
                    Vector3 dir = cam.forward;
                    FireRpc(cam.position, dir);
                    gunKick = 1f;
                    muzzleTimer = 0.05f;
                    Sfx.Play2D(ProceduralAudio.Gunshot, 0.7f);
                }
                else if (mouse.leftButton.wasPressedThisFrame)
                {
                    Sfx.Play2D(ProceduralAudio.Click, 0.6f);
                    if (inventory.Reserve.Value > 0) ReloadRpc();
                }
            }

            if (slot == 1 && kb.rKey.wasPressedThisFrame && !inventory.Reloading.Value &&
                inventory.Mag.Value < InventoryManager.MagSize && inventory.Reserve.Value > 0)
            {
                Sfx.Play2D(ProceduralAudio.Reload, 0.6f);
                ReloadRpc();
            }

            // Lom
            if (slot == 2 && mouse.leftButton.isPressed && axeSwingT < 0f && Time.time >= nextAxeLocal) StartSwing();

            // Medkit
            if (kb.hKey.wasPressedThisFrame && inventory.Medkits.Value > 0 && health.Health.Value < PlayerHealth.MaxHealth)
                HealRpc();
        }

        void StartSwing()
        {
            nextAxeLocal = Time.time + AxeInterval;
            axeSwingT = 0f;
            axeSounded = axeStruck = false;
            // Tepadan va yon tomondan zarba navbatma-navbat keladi
            if (meleeAnimator != null && meleeAnimator.isActiveAndEnabled)
                meleeAnimator.CrossFadeInFixedTime(slashNext ? "Slash" : "Chop", 0.07f, 0, 0f);
            camKickSide = slashNext ? 1f : -0.3f;
            slashNext = !slashNext;
            SwingRpc();
        }

        [Rpc(SendTo.NotOwner)]
        void SwingRpc() => controller.PlaySwing();

        /// <summary>Zarba vaqtini yuritadi: siltash ovozi, keyin lom tekkan payt serverga so'rov.</summary>
        void UpdateSwing()
        {
            if (hitStop > 0f)
            {
                hitStop -= Time.deltaTime;
                if (hitStop <= 0f && meleeAnimator != null) meleeAnimator.speed = 1f;
                return;
            }
            if (axeSwingT < 0f) return;
            if (slot != 2 || !health.IsUp) { axeSwingT = -1f; return; }
            axeSwingT += Time.deltaTime;
            if (!axeSounded && axeSwingT >= AxeWindup)
            {
                axeSounded = true;
                Sfx.Play2D(ProceduralAudio.AxeSwing, 0.8f);
                if (Random.value < 0.7f) Sfx.Play2D(ProceduralAudio.Voice, 0.9f);
            }
            if (!axeStruck && axeSwingT >= AxeImpact)
            {
                axeStruck = true;
                var cam = controller.PlayerCamera.transform;
                AxeRpc(cam.position, cam.forward);
            }
            if (axeSwingT >= AxeInterval) axeSwingT = -1f;
        }

        void AnimateViewModel()
        {
            if (gunModel != null)
            {
                gunKick = Mathf.MoveTowards(gunKick, 0f, Time.deltaTime * 8f);
                gunModel.localPosition = gunBasePos + new Vector3(0f, gunKick * 0.015f, -gunKick * 0.06f);
                gunModel.gameObject.SetActive(slot == 1);
            }
            if (axeModel != null)
            {
                if (slot != 2 && hitStop > 0f && meleeAnimator != null) { hitStop = 0f; meleeAnimator.speed = 1f; }
                axeModel.gameObject.SetActive(slot == 2);
            }
            UpdateSwing();
            // Lom tekkanda kamera qisqa siltanadi
            camKick = Mathf.MoveTowards(camKick, 0f, Time.deltaTime * 6f);
            controller.PlayerCamera.transform.localRotation = Quaternion.Euler(camKick * 1.6f, camKick * camKickSide * 1.2f, camKick * camKickSide * -1.4f);
            if (muzzleLight != null)
            {
                muzzleTimer -= Time.deltaTime;
                muzzleLight.enabled = muzzleTimer > 0f;
            }
        }

        // ------------------------------------------------------------ Server tomoni

        [Rpc(SendTo.Server)]
        void FireRpc(Vector3 origin, Vector3 dir, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (!health.IsUp || inventory.Reloading.Value || inventory.Mag.Value <= 0) return;
            if (Time.time < nextFireServer) return;
            if (dir.sqrMagnitude < 0.5f) return;
            if ((origin - (transform.position + Vector3.up * 1.6f)).sqrMagnitude > 9f) return; // soxta boshlang'ich nuqta

            nextFireServer = Time.time + FireInterval * 0.85f;
            inventory.Mag.Value--;
            dir.Normalize();
            dir = (dir + Random.insideUnitSphere * 0.012f).normalized; // kichik sochilish

            Vector3 end = origin + dir * GunRange;
            // Zombi juda yaqin bo'lsa (kamera uning ichida) nur uni "ko'rmaydi": yaqin zonani alohida tekshiramiz
            ZombieAI close = null; float bestD = 1.6f;
            foreach (var c in Physics.OverlapSphere(origin, 1.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                var cz = c.GetComponentInParent<ZombieAI>();
                if (cz == null || cz.IsDeadNow) continue;
                Vector3 to = cz.transform.position + Vector3.up * 1.2f - origin;
                if (Vector3.Dot(to.normalized, dir) < 0.35f) continue;
                if (to.magnitude < bestD) { bestD = to.magnitude; close = cz; }
            }
            if (close != null)
            {
                close.ServerTakeDamage(GunDamage * 2f, OwnerClientId);
                ShotFxRpc(origin + dir * bestD);
                return;
            }
            if (Physics.Raycast(origin, dir, out RaycastHit hit, GunRange, ~0, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                var zombie = hit.collider.GetComponentInParent<ZombieAI>();
                if (zombie != null)
                {
                    bool headshot = hit.point.y > zombie.transform.position.y + zombie.HeadHeight;
                    zombie.ServerTakeDamage(headshot ? GunDamage * 2f : GunDamage, OwnerClientId);
                }
            }
            ShotFxRpc(end);
        }

        [Rpc(SendTo.Everyone)]
        void ShotFxRpc(Vector3 end)
        {
            Vector3 start = transform.position + Vector3.up * 1.45f + transform.forward * 0.6f + transform.right * 0.2f;
            if (IsOwner && controller.PlayerCamera != null)
            {
                var t = controller.PlayerCamera.transform;
                start = t.position + t.forward * 0.7f + t.right * 0.22f - t.up * 0.18f;
            }
            else
            {
                Sfx.Play3D(ProceduralAudio.Gunshot, start, 0.8f);
            }

            var go = new GameObject("Tracer");
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startWidth = 0.03f;
            lr.endWidth = 0.015f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (tracerMaterial != null) lr.material = tracerMaterial;
            Destroy(go, 0.05f);
        }

        [Rpc(SendTo.Server)]
        void ReloadRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (!health.IsUp) return;
            inventory.ServerStartReload();
        }

        [Rpc(SendTo.Server)]
        void AxeRpc(Vector3 origin, Vector3 dir, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (!health.IsUp || Time.time < nextAxeServer) return;
            if (dir.sqrMagnitude < 0.5f) return;
            nextAxeServer = Time.time + AxeInterval * 0.85f;
            dir.Normalize();

            int hits = 0;
            var cols = Physics.OverlapSphere(origin + dir * 1.2f, AxeReach * 0.6f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var c in cols)
            {
                var z = c.GetComponentInParent<ZombieAI>();
                if (z == null || z.IsDeadNow) continue;
                Vector3 to = z.transform.position + Vector3.up - origin;
                if (Vector3.Dot(to.normalized, dir) < 0.3f) continue;
                z.ServerTakeDamage(AxeDamage, OwnerClientId);
                hits++;
                if (hits >= 2) break;
            }
            AxeFxRpc(hits > 0);
        }

        [Rpc(SendTo.Everyone)]
        void AxeFxRpc(bool hit)
        {
            if (!IsOwner) { Sfx.Play3D(ProceduralAudio.AxeSwing, transform.position + Vector3.up, 0.7f); if (Random.value < 0.7f) Sfx.Play3D(ProceduralAudio.Voice, transform.position + Vector3.up, 0.8f); }
            if (hit && IsOwner)
            {
                camKick = 1f;
                if (axeSwingT >= 0f && meleeAnimator != null) { hitStop = 0.07f; meleeAnimator.speed = 0.05f; } // zarba og'irligi
            }
            if (hit) Sfx.Play3D(ProceduralAudio.MeleeHit, transform.position + transform.forward * 1.5f, 1f);
        }

        [Rpc(SendTo.Server)]
        void HealRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (!health.IsUp || health.Health.Value >= PlayerHealth.MaxHealth) return;
            if (!inventory.ServerUseMedkit()) return;
            health.Heal(50f);
            HealSoundRpc();
        }

        [Rpc(SendTo.Owner)]
        void HealSoundRpc()
        {
            Sfx.Play2D(ProceduralAudio.Heal, 0.8f);
        }
    }
}
