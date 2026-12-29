using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using ZombieSurvival.Audio;
using ZombieSurvival.Core;
using ZombieSurvival.Inventory;
using ZombieSurvival.Objectives;
using ZombieSurvival.UI;

namespace ZombieSurvival.Player
{
    /// <summary>
    /// E tugmasi: buyum olish, generatorni tuzatish, yiqilgan jamoadoshni tiriltirish.
    /// Klient faqat so'rov yuboradi (RPC); natijani server tekshiradi va hisoblaydi.
    /// </summary>
    public class PlayerInteraction : NetworkBehaviour
    {
        public const float PickupRange = 2.8f;
        public const float GeneratorRange = 4.5f;

        PlayerHealth health;
        InventoryManager inventory;
        PlayerStats stats;

        /// <summary>HUD'da ko'rsatiladigan maslahat matni (faqat o'z o'yinchimizda).</summary>
        public string Prompt { get; private set; } = "";

        PlayerHealth reviveTarget;
        bool revivingNow;

        void Awake()
        {
            health = GetComponent<PlayerHealth>();
            inventory = GetComponent<InventoryManager>();
            stats = GetComponent<PlayerStats>();
        }

        void Update()
        {
            if (!IsOwner) return;
            var kb = Keyboard.current;
            Prompt = "";

            if (!health.IsUp || HudUI.InputBlocked || kb == null)
            {
                StopReviving();
                return;
            }

            // 1) Yiqilgan jamoadosh yaqinda bo'lsa: E ni bosib turib tiriltirish.
            PlayerHealth down = FindDownedTeammate();
            if (down != null)
            {
                Prompt = Loc.T("[E] Bosib turing: sherigingizni tiriltirish", "[E] Hold to revive your teammate");
                if (kb.eKey.isPressed)
                {
                    if (!revivingNow || reviveTarget != down)
                    {
                        StopReviving();
                        reviveTarget = down;
                        revivingNow = true;
                        ReviveRpc(down.NetworkObject, true);
                    }
                }
                else StopReviving();
                return;
            }
            StopReviving();

            // 2) Buyum
            ItemPickup item = FindNearestItem();
            if (item != null)
            {
                Prompt = "[E] " + ItemPickup.DisplayName(item.Kind) + Loc.T(" olish", ": pick up");
                if (kb.eKey.wasPressedThisFrame) PickupRpc(item.NetworkObject);
                return;
            }

            // 3) Generator
            var refs = SurvivalSceneRefs.Instance;
            var gm = GameManager.Instance;
            if (refs != null && gm != null && refs.generatorPoint != null &&
                Vector3.Distance(transform.position, refs.generatorPoint.position) < GeneratorRange)
            {
                if (gm.GeneratorOn.Value) Prompt = Loc.T("Generator ishlayapti", "Generator is running");
                else
                {
                    Prompt = Loc.T("[E] Generatorni tuzatish", "[E] Repair the generator") + $"   ({Loc.T("batareya", "batteries")} {gm.Batteries.Value}/{GameManager.BatteriesNeeded}, {Loc.T("metall", "metal")} {gm.Metal.Value}/{GameManager.MetalNeeded})";
                    if (kb.eKey.wasPressedThisFrame) RepairRpc();
                }
            }
        }

        void StopReviving()
        {
            if (!revivingNow) return;
            if (reviveTarget != null && reviveTarget.IsSpawned) ReviveRpc(reviveTarget.NetworkObject, false);
            revivingNow = false;
            reviveTarget = null;
        }

        PlayerHealth FindDownedTeammate()
        {
            PlayerHealth best = null;
            float bestDist = RevivalSystem.ReviveRange;
            foreach (var p in PlayerHealth.All)
            {
                if (p == health || !p.IsDown.Value || p.IsDead.Value) continue;
                float d = Vector3.Distance(p.transform.position, transform.position);
                if (d < bestDist) { bestDist = d; best = p; }
            }
            return best;
        }

