using System.Net;
using System.Net.Sockets;
using System.Text;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Core;
using ZombieSurvival.Network;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Lobbi: o'yinchilar ro'yxati, qahramon (rang) tanlash, Ready holati. Start tugmasini faqat Host bosadi
    /// va faqat hamma tayyor bo'lgandagina faol bo'ladi.
    /// </summary>
    public class LobbyUI : MonoBehaviour
    {
        Text playersText, ipText, hintText;
        Button readyButton, startButton, colorButton;
        Text readyLabel, colorLabel;
        float refreshTimer;

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            UIKit.EnsureEventSystem();
            Build();
        }

        void Build()
        {
            var canvas = UIKit.CreateCanvas("Lobby Canvas");
            var root = canvas.transform;
            Backgrounds.Create(root, Backgrounds.Lobby);

            var title = UIKit.Label(root, "LOBBY", 90, TextAnchor.MiddleCenter, UIKit.Accent);
            UIKit.Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(1200, 120));
            title.fontStyle = FontStyle.Bold;

            var panel = UIKit.Panel(root, "Panel", UIKit.PanelColor);
            UIKit.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0, -50), new Vector2(1100, 700));

            ipText = UIKit.Label(panel, "", 28, TextAnchor.MiddleCenter, UIKit.TextColor);
            UIKit.Place(ipText.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(1000, 50));

            UIKit.Label(panel, "SURVIVORS", 30, TextAnchor.MiddleLeft, UIKit.Accent)
                .rectTransform.SetPlace(new Vector2(0, 1), new Vector2(50, -90), new Vector2(400, 40));
            playersText = UIKit.Label(panel, "", 34, TextAnchor.UpperLeft, Color.white);
            UIKit.Place(playersText.rectTransform, new Vector2(0, 1), new Vector2(50, -140), new Vector2(1000, 240));

            colorButton = UIKit.MakeButton(panel, "", CycleColor, 28);
            colorLabel = colorButton.GetComponentInChildren<Text>();
            UIKit.Place(colorButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(-280, 230), new Vector2(480, 70));

            readyButton = UIKit.MakeButton(panel, "", ToggleReady, 30);
            readyLabel = readyButton.GetComponentInChildren<Text>();
            UIKit.Place(readyButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(280, 230), new Vector2(480, 70));

            startButton = UIKit.MakeButton(panel, "START GAME", () => SessionManager.Instance.StartGame(), 36);
            UIKit.Place(startButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0, 130), new Vector2(700, 80));

            hintText = UIKit.Label(panel, "", 24, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.65f));
            UIKit.Place(hintText.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(1000, 40));

            var leave = UIKit.MakeButton(panel, "Leave Room", () => NetworkManagerController.Instance.Disconnect(), 26);
            UIKit.Place(leave.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(300, 52));
        }

        void Update()
        {
            refreshTimer -= Time.deltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.2f;

            var nm = NetworkManager.Singleton;
            var session = SessionManager.Instance;
            if (nm == null || session == null || !session.IsSpawned) { hintText.text = "Connecting to room..."; return; }

            bool host = nm.IsServer;
            ipText.text = host
                ? $"Room address for friends:  <color=#f28c26>{LocalIPv4()}:{NetworkManagerController.DefaultPort}</color>   (same Wi-Fi / LAN)"
                : "Connected to the host. Choose your hero and press Ready.";

            var sb = new StringBuilder();
            ulong me = nm.LocalClientId;
            bool meReady = false;
            int myColor = 0;
            for (int i = 0; i < session.Lobby.Count; i++)
            {
                var e = session.Lobby[i];
                string hex = ColorUtility.ToHtmlStringRGB(GameSettings.HeroColor(e.ColorIndex));
                string tag = e.ClientId == NetworkManager.ServerClientId ? "  (host)" : "";
                string you = e.ClientId == me ? "  <color=#f28c26>< you</color>" : "";
                string ready = e.Ready ? "<color=#6fdc6f>READY</color>" : "<color=#aaaaaa>not ready</color>";
                sb.AppendLine($"<color=#{hex}>■</color> {GameSettings.HeroName(e.ColorIndex),-8}{tag}   {ready}{you}");
                if (e.ClientId == me) { meReady = e.Ready; myColor = e.ColorIndex; }
            }
            playersText.text = sb.ToString();

            colorLabel.text = "Hero: " + GameSettings.HeroName(myColor) + "  (click to change)";
            readyLabel.text = meReady ? "Ready ✔" : "Ready";
            readyButton.gameObject.SetActive(!host);

            startButton.gameObject.SetActive(host);
            bool all = session.AllReady();
            startButton.interactable = all;
            hintText.text = host
                ? (all ? "Everyone is ready." : "Waiting for all players to press Ready...")
                : "Waiting for the host to start the game...";
        }

        void CycleColor()
        {
            var session = SessionManager.Instance;
            if (session == null) return;
            int current = session.ColorOf(NetworkManager.Singleton.LocalClientId);
            for (int step = 1; step <= GameSettings.HeroColors.Length; step++)
            {
                int next = (current + step) % GameSettings.HeroColors.Length;
                bool taken = false;
                for (int i = 0; i < session.Lobby.Count; i++)
                    if (session.Lobby[i].ColorIndex == next && session.Lobby[i].ClientId != NetworkManager.Singleton.LocalClientId) taken = true;
                if (taken) continue;
                session.SetColorRpc(next);
                return;
            }
        }

        void ToggleReady()
        {
            var session = SessionManager.Instance;
            if (session == null) return;
            bool current = false;
            for (int i = 0; i < session.Lobby.Count; i++)
                if (session.Lobby[i].ClientId == NetworkManager.Singleton.LocalClientId) current = session.Lobby[i].Ready;
            session.SetReadyRpc(!current);
        }

        /// <summary>Do'stlar ulanishi uchun shu kompyuterning LAN manzili.</summary>
        static string LocalIPv4()
        {
            try
            {
                using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0))
                {
                    socket.Connect("8.8.8.8", 65530); // paket yuborilmaydi, faqat chiqish interfeysi aniqlanadi
                    if (socket.LocalEndPoint is IPEndPoint ep) return ep.Address.ToString();
                }
            }
            catch { /* tarmoq yo'q bo'lsa pastdagi usulga o'tamiz */ }

            foreach (var ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                if (ip.AddressFamily == AddressFamily.InterNetwork) return ip.ToString();
            return "127.0.0.1";
        }
    }
}
