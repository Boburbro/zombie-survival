using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ZombieSurvival.Player
{
    /// <summary>
    /// Salomatlik. Zarar, davolash va holatlarni faqat SERVER hisoblaydi (klient o'zi zararni belgilay olmaydi).
    /// Salomatlik 0 ga tushsa o'yinchi "yiqiladi" (IsDown): jamoadosh uni tiriltira oladi (RevivalSystem).
    /// Tik turgan jamoadosh qolmagan bo'lsa (yakka o'yin ham shunday) yiqilmasdan, darhol halok bo'ladi.
    /// Tiriltirilmasa BleedTime tugagach o'yinchi halok bo'ladi (IsDead).
    /// </summary>
    public class PlayerHealth : NetworkBehaviour
    {
        public const float MaxHealth = 100f;
        public const float BleedOutTime = 35f;

        public static readonly List<PlayerHealth> All = new List<PlayerHealth>();

        public NetworkVariable<float> Health = new NetworkVariable<float>(MaxHealth);
        public NetworkVariable<bool> IsDown = new NetworkVariable<bool>(false);
        public NetworkVariable<bool> IsDead = new NetworkVariable<bool>(false);
        public NetworkVariable<float> BleedTimeLeft = new NetworkVariable<float>(BleedOutTime);

        /// <summary>Faqat o'z o'yinchimizda: zarar olganda ishga tushadi (ekran qizarishi uchun).</summary>
        public event System.Action OnHurt;

        public bool IsUp => !IsDown.Value && !IsDead.Value;

        public override void OnNetworkSpawn()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
        }

        void Update()
        {
            if (!IsServer || !IsDown.Value || IsDead.Value) return;
            BleedTimeLeft.Value -= Time.deltaTime;
            if (BleedTimeLeft.Value <= 0f)
            {
                BleedTimeLeft.Value = 0f;
                IsDead.Value = true;
            }
        }

        /// <summary>Faqat server chaqiradi (zombi hujumi).</summary>
        public void TakeDamage(float amount)
        {
            if (!IsServer || !IsUp) return;
            Health.Value = Mathf.Max(0f, Health.Value - amount);
            HurtRpc();
            if (Health.Value <= 0f)
            {
                bool helper = false;
                foreach (var p in All) if (p != this && p.IsUp) { helper = true; break; }
                if (!helper) { IsDead.Value = true; return; }
                IsDown.Value = true;
                BleedTimeLeft.Value = BleedOutTime;
            }
        }

        public void Heal(float amount)
        {
            if (!IsServer || !IsUp) return;
            Health.Value = Mathf.Min(MaxHealth, Health.Value + amount);
        }

        /// <summary>Tiriltirish (RevivalSystem server tomonida chaqiradi).</summary>
        public void Revive(float healthAfter = 40f)
        {
            if (!IsServer || IsDead.Value) return;
            IsDown.Value = false;
            Health.Value = healthAfter;
            BleedTimeLeft.Value = BleedOutTime;
        }

        [Rpc(SendTo.Owner)]
        void HurtRpc()
        {
            OnHurt?.Invoke();
        }
    }
}
