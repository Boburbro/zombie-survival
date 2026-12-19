using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using ZombieSurvival.Core;

namespace ZombieSurvival.Network
{
    /// <summary>
    /// Host/Client boshlash, ulanish xatolari va menyuga qaytish.
    /// Unity'ning NetworkManager komponenti bilan bir xil narsa emas: bu uning ustidagi o'zimiz yozgan qatlam.
    /// Birinchi sahnadagi (MainMenu) NetworkManager bilan bir obyektda turadi va sahnalar orasida saqlanadi.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public class NetworkManagerController : MonoBehaviour
    {
        public static NetworkManagerController Instance { get; private set; }

        public const ushort DefaultPort = 7777;
        public const int MaxPlayers = 3;

        /// <summary>Menyuga qaytganda ko'rsatiladigan xabar (masalan, "Host chiqib ketdi").</summary>
        public static string PendingMessage = "";

        [Tooltip("Tarmoq orqali paydo bo'ladigan barcha prefablar (Host va Client'da bir xil bo'lishi shart).")]
        [SerializeField] List<GameObject> networkPrefabs = new List<GameObject>();
        [SerializeField] GameObject sessionManagerPrefab;

        NetworkManager nm;
        bool returning;
        Coroutine watchdog;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Application.runInBackground = true; // bir nechta oynada sinash uchun muhim
            DontDestroyOnLoad(gameObject);
            AudioListener.volume = GameSettings.MasterVolume;

            nm = GetComponent<NetworkManager>();
            foreach (var prefab in networkPrefabs)
            {
                if (prefab == null) continue;
                var no = prefab.GetComponent<NetworkObject>();
                if (no == null || no.PrefabIdHash == 0)
                {
                    Debug.LogError($"[Network] '{prefab.name}' prefabida NetworkObject yo'q yoki hash=0. Menu: Zombie Survival > Build Everything.");
                    continue;
                }
                nm.AddNetworkPrefab(prefab);
            }

            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnClientDisconnectCallback += OnClientDisconnected;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (nm != null)
            {
                nm.OnClientConnectedCallback -= OnClientConnected;
                nm.OnClientDisconnectCallback -= OnClientDisconnected;
            }
        }

        // ---------------------------------------------------------------- Host / Client

        public bool StartHost(ushort port = DefaultPort)
        {
            var transport = nm.GetComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", port, "0.0.0.0"); // 0.0.0.0: LAN'dan ulanishga ruxsat
            nm.ConnectionApprovalCallback = ApproveConnection;
            if (!nm.StartHost())
            {
                PendingMessage = "Host ochilmadi. Port band bo'lishi mumkin.";
                return false;
            }
            var sm = Instantiate(sessionManagerPrefab);
            sm.GetComponent<NetworkObject>().Spawn(false);
            return true;
        }

        public bool StartClient(string ip, ushort port = DefaultPort)
        {
            ip = (ip ?? "").Trim();
            if (string.IsNullOrEmpty(ip))
            {
                PendingMessage = "IP manzil kiritilmagan.";
                return false;
            }
            var transport = nm.GetComponent<UnityTransport>();
            transport.MaxConnectAttempts = 4;   // noto'g'ri IP'da uzoq kutib qolmaslik uchun
            transport.ConnectTimeoutMS = 1500;
            transport.SetConnectionData(ip, port);
            if (!nm.StartClient())
            {
                PendingMessage = "Ulanishni boshlab bo'lmadi.";
                return false;
            }
            watchdog = StartCoroutine(ConnectWatchdog());
            return true;
        }

        IEnumerator ConnectWatchdog()
        {
            float t = 0f;
            while (t < 10f)
            {
                if (nm.IsConnectedClient) yield break;
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            if (!nm.IsConnectedClient) ReturnToMenu("Ulanib bo'lmadi: server topilmadi yoki IP noto'g'ri.");
        }

        void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false; // o'yinchilarni SessionManager o'zi paydo qiladi
            response.Pending = false;

            var session = SessionManager.Instance;
            if (session != null && session.InGame.Value)
            {
                response.Approved = false;
                response.Reason = "O'yin allaqachon boshlangan.";
                return;
            }
            if (nm.ConnectedClientsIds.Count >= MaxPlayers)
            {
                response.Approved = false;
                response.Reason = "Xona to'lgan (maksimum 3 o'yinchi).";
                return;
            }
            response.Approved = true;
        }

        // ---------------------------------------------------------------- Uzilishlar

        void OnClientConnected(ulong clientId)
        {
            if (nm.IsClient && !nm.IsServer && clientId == nm.LocalClientId && watchdog != null)
            {
                StopCoroutine(watchdog);
                watchdog = null;
            }
        }

        void OnClientDisconnected(ulong clientId)
        {
            // Host uchun boshqa o'yinchi chiqib ketishi odatiy hodisa: o'yin davom etadi.
            if (nm.IsServer) return;

            // Klient: serverdan uzildik yoki ulanish rad etildi.
            string reason = string.IsNullOrEmpty(nm.DisconnectReason)
                ? "Server bilan aloqa uzildi (Host chiqib ketgan bo'lishi mumkin)."
                : nm.DisconnectReason;
            ReturnToMenu(reason);
        }

        public void Disconnect() => ReturnToMenu("");

        /// <summary>Tarmoqni to'xtatib, bosh menyuga qaytadi. Yangi NetworkManager menyu sahnasidan yaratiladi.</summary>
        public void ReturnToMenu(string message)
        {
            if (returning) return;
            returning = true;
            if (!string.IsNullOrEmpty(message)) PendingMessage = message;

            if (nm != null && nm.IsListening) nm.Shutdown();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var go = gameObject;
            Instance = null;
            UnityEngine.SceneManagement.SceneManager.LoadScene(SceneNames.MainMenu);
            Destroy(go);
        }
    }
}