        ItemPickup FindNearestItem()
        {
            ItemPickup best = null;
            float bestDist = PickupRange;
            foreach (var it in ItemPickup.All)
            {
                if (it == null) continue;
                float d = Vector3.Distance(it.transform.position, transform.position);
                if (d < bestDist) { bestDist = d; best = it; }
            }
            return best;
        }

        // ------------------------------------------------------------ Server tomoni

        [Rpc(SendTo.Server)]
        void ReviveRpc(NetworkObjectReference target, bool holding, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != OwnerClientId) return;
            if (!target.TryGet(out var targetObj)) return;
            var rev = targetObj.GetComponent<RevivalSystem>();
            if (rev == null) return;
            if (holding && !health.IsUp) return;
            rev.ServerSetHolder(sender, holding);
        }

        [Rpc(SendTo.Server)]
        void PickupRpc(NetworkObjectReference itemRef, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (!health.IsUp) return;
            if (!itemRef.TryGet(out var obj)) return;
            var item = obj.GetComponent<ItemPickup>();
            if (item == null || item.Taken) return;
            if (Vector3.Distance(transform.position, obj.transform.position) > PickupRange + 1.5f) return;

            var gm = GameManager.Instance;
            bool ok = true;
            string msg = null;

            switch (item.Kind)
            {
                case ItemKind.Medkit:
                    ok = inventory.ServerAddMedkit();
                    if (!ok) msg = Loc.Both("Aptechka joyi to'la (ko'pi bilan 3 ta).", "Medkit slots are full (max 3).");
                    break;
                case ItemKind.Ammo:
                    ok = inventory.ServerAddAmmo(30);
                    if (!ok) msg = Loc.Both("O'q-dori to'la.", "Ammo is full.");
                    break;
                case ItemKind.Food:
                    health.Heal(25f);
                    break;
                case ItemKind.Battery:
                    gm.Batteries.Value++;
                    msg = PartsMessage(gm, Loc.Both("Batareya topildi", "Battery found"));
                    break;
                case ItemKind.Metal:
                    gm.Metal.Value++;
                    msg = PartsMessage(gm, Loc.Both("Metall topildi", "Metal scrap found"));
                    break;
                case ItemKind.Keycard:
                    gm.HasKeycard.Value = true;
                    gm.AnnounceRpc(gm.GeneratorOn.Value ? "Keycard found! Survive the remaining waves, then run to the helipad." : "Keycard found! Now get the generator running in the Safe Zone.");
                    break;
            }

            if (!ok)
            {
                if (msg != null) gm.AnnounceToRpc(msg, OwnerClientId);
                return;
            }

            item.Taken = true; // bir marta olinadi
            if (stats != null) stats.Items.Value++;
            if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(5);
            if (msg != null && item.Kind != ItemKind.Keycard) gm.AnnounceToRpc(msg, OwnerClientId);
            PickupSoundRpc();
            obj.Despawn(true);
        }

        /// <summary>Qism topilganda qolganini, hammasi yig'ilganda esa keyingi qadamni aytadi (butun jamoaga).</summary>
        static string PartsMessage(GameManager gm, string found)
        {
            int b = GameManager.BatteriesNeeded - gm.Batteries.Value, m = GameManager.MetalNeeded - gm.Metal.Value;
            if (gm.GeneratorOn.Value) return found;
            if (b <= 0 && m <= 0) { gm.AnnounceRpc("All parts collected! Repair the generator in the Safe Zone."); return null; }
            string need = (b > 0 ? $"{b} more batter{(b == 1 ? "y" : "ies")} (house yards)" : "") + (b > 0 && m > 0 ? ", " : "") + (m > 0 ? $"{m} more metal (streets)" : "");
            return Loc.Pick(found) + ". Still needed: " + need + ".";
        }

        [Rpc(SendTo.Owner)]
        void PickupSoundRpc()
        {
            Sfx.Play2D(ProceduralAudio.Pickup, 0.8f);
        }

        [Rpc(SendTo.Server)]
        void RepairRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (!health.IsUp) return;
            var gen = GeneratorSystem.Instance;
            if (gen != null) gen.ServerTryRepair(this, stats);
        }
    }
}
