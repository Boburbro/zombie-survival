using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZombieSurvival.Core;
using ZombieSurvival.Network;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Bosh menyu. Chapda doimiy ustun (o'yin, do'stlar bilan, sozlamalar, yo'riqnoma, chiqish),
    /// o'ngda tanlangan bo'lim. Esc bo'limni yopadi. Sichqoncha, klaviatura va geympadda bir xil ishlaydi.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        static readonly Vector2 TL = new Vector2(0f, 1f);

        RectTransform multiPanel, howPanel, settingsPanel, current;
        Text statusText, hintText;
        InputField ipField;
        MenuButton joinButton, hostButton, soloButton, multiButton, settingsButton, howButton, opener;
        Selectable settingsFirst;
        string hintUz = "", hintEn = "", statusRaw = "";
        bool statusError;

        void Start()
        {
            Time.timeScale = 1f;
            HudUI.BriefingSeen = false; // yangi o'yinda topshiriq ekrani yana chiqadi
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            UIKit.EnsureEventSystem();
            Build();
            Loc.Changed += RefreshDynamic;

            if (!string.IsNullOrEmpty(NetworkManagerController.PendingMessage))
            {
                ShowPanel(multiPanel, multiButton);
                SetStatus(NetworkManagerController.PendingMessage, true);
                NetworkManagerController.PendingMessage = "";
            }
            else UIKit.Focus(soloButton);
        }

        void OnDestroy() { Loc.Changed -= RefreshDynamic; }

        void Update()
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            bool back = kb != null && kb.escapeKey.wasPressedThisFrame || gp != null && gp.buttonEast.wasPressedThisFrame;
            if (back && current != null) ClosePanel();
        }

        void Build()
        {
            var canvas = UIKit.CreateCanvas("Menu Canvas");
            var root = canvas.transform;
            Backgrounds.Create(root, Backgrounds.Menu, 0.3f);
            var shade = UIKit.Img(root, "Shade", UIKit.FadeRight, new Color(0.01f, 0.015f, 0.02f, 0.97f)); // matn ostidagi soya
            shade.rectTransform.anchorMin = Vector2.zero; shade.rectTransform.anchorMax = new Vector2(0.72f, 1f);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;

            var t1 = UIKit.Label(root, "ZOMBIE", 150, TextAnchor.UpperLeft, UIKit.TextColor); t1.font = UIKit.Bold;
            t1.rectTransform.SetPlace(TL, new Vector2(116, -84), new Vector2(620, 160));
            var t2 = UIKit.Label(root, "SURVIVAL", 150, TextAnchor.UpperLeft, UIKit.Accent); t2.font = UIKit.Bold;
            t2.rectTransform.SetPlace(TL, new Vector2(116, -208), new Vector2(620, 160));
            UIKit.Label(root, "Birga omon qoling. Birga qutuling.", "Survive together. Escape together.", 30, TextAnchor.UpperLeft, UIKit.Muted)
                .rectTransform.SetPlace(TL, new Vector2(122, -372), new Vector2(560, 40));

            soloButton = Item(root, 0, "Yakka o'yin", "Play solo", "Bir o'zingiz darhol o'ynashni boshlaysiz.", Platform.Web ? "Start right away. To play with friends, use the PC version." : "Start playing right away on your own.", OnNewGame);
            // Brauzerda do'stlar bilan o'ynab va "Quit" bilan yopib bo'lmaydi: bu bandlar faqat kompyuter versiyasida
            int row = 1;
            if (!Platform.Web) multiButton = Item(root, row++, "Do'stlar bilan", "Play with friends", "Bir xil Wi-Fi tarmog'ida 3 kishigacha.", "Up to 3 players on the same Wi-Fi.", () => ShowPanel(multiPanel, multiButton));
            else multiButton = soloButton;
            settingsButton = Item(root, row++, "Sozlamalar", "Settings", "Sichqoncha, ovoz va ekran.", "Mouse, volume and display.", () => ShowPanel(settingsPanel, settingsButton));
            howButton = Item(root, row++, "Qanday o'ynaladi", "How to play", "Vazifalar va tugmalar.", "Objectives and controls.", () => ShowPanel(howPanel, howButton));
            if (!Platform.Web) Item(root, row, "Chiqish", "Quit", "O'yinni yopish.", "Close the game.", Quit);

            hintText = UIKit.Label(root, "", 26, TextAnchor.UpperLeft, UIKit.Muted);
            hintText.rectTransform.SetPlace(TL, new Vector2(122, -878), new Vector2(520, 70));

            BuildMultiplayer(root);
            settingsPanel = SidePanel(root, "SettingsPanel", 900, SharedViews.SettingsHeight);
            settingsFirst = SharedViews.Settings(settingsPanel);
            CloseButton(settingsPanel);
            BuildHow(root);
        }

        MenuButton Item(Transform root, int i, string uz, string en, string dUz, string dEn, UnityEngine.Events.UnityAction act)
        {
            var b = UIKit.MakeButton(root, uz, en, act, 40);
            UIKit.Place(b.GetComponent<RectTransform>(), TL, new Vector2(98, -462 - i * 78), new Vector2(480, 68));
            b.onFocus = () => { hintUz = dUz; hintEn = dEn; RefreshDynamic(); };
            return b;
        }

        static RectTransform SidePanel(Transform root, string name, float w, float h)
        {
            var p = UIKit.Card(root, name, UIKit.SolidPanel);
            // Ustun yonida, vertikal markazda. O'ng chetga bog'langan: keng ekranda ham menyu bilan ustma-ust tushmaydi
            UIKit.Place(p, new Vector2(1f, 0.5f), new Vector2(-90, 0), new Vector2(w, h));
            p.gameObject.SetActive(false);
            return p;
        }

        void CloseButton(RectTransform panel)
        {
            var b = UIKit.MakeSecondary(panel, "Yopish", "Close", ClosePanel, 24);
            UIKit.Place(b.GetComponent<RectTransform>(), Vector2.one, new Vector2(-32, -32), new Vector2(120, 46));
        }

        void BuildMultiplayer(Transform root)
        {
            multiPanel = SidePanel(root, "MultiPanel", 980, 650);
            SharedViews.Heading(multiPanel, "Do'stlar bilan", "Play with friends");
            var wifi = UIKit.Img(multiPanel, "Wifi", UIKit.Icon("UI/wifi"), UIKit.Muted);
            UIKit.Place(wifi.rectTransform, TL, new Vector2(44, -118), new Vector2(30, 30));
            UIKit.Label(multiPanel, "Hamma kompyuterlar bir xil Wi-Fi tarmog'ida bo'lishi kerak.", "All computers must be on the same Wi-Fi network.", 25, TextAnchor.MiddleLeft, UIKit.Muted)
                .rectTransform.SetPlace(TL, new Vector2(86, -116), new Vector2(820, 34));

            RectTransform Half(float x, string uz, string en, string dUz, string dEn)
            {
                var c = UIKit.Card(multiPanel, en, new Color(1f, 1f, 1f, 0.05f));
                UIKit.Place(c, TL, new Vector2(x, -172), new Vector2(436, 356));
                UIKit.Label(c, uz, en, 34, TextAnchor.UpperLeft, UIKit.TextColor, UIKit.Semi).rectTransform.SetPlace(TL, new Vector2(26, -20), new Vector2(390, 44));
                UIKit.Label(c, dUz, dEn, 25, TextAnchor.UpperLeft, UIKit.Muted).rectTransform.SetPlace(TL, new Vector2(26, -68), new Vector2(386, 70));
                return c;
            }
            var a = Half(44, "Xona ochish", "Create a room", "Do'stlaringiz shu manzilni yozib, sizga qo'shiladi:", "Your friends join you with this address:");
            var ip = UIKit.Label(a, SharedViews.LocalIPv4(), 44, TextAnchor.MiddleLeft, UIKit.Accent); ip.font = UIKit.Semi;
            ip.rectTransform.SetPlace(TL, new Vector2(26, -160), new Vector2(386, 60));
            hostButton = UIKit.MakeButton(a, "Xona ochish", "Create room", OnHost, 32, true);
            UIKit.Place(hostButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(384, 66));

            var j = Half(500, "Xonaga qo'shilish", "Join a room", "Xona ochgan do'stingiz ekranidagi manzilni yozing:", "Type the address shown on your friend's screen:");
            ipField = UIKit.MakeInput(j, "192.168.1.5", GameSettings.LastAddress);
            UIKit.Place(ipField.GetComponent<RectTransform>(), TL, new Vector2(26, -160), new Vector2(384, 60));
            ipField.onSubmit.AddListener(_ => OnJoin());
            joinButton = UIKit.MakeButton(j, "Qo'shilish", "Join", OnJoin, 32, true);
            UIKit.Place(joinButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(384, 66));

            statusText = UIKit.Label(multiPanel, "", 26, TextAnchor.MiddleLeft, UIKit.TextColor);
            statusText.rectTransform.SetPlace(TL, new Vector2(44, -548), new Vector2(892, 72));
            CloseButton(multiPanel);
        }

        void BuildHow(Transform root)
        {
            howPanel = SidePanel(root, "HowPanel", 1160, 760);
            SharedViews.Heading(howPanel, "Qanday o'ynaladi", "How to play");
            var steps = new[]
            {
                ("battery", "Generatorni tuzating", "Repair the generator", "Xaritadan 3 ta batareya va 4 ta metall toping.", "3 batteries from the house yards, 4 metal scraps from the streets."),
                ("keycard", "Kalit kartani toping", "Find the keycard", "Usiz evakuatsiya ochilmaydi.", "It is in the Old Cemetery and unlocks the evacuation."),
                ("ammo", "5 ta to'lqindan omon qoling", "Survive 5 waves", "O'q-dori, aptechka va lomdan foydalaning.", "Use ammo, medkits and the crowbar."),
                ("mate", "Sherigingizni tashlab ketmang", "Do not leave teammates behind", "U yiqilsa, yonida E ni bosib turing.", "If one goes down, hold E next to them."),
                ("helipad", "Vertolyot maydoniga yeting", "Reach the helipad", "Hammasi tayyor bo'lgach, shu yerda g'alaba qilasiz.", "It opens when everything is done. Get there to win."),
            };
            float y = -128f;
            foreach (var s in steps)
            {
                var ic = UIKit.Img(howPanel, s.Item1, UIKit.Icon("MapIcons/" + s.Item1), Color.white);
                UIKit.Place(ic.rectTransform, TL, new Vector2(44, y - 4f), new Vector2(60, 60));
                UIKit.Label(howPanel, s.Item2, s.Item3, 30, TextAnchor.UpperLeft, UIKit.TextColor, UIKit.Semi).rectTransform.SetPlace(TL, new Vector2(124, y), new Vector2(440, 38));
                UIKit.Label(howPanel, s.Item4, s.Item5, 24, TextAnchor.UpperLeft, UIKit.Muted).rectTransform.SetPlace(TL, new Vector2(124, y - 37f), new Vector2(440, 64));
                y -= 118f;
            }
            UIKit.Place(UIKit.Img(howPanel, "Line", null, new Color(1, 1, 1, 0.12f)).rectTransform, TL, new Vector2(598, -128), new Vector2(2, 590));
            SharedViews.Controls(howPanel, new Vector2(636, -130), 49f);
            CloseButton(howPanel);
        }

        // ---------------------------------------------------------------- Bo'limlar

        void ShowPanel(RectTransform which, MenuButton from)
        {
            current = which;
            if (opener != null) opener.Current = false;
            opener = from;
            opener.Current = true;
            hintText.enabled = false; // izoh faqat ustundagi tugmalar uchun
            foreach (var p in new[] { multiPanel, howPanel, settingsPanel }) p.gameObject.SetActive(p == which);
            if (which == multiPanel) { SetStatus("", false); UIKit.Focus(hostButton); }
            else if (which == settingsPanel) UIKit.Focus(settingsFirst);
            else UIKit.Focus(which.GetComponentInChildren<MenuButton>());
        }

        void ClosePanel()
        {
            if (current != null) current.gameObject.SetActive(false);
            current = null;
            hintText.enabled = true;
            if (opener != null) opener.Current = false;
            UIKit.Focus(opener != null ? opener : soloButton);
        }

        void RefreshDynamic()
        {
            if (hintText != null) hintText.text = Loc.T(hintUz, hintEn);
            if (statusText != null) { statusText.text = Loc.Pick(statusRaw); statusText.color = statusError ? new Color(1f, 0.5f, 0.42f) : UIKit.TextColor; }
        }

        void SetStatus(string text, bool error) { statusRaw = text; statusError = error; RefreshDynamic(); }

        void SetBusy(bool busy) { hostButton.interactable = joinButton.interactable = !busy; }

        /// <summary>Sinov uchun: 0 menyu, 1 do'stlar, 2 sozlamalar, 3 yo'riqnoma.</summary>
        public void DebugShow(int i)
        {
            if (i == 0) ClosePanel();
            else ShowPanel(i == 1 ? multiPanel : i == 2 ? settingsPanel : howPanel, i == 1 ? multiButton : i == 2 ? settingsButton : howButton);
        }

        // ---------------------------------------------------------------- Harakatlar

        void OnNewGame()
        {
            var ctrl = NetworkManagerController.Instance;
            if (ctrl == null) return;
            if (!ctrl.StartHost()) { ShowPanel(multiPanel, multiButton); TakeError(); return; }
            SessionManager.Instance.StartSolo();
        }

        void OnHost()
        {
            var ctrl = NetworkManagerController.Instance;
            if (ctrl == null || !hostButton.interactable) return;
            SetBusy(true);
            if (!ctrl.StartHost()) { SetBusy(false); TakeError(); return; }
            SessionManager.Instance.GoToLobby();
        }

        void OnJoin()
        {
            var ctrl = NetworkManagerController.Instance;
            if (ctrl == null || !joinButton.interactable) return;
            string ip = ipField.text.Trim();
            SetBusy(true);
            if (!ctrl.StartClient(ip)) { SetBusy(false); TakeError(); return; }
            SetStatus(Loc.Both(ip + " manziliga ulanmoqda...", "Connecting to " + ip + "..."), false);
        }

        void TakeError()
        {
            SetStatus(NetworkManagerController.PendingMessage, true);
            NetworkManagerController.PendingMessage = "";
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
