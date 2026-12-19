using Unity.Netcode;
using UnityEngine;

namespace ZombieSurvival.Inventory
{
    /// <summary>
    /// O'yinchining shaxsiy buyumlari: o'q-dori va medkit. Qiymatlarni faqat server o'zgartiradi.
    /// (Batareya, metall va kalit-karta jamoaviy: GameManager'da saqlanadi.)
    /// </summary>
    public class InventoryManager : NetworkBehaviour
    {
        public const int MagSize = 30;
        public const int MaxReserve = 150;
        public const int MaxMedkits = 3;
        public const float ReloadTime = 1.6f;

        public NetworkVariable<int> Mag = new NetworkVariable<int>(MagSize);
        public NetworkVariable<int> Reserve = new NetworkVariable<int>(90);
        public NetworkVariable<int> Medkits = new NetworkVariable<int>(1);
        public NetworkVariable<bool> Reloading = new NetworkVariable<bool>(false);

        float reloadEndTime;

        void Update()
        {
            if (!IsServer || !Reloading.Value) return;
            if (Time.time < reloadEndTime) return;

            int need = MagSize - Mag.Value;
            int take = Mathf.Min(need, Reserve.Value);
            Mag.Value += take;
            Reserve.Value -= take;
            Reloading.Value = false;
        }

        public void ServerStartReload()
        {
            if (!IsServer || Reloading.Value) return;
            if (Mag.Value >= MagSize || Reserve.Value <= 0) return;
            Reloading.Value = true;
            reloadEndTime = Time.time + ReloadTime;
        }

        /// <summary>O'q-dori qo'shadi. Qaytadi: olinganmi (to'lib ketgan bo'lsa false).</summary>
        public bool ServerAddAmmo(int amount)
        {
            if (!IsServer || Reserve.Value >= MaxReserve) return false;
            Reserve.Value = Mathf.Min(MaxReserve, Reserve.Value + amount);
            return true;
        }

        public bool ServerAddMedkit()
        {
            if (!IsServer || Medkits.Value >= MaxMedkits) return false;
            Medkits.Value++;
            return true;
        }

        public bool ServerUseMedkit()
        {
            if (!IsServer || Medkits.Value <= 0) return false;
            Medkits.Value--;
            return true;
        }
    }
}
