using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using ZombieSurvival.Core;
using ZombieSurvival.Inventory;
using ZombieSurvival.Player;

namespace ZombieSurvival.Network
{
    /// <summary>Lobbidagi bitta o'yinchi qatori (tarmoq orqali sinxronlanadi).</summary>
    public struct LobbyEntry : INetworkSerializable, IEquatable<LobbyEntry>
    {
        public ulong ClientId;
        public int ColorIndex;
        public bool Ready;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref ColorIndex);
            serializer.SerializeValue(ref Ready);
        }

        public bool Equals(LobbyEntry other) =>
            ClientId == other.ClientId && ColorIndex == other.ColorIndex && Ready == other.Ready;
    }

    /// <summary>
    /// Sessiya egasi: lobbi ro'yxati, o'yin boshlash, o'yinchilar va dushmanlarni sahnaga chiqarish.
    /// Host (server) tomonidan paydo qilinadi va sahna almashganda ham saqlanadi.
    /// Muhim qoida: lobbi va o'yin holatini faqat Host o'zgartiradi, Client faqat so'rov (RPC) yuboradi.
    /// </summary>
    public class SessionManager : NetworkBehaviour
    {
        public static SessionManager Instance { get; private set; }

        [SerializeField] GameObject playerPrefab;
        [SerializeField] GameObject directorPrefab;
        [SerializeField] GameObject pickupPrefab;

        public NetworkList<LobbyEntry> Lobby;
        public NetworkVariable<bool> InGame = new NetworkVariable<bool>(false);

        bool subscribed;

        void Awake()
        {
            // NetworkList Awake'da yaratilishi shart.
            Lobby = new NetworkList<LobbyEntry>();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (!IsServer) return;

            foreach (var id in NetworkManager.ConnectedClientsIds) AddEntry(id);
            NetworkManager.OnClientConnectedCallback += AddEntry;
            NetworkManager.OnClientDisconnectCallback += RemoveEntry;
            NetworkManager.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
            subscribed = true;
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
            if (subscribed && NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= AddEntry;
                NetworkManager.OnClientDisconnectCallback -= RemoveEntry;
                if (NetworkManager.SceneManager != null)
                    NetworkManager.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
            }
            subscribed = false;
        }

        // ---------------------------------------------------------------- Lobbi (server)

        void AddEntry(ulong clientId)
        {
            if (!IsServer) return;
            for (int i = 0; i < Lobby.Count; i++) if (Lobby[i].ClientId == clientId) return;

            // Birinchi bo'sh rangni beramiz.
            int color = 0;
            while (IsColorTaken(color, ulong.MaxValue) && color < 3) color++;
            Lobby.Add(new LobbyEntry
            {
                ClientId = clientId,
                ColorIndex = color,
                Ready = clientId == NetworkManager.ServerClientId // Host doim tayyor
            });
        }

        void RemoveEntry(ulong clientId)
        {
            if (!IsServer) return;
            for (int i = 0; i < Lobby.Count; i++)
            {
                if (Lobby[i].ClientId != clientId) continue;
                Lobby.RemoveAt(i);
                break;
            }
        }

        bool IsColorTaken(int color, ulong exceptClient)
        {
            for (int i = 0; i < Lobby.Count; i++)
                if (Lobby[i].ColorIndex == color && Lobby[i].ClientId != exceptClient) return true;
            return false;
        }

        public int ColorOf(ulong clientId)
        {
            for (int i = 0; i < Lobby.Count; i++) if (Lobby[i].ClientId == clientId) return Lobby[i].ColorIndex;
            return 0;
        }

        [Rpc(SendTo.Server)]
        public void SetColorRpc(int colorIndex, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (colorIndex < 0 || colorIndex >= GameSettings.HeroColors.Length) return;
            if (IsColorTaken(colorIndex, sender)) return;
            for (int i = 0; i < Lobby.Count; i++)
            {
                if (Lobby[i].ClientId != sender) continue;
                var e = Lobby[i];
                e.ColorIndex = colorIndex;
                Lobby[i] = e;
                break;
            }
        }

        [Rpc(SendTo.Server)]
        public void SetReadyRpc(bool ready, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            for (int i = 0; i < Lobby.Count; i++)
            {
                if (Lobby[i].ClientId != sender) continue;
                var e = Lobby[i];
                e.Ready = ready || sender == NetworkManager.ServerClientId;
                Lobby[i] = e;
                break;
            }
        }

        public bool AllReady()
        {
            for (int i = 0; i < Lobby.Count; i++) if (!Lobby[i].Ready) return false;
            return Lobby.Count > 0;
        }

        // ---------------------------------------------------------------- Sahna almashtirish (faqat Host)

        public void GoToLobby()
        {
            if (!IsServer) return;
            InGame.Value = false;
            NetworkManager.SceneManager.LoadScene(SceneNames.Lobby, LoadSceneMode.Single);
        }

        public void StartGame()
        {
            if (!IsServer) return;
            if (!AllReady()) return;
            InGame.Value = true;
            NetworkManager.SceneManager.LoadScene(SceneNames.Game, LoadSceneMode.Single);
        }

        /// <summary>Yakka o'yin ("New Game"): lobbisiz, darhol o'yinga.</summary>
        public void StartSolo()
        {
            if (!IsServer) return;
            InGame.Value = true;
            NetworkManager.SceneManager.LoadScene(SceneNames.Game, LoadSceneMode.Single);
        }

        /// <summary>Natija ekranidan keyin yangi raund (hamma qayta paydo bo'ladi).</summary>
        public void RestartGame()
        {
            if (!IsServer) return;
            InGame.Value = true;
            NetworkManager.SceneManager.LoadScene(SceneNames.Game, LoadSceneMode.Single);
        }

        // ---------------------------------------------------------------- O'yin sahnasini to'ldirish (server)

        void OnLoadEventCompleted(string sceneName, LoadSceneMode mode, List<ulong> clientsCompleted, List<ulong> clientsTimedOut)
        {
            if (!IsServer) return;
            if (sceneName == SceneNames.Game) SpawnGame(clientsCompleted);
        }

        void SpawnGame(List<ulong> clients)
        {
            var refs = SurvivalSceneRefs.Instance;
            if (refs == null)
            {
                Debug.LogError("[Session] SurvivalSceneRefs topilmadi: o'yin sahnasi to'g'ri qurilmagan.");
                return;
            }

            // Boshqaruvchi obyekt: GameManager, WaveManager, ZombieSpawner va boshqalar.
            var director = Instantiate(directorPrefab);
            director.GetComponent<NetworkObject>().Spawn(true);

            int i = 0;
            foreach (var clientId in clients)
            {
                var point = refs.playerSpawns[i % refs.playerSpawns.Length];
                i++;
                var go = Instantiate(playerPrefab, point.position, point.rotation);
                var no = go.GetComponent<NetworkObject>();
                no.SpawnAsPlayerObject(clientId, true);
                go.GetComponent<PlayerController>().ColorIndex.Value = ColorOf(clientId);
            }

            SpawnItems(refs);
        }

        void SpawnItems(SurvivalSceneRefs refs)
        {
            // Resurslar: generator uchun 3 batareya + 4 metall kerak, ortig'i zaxira sifatida.
            var kinds = new List<ItemKind>();
            Add(kinds, ItemKind.Battery, 4);
            Add(kinds, ItemKind.Metal, 5);
            Add(kinds, ItemKind.Keycard, 1);
            Add(kinds, ItemKind.Medkit, 4);
            Add(kinds, ItemKind.Food, 3);
            Add(kinds, ItemKind.Ammo, 4);

            var points = new List<Transform>(refs.itemSpawns);
            for (int i = points.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (points[i], points[j]) = (points[j], points[i]);
            }

            for (int i = 0; i < kinds.Count && i < points.Count; i++)
            {
                var go = Instantiate(pickupPrefab, points[i].position, Quaternion.identity);
                var no = go.GetComponent<NetworkObject>();
                no.Spawn(true);
                go.GetComponent<ItemPickup>().KindValue.Value = (int)kinds[i]; // spawn'dan keyin yoziladi
            }
        }

        static void Add(List<ItemKind> list, ItemKind kind, int count)
        {
            for (int i = 0; i < count; i++) list.Add(kind);
        }
    }
}
