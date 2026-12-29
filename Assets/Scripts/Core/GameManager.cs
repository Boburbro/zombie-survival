using System;
using Unity.Netcode;
using UnityEngine;
using ZombieSurvival.Audio;
using ZombieSurvival.Player;
using ZombieSurvival.WaveSystem;

namespace ZombieSurvival.Core
{
    public enum GameState { Menu, Lobby, Playing, Victory, Defeat }

    /// <summary>
    /// O'yin holati va missiya. Holatni faqat Host (server) o'zgartiradi, klientlar NetworkVariable orqali o'qiydi.
    /// G'alaba: generator ishlaydi + kalit-karta topilgan + 5 to'lqin tugagan + kamida bitta tirik o'yinchi evakuatsiya nuqtasida.
    /// Mag'lubiyat: barcha o'yinchilar yiqilgan/halok yoki missiya vaqti tugadi.
    /// </summary>
    public class GameManager : NetworkBehaviour
    {
        public static GameManager Instance { get; private set; }

        public const int BatteriesNeeded = 3;
        public const int MetalNeeded = 4;
        public const float MissionSeconds = 900f;
        const float EvacRadius = 7f;

        public NetworkVariable<GameState> State = new NetworkVariable<GameState>(GameState.Playing);
        public NetworkVariable<int> Batteries = new NetworkVariable<int>(0);
        public NetworkVariable<int> Metal = new NetworkVariable<int>(0);
        public NetworkVariable<bool> HasKeycard = new NetworkVariable<bool>(false);
        public NetworkVariable<bool> GeneratorOn = new NetworkVariable<bool>(false);
        public NetworkVariable<bool> EvacOpen = new NetworkVariable<bool>(false);
        public NetworkVariable<float> TimeLeft = new NetworkVariable<float>(MissionSeconds);

        /// <summary>Ekranda qisqa vaqt ko'rsatiladigan xabarlar uchun (HUD obuna bo'ladi).</summary>
        public static event Action<string> OnAnnouncement;

        float allDownTimer;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            State.OnValueChanged += OnStateChanged;
        }

        public override void OnNetworkDespawn()
        {
            State.OnValueChanged -= OnStateChanged;
            if (Instance == this) Instance = null;
        }

        void OnStateChanged(GameState previous, GameState now)
        {
            if (now == GameState.Victory) Sfx.Play2D(ProceduralAudio.Victory, 0.9f);
            else if (now == GameState.Defeat) Sfx.Play2D(ProceduralAudio.Defeat, 0.9f);
        }

        void Update()
        {
            if (!IsServer || State.Value != GameState.Playing) return;

            if (WaveManager.Instance != null && WaveManager.Instance.WaitingForBriefing) return; // hamma topshiriqni o'qib bo'lsin
            TimeLeft.Value = Mathf.Max(0f, TimeLeft.Value - Time.deltaTime);
            if (TimeLeft.Value <= 0f)
            {
                EndGame(GameState.Defeat, Loc.Both("Vaqt tugadi.", "Mission time ran out."));
                return;
            }

            // Barcha o'yinchilar yiqilgan yoki halok bo'lsa - mag'lubiyat.
            bool any = false, anyUp = false;
            foreach (var p in PlayerHealth.All)
            {
                any = true;
                if (p.IsUp) { anyUp = true; break; }
            }
            if (any && !anyUp)
            {
                allDownTimer += Time.deltaTime;
                if (allDownTimer > 4f) { EndGame(GameState.Defeat, Loc.Both("Butun jamoa halok bo'ldi.", "The whole team has fallen.")); return; }
            }
            else allDownTimer = 0f;

            // Evakuatsiya ochilishi
            var wm = WaveManager.Instance;
            bool open = GeneratorOn.Value && HasKeycard.Value && wm != null && wm.AllWavesDone.Value;
            if (open != EvacOpen.Value)
            {
                EvacOpen.Value = open;
                if (open) AnnounceRpc(Loc.Both("Evakuatsiya ochildi! Vertolyot maydoniga yuguring!", "Evacuation is open! Run to the helipad!"));
            }

            if (open && SurvivalSceneRefs.Instance != null && SurvivalSceneRefs.Instance.evacPoint != null)
            {
                Vector3 evac = SurvivalSceneRefs.Instance.evacPoint.position;
                foreach (var p in PlayerHealth.All)
                {
                    if (!p.IsUp) continue;
                    Vector3 d = p.transform.position - evac;
                    d.y = 0f;
                    if (d.magnitude < EvacRadius)
                    {
                        EndGame(GameState.Victory, Loc.Both("Evakuatsiya qilindingiz!", "Evacuated!"));
                        return;
                    }
                }
            }
        }

        void EndGame(GameState result, string reason)
        {
            if (!IsServer || State.Value != GameState.Playing) return;
            State.Value = result;
            AnnounceRpc(reason);
        }

        // ---------------------------------------------------------------- Xabarlar

        [Rpc(SendTo.Everyone)]
        public void AnnounceRpc(string message)
        {
            OnAnnouncement?.Invoke(message);
        }

        /// <summary>Xabar faqat bitta o'yinchiga ko'rsatiladi.</summary>
        [Rpc(SendTo.Everyone)]
        public void AnnounceToRpc(string message, ulong clientId)
        {
            if (NetworkManager.LocalClientId == clientId) OnAnnouncement?.Invoke(message);
        }

        [Rpc(SendTo.Everyone)]
        public void GeneratorSoundRpc()
        {
            Sfx.Play2D(ProceduralAudio.GeneratorOn, 0.9f);
        }
    }
}
