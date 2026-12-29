using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using ZombieSurvival.Core;
using ZombieSurvival.Player;
using ZombieSurvival.Zombies;

namespace ZombieSurvival.WaveSystem
{
    public enum WavePhase { Prep, Fighting, Break, Done }

    /// <summary>
    /// To'lqinlar tizimi: 5 ta to'lqin (5, 8, 12, 16, 20 zombi). To'lqin raqami, qolgan zombilar va taymer
    /// Host (server) tomonidan boshqariladi va NetworkVariable orqali hamma klientlarga ko'rinadi.
    /// </summary>
    public class WaveManager : NetworkBehaviour
    {
        public static WaveManager Instance { get; private set; }

        public const int TotalWaves = 5;
        const float PrepTime = 25f;
        const float BreakTime = 15f;
        const int MaxAliveAtOnce = 12;
        static readonly int[] WaveSizes = { 5, 8, 12, 16, 20 };
        static readonly string[] WaveNames =
        {
            Loc.Both("Birinchi to'qnashuv", "First Contact"),
            Loc.Both("Xavf yaqin", "The Threat"),
            Loc.Both("Tungi hujum", "Night Attack"),
            Loc.Both("To'da", "The Horde"),
            Loc.Both("So'nggi imkon", "Final Escape"),
        };

        public NetworkVariable<int> Wave = new NetworkVariable<int>(0);
        public NetworkVariable<WavePhase> Phase = new NetworkVariable<WavePhase>(WavePhase.Prep);
        public NetworkVariable<float> Countdown = new NetworkVariable<float>(PrepTime);
        public NetworkVariable<int> ZombiesLeft = new NetworkVariable<int>(0);
        public NetworkVariable<bool> AllWavesDone = new NetworkVariable<bool>(false);

        const float BriefingMaxWait = 60f; // kimdir oynani ochiq qoldirsa ham o'yin boshlanadi
        float briefingWait;

        /// <summary>Server: kimdir hali topshiriq ekranini o'qiyapti, taymerlar turadi.</summary>
        public bool WaitingForBriefing => Phase.Value == WavePhase.Prep && briefingWait < BriefingMaxWait && AnyoneReading();

        public static bool AnyoneReading()
        {
            if (PlayerHealth.All.Count == 0) return true;
            foreach (var p in PlayerHealth.All) if (!p.GetComponent<PlayerController>().Briefed.Value) return true;
            return false;
        }

        ZombieSpawner spawner;
        readonly Queue<ZombieType> queue = new Queue<ZombieType>();
        float spawnTimer;

        public static string NameOfWave(int wave) =>
            wave >= 1 && wave <= WaveNames.Length ? Loc.Pick(WaveNames[wave - 1]) : "";

        void Awake()
        {
            spawner = GetComponent<ZombieSpawner>();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer)
            {
                Phase.Value = WavePhase.Prep;
                Countdown.Value = PrepTime;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (!IsServer) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.State.Value != GameState.Playing) return;

            switch (Phase.Value)
            {
                case WavePhase.Prep:
                    if (WaitingForBriefing) { briefingWait += Time.deltaTime; break; }
                    Countdown.Value -= Time.deltaTime;
                    if (Countdown.Value <= 0f) StartWave(1);
                    break;

                case WavePhase.Fighting:
                    TickFighting();
                    break;

                case WavePhase.Break:
                    Countdown.Value -= Time.deltaTime;
                    if (Countdown.Value <= 0f) StartWave(Wave.Value + 1);
                    break;
            }
        }

        void StartWave(int number)
        {
            Wave.Value = number;
            Phase.Value = WavePhase.Fighting;

            // Ko'proq o'yinchi = ko'proq zombi (2 o'yinchiga moslangan asos).
            int players = Mathf.Max(1, PlayerHealth.All.Count);
            float scale = 1f + 0.25f * Mathf.Max(0, players - 2);
            int total = Mathf.CeilToInt(WaveSizes[number - 1] * scale);

            queue.Clear();
            int runners = number >= 3 ? Mathf.RoundToInt(total * (number == 3 ? 0.33f : 0.4f)) : 0;
            int tanks = number == 4 ? 1 : (number == 5 ? 2 : 0);
            for (int i = 0; i < tanks; i++) queue.Enqueue(ZombieType.Tank);
            for (int i = 0; i < runners; i++) queue.Enqueue(ZombieType.Runner);
            while (queue.Count < total) queue.Enqueue(ZombieType.Walker);

            ZombiesLeft.Value = queue.Count;
            spawnTimer = 0.5f;
            GameManager.Instance?.AnnounceRpc(Loc.Both($"{number}-to'lqin boshlandi!", $"Wave {number} has started!"));
        }

        void TickFighting()
        {
            spawnTimer -= Time.deltaTime;
            int alive = ZombieAI.AliveCount;

            if (queue.Count > 0 && spawnTimer <= 0f && alive < MaxAliveAtOnce)
            {
                spawnTimer = 0.9f;
                if (spawner.ServerSpawn(queue.Peek())) queue.Dequeue();
            }

            int left = queue.Count + alive;
            if (ZombiesLeft.Value != left) ZombiesLeft.Value = left;

            if (queue.Count == 0 && alive == 0)
            {
                if (Wave.Value >= TotalWaves)
                {
                    Phase.Value = WavePhase.Done;
                    AllWavesDone.Value = true;
                    GameManager.Instance?.AnnounceRpc(Loc.Both("Hamma to'lqinlardan omon qoldingiz! Qolgan vazifalarni bajaring.", "All waves survived! Finish the remaining objectives."));
                }
                else
                {
                    Phase.Value = WavePhase.Break;
                    Countdown.Value = BreakTime;
                    GameManager.Instance?.AnnounceRpc(Loc.Both($"{Wave.Value}-to'lqin yengildi!", $"Wave {Wave.Value} cleared!"));
                }
            }
        }
    }
}
