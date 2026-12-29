using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using ZombieSurvival.Core;
using ZombieSurvival.Objectives;

namespace ZombieSurvival.Player
{
    /// <summary>
    /// ORIGINAL IMKONIYAT 1: Team Revival.
    /// Yiqilgan o'yinchini jamoadosh E tugmasini bosib turib tiriltiradi. Bir necha jamoadosh bir vaqtda
    /// tiriltirsa jarayon tezlashadi. Hamma mantiq serverda; klient faqat "ushlab turibman" deb xabar beradi.
    /// </summary>
    [RequireComponent(typeof(PlayerHealth))]
    public class RevivalSystem : NetworkBehaviour
    {
        public const float ReviveSeconds = 4f;
        public const float ReviveRange = 3f;

        /// <summary>Yiqilgan o'yinchida: tiriltirish jarayoni (0..1). HUD ko'rsatadi.</summary>
        public NetworkVariable<float> Progress = new NetworkVariable<float>(0f);

        readonly HashSet<ulong> holders = new HashSet<ulong>();
        readonly List<ulong> toRemove = new List<ulong>();
        PlayerHealth health;

        void Awake()
        {
            health = GetComponent<PlayerHealth>();
        }

        /// <summary>Server: jamoadosh tiriltirishni boshladi yoki to'xtatdi.</summary>
        public void ServerSetHolder(ulong reviverClientId, bool holding)
        {
            if (!IsServer) return;
            if (holding) holders.Add(reviverClientId);
            else holders.Remove(reviverClientId);
        }

        void Update()
        {
            if (!IsServer) return;

            if (!health.IsDown.Value || health.IsDead.Value)
            {
                if (Progress.Value != 0f) Progress.Value = 0f;
                holders.Clear();
                return;
            }

            // Haqiqatan ham tiriltirayotganlarni sanaymiz (tirik va yaqin bo'lishi shart).
            toRemove.Clear();
            int active = 0;
            foreach (var id in holders)
            {
                var obj = NetworkManager.SpawnManager.GetPlayerNetworkObject(id);
                var h = obj != null ? obj.GetComponent<PlayerHealth>() : null;
                if (h == null || !h.IsUp || Vector3.Distance(h.transform.position, transform.position) > ReviveRange)
                {
                    toRemove.Add(id);
                    continue;
                }
                active++;
            }
            foreach (var id in toRemove) holders.Remove(id);

            if (active > 0)
            {
                Progress.Value = Mathf.Min(1f, Progress.Value + active * Time.deltaTime / ReviveSeconds);
                if (Progress.Value >= 1f)
                {
                    foreach (var id in holders)
                    {
                        var obj = NetworkManager.SpawnManager.GetPlayerNetworkObject(id);
                        if (obj != null && obj.TryGetComponent(out PlayerStats stats)) stats.Revives.Value++;
                    }
                    holders.Clear();
                    Progress.Value = 0f;
                    health.Revive();
                    if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(50);
                    if (GameManager.Instance != null) GameManager.Instance.AnnounceRpc(Loc.Both("Sherigingiz oyoqqa turdi!", "A teammate was revived!"));
                }
            }
            else if (Progress.Value > 0f)
            {
                Progress.Value = Mathf.Max(0f, Progress.Value - Time.deltaTime * 0.5f);
            }
        }
    }
}
