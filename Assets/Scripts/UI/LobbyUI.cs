using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Core;
using ZombieSurvival.Network;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Lobbi: uchta o'yinchi kartasi, qahramon rangini tanlash va tayyorlik. "Boshlash" tugmasini
    /// faqat xona egasi (Host) ko'radi va u hamma tayyor bo'lgandagina ishlaydi.
    /// </summary>
    public class LobbyUI : MonoBehaviour
    {
        class Slot { public Image card, stripe, avatar, readyIcon; public Text name, tag, state; }

        static readonly Vector2 TL = new Vector2(0f, 1f), BL = Vector2.zero, BR = new Vector2(1f, 0f), TC = new Vector2(0.5f, 1f);

        readonly Slot[] slots = new Slot[NetworkManagerController.MaxPlayers];
        MenuButton[] heroes;
        Image[] heroRings;
        MenuButton readyButton, startButton;
        Text hintText, addressTitle, addressText, copyLabel;
        GameObject copyButton;
        string address;
        float refreshTimer, copiedUntil;
        bool focused;

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            UIKit.EnsureEventSystem();
            address = SharedViews.LocalIPv4();
            Build();
        }

        void Build()
        {
            var canvas = UIKit.CreateCanvas("Lobby Canvas");
            var root = canvas.transform;
            Backgrounds.Create(root, Backgrounds.Lobby, 0.62f);

            UIKit.Label(root, "Jamoa yig'ilmoqda", "Assemble your team", 84, TextAnchor.UpperLeft, UIKit.TextColor, UIKit.Bold)
                .rectTransform.SetPlace(TL, new Vector2(110, -70), new Vector2(900, 100));
            hintText = UIKit.Label(root, "", 30, TextAnchor.UpperLeft, UIKit.Muted);
            hintText.rectTransform.SetPlace(TL, new Vector2(114, -172), new Vector2(900, 44));

            // Xona manzili
            var ad = UIKit.Card(root, "Address", UIKit.PanelColor);
            UIKit.Place(ad, Vector2.one, new Vector2(-110, -78), new Vector2(560, 130));
            addressTitle = UIKit.Label(ad, "", 24, TextAnchor.UpperLeft, UIKit.Muted);
            addressTitle.rectTransform.SetPlace(TL, new Vector2(26, -16), new Vector2(510, 32));
            addressText = UIKit.Label(ad, "", 46, TextAnchor.MiddleLeft, UIKit.Accent); addressText.font = UIKit.Semi;
            addressText.rectTransform.SetPlace(BL, new Vector2(26, 16), new Vector2(340, 56));
            var copy = UIKit.MakeSecondary(ad, "", "", () => { GUIUtility.systemCopyBuffer = address; copiedUntil = Time.unscaledTime + 2f; refreshTimer = 0f; }, 26);
            UIKit.Place(copy.GetComponent<RectTransform>(), BR, new Vector2(-22, 18), new Vector2(160, 54));
            copyLabel = copy.label; copyButton = copy.gameObject;

            // O'yinchi kartalari
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i] = new Slot();
                var c = UIKit.Card(root, "Slot" + i, UIKit.PanelColor);
                UIKit.Place(c, TC, new Vector2((i - 1) * 580f, -270), new Vector2(540, 410));
                s.card = c.GetComponent<Image>();
                s.stripe = UIKit.Img(c, "Stripe", null, Color.white);
                s.stripe.rectTransform.anchorMin = TL; s.stripe.rectTransform.anchorMax = Vector2.one; s.stripe.rectTransform.pivot = TC;
                s.stripe.rectTransform.sizeDelta = new Vector2(-16, 6); s.stripe.rectTransform.anchoredPosition = Vector2.zero;
                s.avatar = UIKit.Img(c, "Avatar", UIKit.Icon("UI/user"), Color.white);
                UIKit.Place(s.avatar.rectTransform, TC, new Vector2(0, -8), new Vector2(206, 206));
                s.name = UIKit.Label(c, "", 44, TextAnchor.MiddleCenter, UIKit.TextColor); s.name.font = UIKit.Semi;
                s.name.rectTransform.SetPlace(TC, new Vector2(0, -212), new Vector2(500, 56));
                s.tag = UIKit.Label(c, "", 26, TextAnchor.MiddleCenter, UIKit.Muted);
                s.tag.rectTransform.SetPlace(TC, new Vector2(0, -264), new Vector2(500, 36));
                s.readyIcon = UIKit.Img(c, "ReadyIcon", UIKit.Icon("UI/check"), UIKit.Good);
                UIKit.Place(s.readyIcon.rectTransform, TC, new Vector2(-64, -330), new Vector2(34, 34));
                s.state = UIKit.Label(c, "", 30, TextAnchor.MiddleCenter, UIKit.Good); s.state.font = UIKit.Semi;
                s.state.rectTransform.SetPlace(TC, new Vector2(0, -326), new Vector2(480, 42));
            }

            // Qahramon tanlash
            UIKit.Label(root, "Qahramoningizni tanlang", "Choose your hero", 30, TextAnchor.UpperCenter, UIKit.TextColor, UIKit.Semi)
                .rectTransform.SetPlace(TC, new Vector2(0, -712), new Vector2(700, 40));
            int n = GameSettings.HeroColors.Length;
            heroes = new MenuButton[n]; heroRings = new Image[n];
            for (int i = 0; i < n; i++)
            {
                int k = i;
                var b = UIKit.MakeSecondary(root, GameSettings.HeroName(i), GameSettings.HeroName(i), () => SessionManager.Instance?.SetColorRpc(k), 28);
                UIKit.Place(b.GetComponent<RectTransform>(), TC, new Vector2((i - (n - 1) / 2f) * 210f, -764), new Vector2(194, 66));
                b.label.rectTransform.offsetMin = new Vector2(46, 0);
                var sw = UIKit.Img(b.transform, "Color", UIKit.Rounded, GameSettings.HeroColor(i));
                UIKit.Place(sw.rectTransform, new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(32, 32));
                heroRings[i] = UIKit.Img(b.transform, "Ring", UIKit.Outline, UIKit.Accent); UIKit.Stretch(heroRings[i].rectTransform);
                heroes[i] = b;
            }

            var leave = UIKit.MakeSecondary(root, "Xonadan chiqish", "Leave room", () => NetworkManagerController.Instance.Disconnect(), 30);
            UIKit.Place(leave.GetComponent<RectTransform>(), BL, new Vector2(110, 80), new Vector2(300, 74));
            startButton = UIKit.MakeButton(root, "O'yinni boshlash", "Start game", () => SessionManager.Instance.StartGame(), 38, true);
            UIKit.Place(startButton.GetComponent<RectTransform>(), BR, new Vector2(-110, 80), new Vector2(420, 84));
            readyButton = UIKit.MakeButton(root, "", "", ToggleReady, 38, true);
            UIKit.Place(readyButton.GetComponent<RectTransform>(), BR, new Vector2(-110, 80), new Vector2(420, 84));
            startButton.gameObject.SetActive(false); readyButton.gameObject.SetActive(false);
        }

        void Update()
        {
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.2f;

            var nm = NetworkManager.Singleton;
            var session = SessionManager.Instance;
            if (nm == null || session == null || !session.IsSpawned) { hintText.text = Loc.T("Xonaga ulanmoqda...", "Connecting to the room..."); return; }

            bool host = nm.IsServer;
            addressTitle.text = host ? Loc.T("Xona manzili. Do'stlaringizga ayting:", "Room address. Tell it to your friends:") : Loc.T("Siz shu xonadasiz:", "You are in this room:");
            addressText.text = host ? address : GameSettings.LastAddress;
            copyButton.SetActive(host);
            copyLabel.text = Time.unscaledTime < copiedUntil ? Loc.T("Nusxalandi", "Copied") : Loc.T("Nusxalash", "Copy");

            ulong me = nm.LocalClientId;
            bool meReady = false; int myColor = -1;
            var taken = new bool[heroes.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                bool has = i < session.Lobby.Count;
                s.stripe.enabled = has;
                s.readyIcon.enabled = has && session.Lobby[i].Ready;
                if (!has)
                {
                    s.card.color = new Color(0.035f, 0.045f, 0.05f, 0.45f);
                    s.avatar.sprite = UIKit.Icon("UI/user"); s.avatar.color = new Color(1f, 1f, 1f, 0.1f);
                    s.name.text = Loc.T("Bo'sh joy", "Empty slot"); s.name.color = UIKit.Muted;
                    s.tag.text = Loc.T("Do'stingiz qo'shilishi mumkin", "A friend can join");
                    s.state.text = "";
                    continue;
                }
                var e = session.Lobby[i];
                var col = GameSettings.HeroColor(e.ColorIndex);
                s.card.color = UIKit.PanelColor; s.stripe.color = col;
                var face = UIKit.Icon("Heroes/" + GameSettings.HeroName(e.ColorIndex)); // qahramonning o'yindagi modeli
                s.avatar.sprite = face != null ? face : UIKit.Icon("UI/user"); s.avatar.color = face != null ? Color.white : col;
                s.name.text = GameSettings.HeroName(e.ColorIndex); s.name.color = UIKit.TextColor;
                bool isHost = e.ClientId == NetworkManager.ServerClientId, you = e.ClientId == me;
                s.tag.text = you && isHost ? Loc.T("Siz, xona egasi", "You, host") : you ? Loc.T("Siz", "You") : isHost ? Loc.T("Xona egasi", "Host") : Loc.T("Sherigingiz", "Teammate");
                s.state.text = e.Ready ? Loc.T("Tayyor", "Ready") : Loc.T("Hali tayyor emas", "Not ready yet");
                s.state.color = e.Ready ? UIKit.Good : UIKit.Accent;
                if (you) { meReady = e.Ready; myColor = e.ColorIndex; }
                else if (e.ColorIndex >= 0 && e.ColorIndex < taken.Length) taken[e.ColorIndex] = true;
            }
            for (int i = 0; i < heroes.Length; i++)
            {
                heroes[i].interactable = !taken[i];
                heroRings[i].enabled = i == myColor;
            }

            readyButton.gameObject.SetActive(!host);
            readyButton.label.text = meReady ? Loc.T("Tayyor emasman", "Not ready") : Loc.T("Tayyorman", "I'm ready");
            startButton.gameObject.SetActive(host);
            bool all = session.AllReady();
            startButton.interactable = all;
            hintText.text = host
                ? !all ? Loc.T("Hamma \"Tayyorman\" tugmasini bosishini kuting.", "Wait until everyone presses \"I'm ready\".")
                    : session.Lobby.Count < 2 ? Loc.T("Do'stlaringizni kuting yoki yolg'iz boshlang.", "Wait for friends or start alone.")
                    : Loc.T("Hamma tayyor. Boshlashingiz mumkin.", "Everyone is ready. You can start.")
                : meReady ? Loc.T("Xona egasi o'yinni boshlashini kuting.", "Waiting for the host to start the game.")
                    : Loc.T("Qahramon tanlang va \"Tayyorman\" tugmasini bosing.", "Choose a hero and press \"I'm ready\".");
            if (!focused) { focused = true; UIKit.Focus(host ? startButton : readyButton); }
        }

        void ToggleReady()
        {
            var session = SessionManager.Instance;
            if (session == null) return;
            bool now = false;
            for (int i = 0; i < session.Lobby.Count; i++)
                if (session.Lobby[i].ClientId == NetworkManager.Singleton.LocalClientId) now = session.Lobby[i].Ready;
            session.SetReadyRpc(!now);
            refreshTimer = 0f;
        }
    }
}
