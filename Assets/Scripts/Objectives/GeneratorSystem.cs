using Unity.Netcode;
using UnityEngine;
using ZombieSurvival.Core;
using ZombieSurvival.Player;

namespace ZombieSurvival.Objectives
{
    /// <summary>
    /// ORIGINAL IMKONIYAT 2: Generator Repair.
    /// Jamoa batareya va metall yig'adi, o'yinchi generator oldida E ni bosadi. Resurs yetarli bo'lsa
    /// generator ishga tushadi (hamma klientda yorug'lik yonadi) va evakuatsiya shartlaridan biri bajariladi.
    /// </summary>
    public class GeneratorSystem : NetworkBehaviour
    {
        public static GeneratorSystem Instance { get; private set; }

        public override void OnNetworkSpawn() { Instance = this; }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Faqat server: tuzatishga urinish.</summary>
        public void ServerTryRepair(PlayerInteraction who, PlayerStats stats)
        {
            if (!IsServer) return;
            var gm = GameManager.Instance;
            var refs = SurvivalSceneRefs.Instance;
            if (gm == null || refs == null || refs.generatorPoint == null) return;
            if (gm.GeneratorOn.Value) return;

            if (Vector3.Distance(who.transform.position, refs.generatorPoint.position) > PlayerInteraction.GeneratorRange + 1.5f)
                return;

            if (gm.Batteries.Value < GameManager.BatteriesNeeded || gm.Metal.Value < GameManager.MetalNeeded)
            {
                int needB = Mathf.Max(0, GameManager.BatteriesNeeded - gm.Batteries.Value);
                int needM = Mathf.Max(0, GameManager.MetalNeeded - gm.Metal.Value);
                gm.AnnounceToRpc(Loc.Both($"Qismlar yetarli emas! Yana {needB} batareya va {needM} metall kerak.", $"Not enough parts! Still need {needB} batteries and {needM} metal."), who.OwnerClientId);
                return;
            }

            gm.Batteries.Value -= GameManager.BatteriesNeeded;
            gm.Metal.Value -= GameManager.MetalNeeded;
            gm.GeneratorOn.Value = true;
            if (stats != null) stats.Repairs.Value++;
            if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(200);
            gm.AnnounceRpc(gm.HasKeycard.Value ? "Generator repaired! Survive the remaining waves, then run to the helipad." : "Generator repaired! Now find the keycard in the Old Cemetery.");
            gm.GeneratorSoundRpc();
        }
    }
}
