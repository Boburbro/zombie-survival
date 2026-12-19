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
    /// Jang: o'qotar qurol (sichqoncha chap, hitscan), bolta (o'ng tugma), qayta o'qlash (R), medkit (H).
    /// Klient faqat "otdim" deb so'rov yuboradi; o'qning tegishi, zarar va o'q-dori hisobini SERVER qiladi.
    /// </summary>
    public class PlayerCombat : NetworkBehaviour
    {
        const float FireInterval = 0.12f;
        const float GunDamage = 20f;
        const float GunRange = 90f;
        const float AxeInterval = 0.75f;
        const float AxeDamage = 55f;
        const float AxeReach = 3.2f;

        [SerializeField] Transform gunModel;
        [SerializeField] Transform axeModel;
        [SerializeField] Light muzzleLight;
        [SerializeField] Material tracerMaterial;

        PlayerHealth health;
        PlayerController controller;
        InventoryManager inventory;

        // Mahalliy (owner) holat
        float nextFireLocal;
        float nextAxeLocal;
        float gunKick;
        float axeSwingT = -1f;
        int slot = 1; // 1 = miltiq, 2 = bolta
        float muzzleTimer;
        Vector3 gunBasePos, axeBasePos;

        // Server holat
        float nextFireServer;
        float nextAxeServer;

        public void DebugSlot(int s) { slot = s; }
        public void DebugSwing() { axeSwingT = 0f; }

        void Awake()
        {
            health = GetComponent<PlayerHealth>();
            controller = GetComponent<PlayerController>();
            inventory = GetComponent<InventoryManager>();
            if (gunModel != null) gunBasePos = gunModel.localPosition;
            if (axeModel != null) { axeBasePos = axeModel.localPosition; axeModel.gameObject.SetActive(false); }
        }

        void Update()
        {
            if (!IsOwner) return;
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

            // Bolta
            if (slot == 2 && mouse.leftButton.isPressed && axeSwingT < 0f && Time.time >= nextAxeLocal)
            {
                nextAxeLocal = Time.time + AxeInterval;
                axeSwingT = 0f;
                Sfx.Play2D(ProceduralAudio.AxeSwing, 0.8f);
                if (Random.value < 0.7f) Sfx.Play2D(ProceduralAudio.Voice, 0.9f);
                AxeRpc(cam.position, cam.forward);
            }

            // Medkit
            if (kb.hKey.wasPressedThisFrame && inventory.Medkits.Value > 0 && health.Health.Value < PlayerHealth.MaxHealth)
                HealRpc();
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
                axeModel.gameObject.SetActive(slot == 2);
                float pitch = -30f, roll = -15f, yawOff = 0f;
                Vector3 shift = Vector3.zero;
                if (axeSwingT >= 0f)
                {
                    axeSwingT += Time.deltaTime / 0.5f;
                    float t = Mathf.Clamp01(axeSwingT);
                    if (t < 0.3f)            // qo'lni orqaga/yuqoriga ko'tarish
                    {
                        float k = Mathf.SmoothStep(0f, 1f, t / 0.3f);
                        pitch = Mathf.Lerp(-30f, -85f, k); roll = Mathf.Lerp(-15f, -40f, k); yawOff = Mathf.Lerp(0f, 12f, k);
                        shift = new Vector3(0.05f * k, 0.06f * k, -0.05f * k);
                    }
                    else if (t < 0.52f)      // tez zarba (diagonal pastga)
                    {
                        float k = (t - 0.3f) / 0.22f; k = k * k;
                        pitch = Mathf.Lerp(-85f, 45f, k); roll = Mathf.Lerp(-40f, 15f, k); yawOff = Mathf.Lerp(12f, -22f, k);
                        shift = Vector3.Lerp(new Vector3(0.05f, 0.06f, -0.05f), new Vector3(-0.1f, -0.06f, 0.08f), k);
                    }
                    else                     // qaytish
                    {
                        float k = Mathf.SmoothStep(0f, 1f, (t - 0.52f) / 0.48f);
                        pitch = Mathf.Lerp(45f, -30f, k); roll = Mathf.Lerp(15f, -15f, k); yawOff = Mathf.Lerp(-22f, 0f, k);
                        shift = Vector3.Lerp(new Vector3(-0.1f, -0.06f, 0.08f), Vector3.zero, k);
                    }
                    if (axeSwingT >= 1f) axeSwingT = -1f;
                }
                axeModel.localPosition = axeBasePos + shift;
                axeModel.localRotation = Quaternion.Euler(pitch, yawOff, roll);
            }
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
