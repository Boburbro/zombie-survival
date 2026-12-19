using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Network;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Bosh menyu: New Game (yakka), Multiplayer (xona ochish yoki IP orqali qo'shilish), Settings, How to Play, Quit.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        GameObject mainPanel, multiPanel, howPanel, settingsPanel;
        Text statusText;
        InputField ipField;
        Button joinButton, hostButton, soloButton;

        void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            UIKit.EnsureEventSystem();
            Build();

            if (!string.IsNullOrEmpty(NetworkManagerController.PendingMessage))
            {
                ShowPanel(multiPanel);
                SetStatus(NetworkManagerController.PendingMessage, true);
                NetworkManagerController.PendingMessage = "";
            }
        }

        void Build()
        {
            var canvas = UIKit.CreateCanvas("Menu Canvas");
            var root = canvas.transform;
            Backgrounds.Create(root, Backgrounds.Menu);

            // Sarlavha
            var title = UIKit.Label(root, "ZOMBIE SURVIVAL", 120, TextAnchor.MiddleCenter, UIKit.Accent);
            UIKit.Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(1600, 150));
            title.fontStyle = FontStyle.Bold;
            title.gameObject.AddComponent<Shadow>();
            var sub = UIKit.Label(root, "SURVIVE TOGETHER.  ESCAPE TOGETHER.", 34, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.75f));
            UIKit.Place(sub.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -240), new Vector2(1600, 50));

            mainPanel = MakePanel(root, 620, 640);
            AddButton(mainPanel, "New Game (solo)", 0, OnNewGame);
            AddButton(mainPanel, "Multiplayer", 1, () => ShowPanel(multiPanel));
            AddButton(mainPanel, "Settings", 2, () => ShowPanel(settingsPanel));
            AddButton(mainPanel, "How to Play", 3, () => ShowPanel(howPanel));
            AddButton(mainPanel, "Quit", 4, Quit);

            // Multiplayer
            multiPanel = MakePanel(root, 860, 680);
            var mt = UIKit.Label(multiPanel.transform, "MULTIPLAYER  (same Wi-Fi / LAN)", 36, TextAnchor.MiddleCenter, UIKit.Accent);
            UIKit.Place(mt.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(800, 50));
            hostButton = AddButton(multiPanel, "Create Room (Host)", 0, OnHost, 90);
            var l = UIKit.Label(multiPanel.transform, "Or join a friend's room - enter the Host IP:", 26, TextAnchor.MiddleCenter, UIKit.TextColor);
            UIKit.Place(l.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -290), new Vector2(800, 40));
            ipField = UIKit.MakeInput(multiPanel.transform, "192.168.x.x", "127.0.0.1");
            UIKit.Place(ipField.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0, -340), new Vector2(520, 60));
            joinButton = AddButton(multiPanel, "Join Room (Client)", 0, OnJoin, 430);
            statusText = UIKit.Label(multiPanel.transform, "", 26, TextAnchor.MiddleCenter, UIKit.TextColor);
            UIKit.Place(statusText.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(800, 80));
            var back = UIKit.MakeButton(multiPanel.transform, "Back", () => ShowPanel(mainPanel));
            UIKit.Place(back.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(300, 56));

            // How to play
            howPanel = MakePanel(root, 1100, 760);
            var ht = UIKit.Label(howPanel.transform,
                "<color=#f28c26><b>HOW TO PLAY</b></color>\n\n" +
                "The city has fallen. You and up to two friends are stuck in an abandoned shelter.\n\n" +
                "1. Find <b>3 batteries</b> and <b>4 metal scraps</b>, then repair the generator (E).\n" +
                "2. Find the <b>keycard</b>.\n" +
                "3. Survive <b>5 zombie waves</b>. Use medkits, ammo and your axe.\n" +
                "4. If a teammate goes down, hold <b>E</b> next to them to revive them.\n" +
                "5. When everything is done, reach the <b>helipad</b> together to win.\n\n" +
                "<b>Controls</b>\nWASD move · Shift sprint · Space jump · Mouse look\n" +
                "Left click shoot · Right click axe · R reload · H medkit\n" +
                "E interact / revive · F flashlight · Tab scoreboard · M map · Esc pause",
                28, TextAnchor.UpperLeft, UIKit.TextColor);
            UIKit.Place(ht.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(1000, 600));
            var hb = UIKit.MakeButton(howPanel.transform, "Back", () => ShowPanel(mainPanel));
            UIKit.Place(hb.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(300, 56));

            // Settings
            settingsPanel = MakePanel(root, 800, 520);
            var st = UIKit.Label(settingsPanel.transform, "SETTINGS", 40, TextAnchor.MiddleCenter, UIKit.Accent);
            UIKit.Place(st.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(700, 56));
            UIKit.Label(settingsPanel.transform, "Mouse sensitivity", 28, TextAnchor.MiddleLeft, UIKit.TextColor)
                .rectTransform.SetPlace(new Vector2(0.5f, 1), new Vector2(-190, -140), new Vector2(300, 40));
            var s1 = UIKit.MakeSlider(settingsPanel.transform, 0.02f, 0.3f, Core.GameSettings.Sensitivity, v => Core.GameSettings.Sensitivity = v);
            UIKit.Place(s1.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(170, -140), new Vector2(320, 40));
            UIKit.Label(settingsPanel.transform, "Master volume", 28, TextAnchor.MiddleLeft, UIKit.TextColor)
                .rectTransform.SetPlace(new Vector2(0.5f, 1), new Vector2(-190, -210), new Vector2(300, 40));
            var s2 = UIKit.MakeSlider(settingsPanel.transform, 0f, 1f, Core.GameSettings.MasterVolume, v => Core.GameSettings.MasterVolume = v);
            UIKit.Place(s2.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(170, -210), new Vector2(320, 40));
            var sb = UIKit.MakeButton(settingsPanel.transform, "Back", () => ShowPanel(mainPanel));
            UIKit.Place(sb.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(300, 56));

            var credit = UIKit.Label(root, "Final Project - Multiplayer Unity 6  |  Netcode for GameObjects", 22, TextAnchor.LowerCenter, new Color(1, 1, 1, 0.4f));
            UIKit.Place(credit.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(1400, 30));

            ShowPanel(mainPanel);
        }

        static GameObject MakePanel(Transform parent, float w, float h)
        {
            var p = UIKit.Panel(parent, "Panel", UIKit.PanelColor);
            UIKit.Place(p, new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(w, h));
            return p.gameObject;
        }

        static Button AddButton(GameObject panel, string label, int index, UnityEngine.Events.UnityAction action, float y = -1)
        {
            var b = UIKit.MakeButton(panel.transform, label, action);
            float posY = y >= 0 ? -y : -50 - index * 110;
            UIKit.Place(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0, posY), new Vector2(520, 80));
            return b;
        }

        void ShowPanel(GameObject which)
        {
            mainPanel.SetActive(which == mainPanel);
            multiPanel.SetActive(which == multiPanel);
            howPanel.SetActive(which == howPanel);
            settingsPanel.SetActive(which == settingsPanel);
        }

        void SetStatus(string text, bool error)
        {
            statusText.text = error ? "<color=#ff7777>" + text + "</color>" : text;
        }

        void SetBusy(bool busy)
        {
            hostButton.interactable = !busy;
            joinButton.interactable = !busy;
        }

        // ---------------------------------------------------------------- Harakatlar

        void OnNewGame()
        {
            var ctrl = NetworkManagerController.Instance;
            if (ctrl == null) return;
            if (!ctrl.StartHost()) { ShowPanel(multiPanel); SetStatus(NetworkManagerController.PendingMessage, true); return; }
            SessionManager.Instance.StartSolo();
        }

        void OnHost()
        {
            var ctrl = NetworkManagerController.Instance;
            if (ctrl == null) return;
            SetBusy(true);
            if (!ctrl.StartHost())
            {
                SetBusy(false);
                SetStatus(NetworkManagerController.PendingMessage, true);
                return;
            }
            SessionManager.Instance.GoToLobby();
        }

        void OnJoin()
        {
            var ctrl = NetworkManagerController.Instance;
            if (ctrl == null) return;
            SetBusy(true);
            if (!ctrl.StartClient(ipField.text))
            {
                SetBusy(false);
                SetStatus(NetworkManagerController.PendingMessage, true);
                return;
            }
            SetStatus("Connecting to " + ipField.text.Trim() + " ...", false);
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
