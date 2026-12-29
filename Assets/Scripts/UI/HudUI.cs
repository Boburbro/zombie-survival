using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZombieSurvival.Core;
using ZombieSurvival.Inventory;
using ZombieSurvival.Network;
using ZombieSurvival.Objectives;
using ZombieSurvival.Player;
using ZombieSurvival.WaveSystem;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// O'yin ichidagi interfeys. Joylashuv: chap-yuqorida vazifalar va sheriklar, markaz-yuqorida to'lqin,
    /// o'ng-yuqorida xarita va vaqt, chap-pastda salomatlik, o'ng-pastda qurol. Pauza (Esc), jamoa jadvali (Tab)
    /// va yakuniy ekran ham shu yerda. Xarita kodi HudMap.cs faylida.
    /// </summary>
    public partial class HudUI : MonoBehaviour
    {
        public static bool InputBlocked { get; private set; }

        static readonly Vector2 TL = new Vector2(0f, 1f), TR = Vector2.one, BL = Vector2.zero, BR = new Vector2(1f, 0f),
            TC = new Vector2(0.5f, 1f), BC = new Vector2(0.5f, 0f), CC = new Vector2(0.5f, 0.5f);
        const float Margin = 44f;
        static readonly Color Dim = new Color(0.01f, 0.015f, 0.02f, 0.72f);

        Canvas canvas;
        Transform hud;                 // pauza va yakunda yashiriladigan qism
        Image damageOverlay, healthIcon, healthImg;
        RectTransform healthFill, healthTrail, staminaFill, reviveFill, downFill, statusBar;
        Text healthText, waveTitle, waveSub, timeText, aliveText, scoreText, promptText, announceText, downTitle, downText;
        Text ammoMag, ammoReserve, weaponName;
        GameObject reviveGroup, downGroup, crosshair, promptBox, downBar;
        RectTransform promptRect;
        GameObject promptKey;
        Image[] pips;
        float trail = 1f, hurtFlash, resultDelay;

        class WeaponSlot { public Image box, icon, line; public Text count; }
        WeaponSlot slotRifle, slotCrowbar, slotMed;

        class Objective { public Image icon; public Text label, value; }
        Objective oBattery, oMetal, oGen, oKey, oWave, oEvac;

        class Mate { public GameObject go; public Image icon; public Text name, state; public RectTransform fill; }
        readonly List<Mate> mates = new List<Mate>();

        GameObject pausePanel, resultPanel, scoreboardPanel;
        RectTransform pauseTeam, pauseSettings, pauseControls;
        MenuButton resumeButton, settingsButton, controlsButton, leaveButton, restartButton, resultMenuButton;
        Selectable settingsFirst;
        StatTable pauseTable, scoreTable, resultTable;
        Text resultTitle, resultReason, resultWave, resultKills, resultScore, restartHint;
        Backgrounds resultBg;
        float leaveConfirmUntil;

        PlayerHealth subscribedHealth;
        bool paused, resultShown;
        string lastMessage = "";

        struct Msg { public string text; public float until; }
        readonly List<Msg> messages = new List<Msg>();

        void Awake()
        {
            UIKit.EnsureEventSystem();
            BuildUI();
            BuildMinimap();
            BuildOverlays();
            GameManager.OnAnnouncement += AddMessage;
        }

        void OnDestroy()
        {
            GameManager.OnAnnouncement -= AddMessage;
            if (subscribedHealth != null) subscribedHealth.OnHurt -= OnHurt;
            InputBlocked = false;
        }

        // ================================================================ Qurish

        void BuildUI()
        {
            canvas = UIKit.CreateCanvas("HUD Canvas", 10);
            canvas.transform.SetParent(transform, false);
            damageOverlay = UIKit.Img(canvas.transform, "DamageOverlay", UIKit.Vignette, Color.clear); // faqat ekran chetlari qizaradi
            UIKit.Stretch(damageOverlay.rectTransform);

            var h = new GameObject("Hud", typeof(RectTransform));
            h.transform.SetParent(canvas.transform, false);
            UIKit.Stretch(h.GetComponent<RectTransform>());
            hud = h.transform;

            BuildCrosshair();
            BuildVitals();
            BuildWeapon();
            BuildWave();
            BuildObjectives();
            BuildStatus();
            BuildPrompt();
            BuildDown();
        }

        /// <summary>Matn ostidagi yumshoq soya: quti chizmasdan yorug' joyda ham o'qiladi.</summary>
        Image Scrim(Vector2 anchor, Vector2 size, float alpha)
        {
            var s = UIKit.Img(hud, "Scrim", UIKit.Soft, new Color(0f, 0.01f, 0.015f, alpha));
            s.rectTransform.anchorMin = s.rectTransform.anchorMax = anchor;
            s.rectTransform.pivot = CC;
            s.rectTransform.sizeDelta = size;
            return s;
        }

        static Text Txt(Transform p, int size, TextAnchor a, Color c, Font f, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var t = UIKit.Label(p, "", size, a, c);
            t.font = f;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.rectTransform.SetPlace(anchor, pos, box);
            var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.75f); sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        static Image Ico(Transform p, string icon, Color c, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var i = UIKit.Img(p, icon, UIKit.Icon(icon), c);
            i.preserveAspect = true;
            UIKit.Place(i.rectTransform, anchor, pos, size);
            return i;
        }

        void BuildCrosshair()
        {
            crosshair = new GameObject("Crosshair", typeof(RectTransform));
            crosshair.transform.SetParent(hud, false);
            UIKit.Place(crosshair.GetComponent<RectTransform>(), CC, Vector2.zero, new Vector2(40, 40));
            foreach (var d in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
            {
                var l = UIKit.Img(crosshair.transform, "Line", null, new Color(1, 1, 1, 0.9f));
                UIKit.Place(l.rectTransform, CC, d * 11f, d.x == 0 ? new Vector2(2, 9) : new Vector2(9, 2));
                l.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.5f);
            }
            var dot = UIKit.Img(crosshair.transform, "Dot", null, new Color(1, 1, 1, 0.9f));
            UIKit.Place(dot.rectTransform, CC, Vector2.zero, new Vector2(2, 2));
        }

        void BuildVitals()
        {
            Scrim(BL, new Vector2(1300, 620), 0.85f);
            healthIcon = Ico(hud, "UI/health", UIKit.Danger, BL, new Vector2(Margin, Margin + 74), new Vector2(38, 38));
            healthText = Txt(hud, 60, TextAnchor.MiddleLeft, Color.white, UIKit.Bold, BL, new Vector2(Margin + 52, Margin + 62), new Vector2(120, 62));
            healthImg = MakeTrailBar(new Vector2(Margin, Margin + 38), new Vector2(400, 18), UIKit.Danger, out healthFill, out healthTrail);
            Ico(hud, "UI/run", UIKit.Muted, BL, new Vector2(Margin, Margin - 2), new Vector2(26, 26));
            staminaFill = UIKit.MakeBar(hud, new Color(0.86f, 0.84f, 0.76f), out var sb);
            UIKit.Place(sb, BL, new Vector2(Margin + 36, Margin + 6), new Vector2(364, 10));
        }

        /// <summary>Salomatlik chizig'i: yo'qotilgan qism bir lahza och rangda qolib, keyin kamayadi.</summary>
        Image MakeTrailBar(Vector2 pos, Vector2 size, Color color, out RectTransform fill, out RectTransform ghost)
        {
            ghost = UIKit.MakeBar(hud, new Color(1f, 0.78f, 0.62f, 0.85f), out var root);
            UIKit.Place(root, BL, pos, size);
            var f = UIKit.Img(root, "Fill", null, color);
            fill = f.rectTransform;
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one;
            fill.offsetMin = new Vector2(2, 2); fill.offsetMax = new Vector2(-2, -2);
            return f;
        }

        void BuildWeapon()
        {
            Scrim(BR, new Vector2(1300, 700), 0.8f);
            weaponName = Txt(hud, 26, TextAnchor.MiddleRight, UIKit.Muted, UIKit.Font, BR, new Vector2(-Margin, Margin + 172), new Vector2(360, 32));
            ammoReserve = Txt(hud, 38, TextAnchor.LowerLeft, UIKit.Muted, UIKit.Semi, BR, new Vector2(-Margin, Margin + 104), new Vector2(82, 60));
            ammoMag = Txt(hud, 76, TextAnchor.LowerRight, Color.white, UIKit.Bold, BR, new Vector2(-Margin - 92, Margin + 98), new Vector2(200, 78));
            slotRifle = Slot("UI/rifle", "1", -Margin - 254, 118);
            slotCrowbar = Slot("UI/crowbar", "2", -Margin - 126, 118);
            slotMed = Slot("UI/medkit", "H", -Margin, 116);
            slotMed.count = Txt(slotMed.box.transform, 34, TextAnchor.MiddleLeft, Color.white, UIKit.Semi, new Vector2(0, 0.5f), new Vector2(68, -6), new Vector2(44, 40));
            slotMed.icon.rectTransform.anchoredPosition = new Vector2(-18, -6);
        }

        WeaponSlot Slot(string icon, string key, float right, float w)
        {
            var s = new WeaponSlot { box = UIKit.Img(hud, "Slot" + key, UIKit.Rounded, UIKit.PanelColor) };
            UIKit.Place(s.box.rectTransform, BR, new Vector2(right, Margin), new Vector2(w, 82));
            s.icon = Ico(s.box.transform, icon, Color.white, CC, new Vector2(4, -6), new Vector2(84, 40));
            UIKit.KeyCap(s.box.transform, key, TL, new Vector2(6, -6), 24f);
            s.line = UIKit.Img(s.box.transform, "Active", null, UIKit.Accent);
            s.line.rectTransform.anchorMin = BL; s.line.rectTransform.anchorMax = BR; s.line.rectTransform.pivot = BC;
            s.line.rectTransform.sizeDelta = new Vector2(-12, 4); s.line.rectTransform.anchoredPosition = Vector2.zero;
            return s;
        }

        void BuildWave()
        {
            Scrim(TC, new Vector2(900, 330), 0.8f);
            waveTitle = Txt(hud, 42, TextAnchor.UpperCenter, Color.white, UIKit.Bold, TC, new Vector2(0, -30), new Vector2(800, 50));
            pips = new Image[WaveManager.TotalWaves];
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i] = UIKit.Img(hud, "Pip", null, Color.white);
                UIKit.Place(pips[i].rectTransform, TC, new Vector2((i - (pips.Length - 1) / 2f) * 52f, -84), new Vector2(46, 5));
            }
            waveSub = Txt(hud, 28, TextAnchor.UpperCenter, UIKit.TextColor, UIKit.Font, TC, new Vector2(0, -96), new Vector2(800, 36));
            announceText = Txt(hud, 36, TextAnchor.UpperCenter, new Color(1f, 0.82f, 0.45f), UIKit.Semi, TC, new Vector2(0, -160), new Vector2(1100, 130));
            announceText.lineSpacing = 1.05f;
        }

        void BuildObjectives()
        {
            Scrim(TL, new Vector2(1250, 900), 0.8f);
            var head = UIKit.Label(hud, "Vazifalar", "Objectives", 30, TextAnchor.UpperLeft, UIKit.Accent, UIKit.Bold);
            head.rectTransform.SetPlace(TL, new Vector2(Margin, -36), new Vector2(300, 40));
            oBattery = Obj(0, "Batareya toping", "Batteries: house yards");
            oMetal = Obj(1, "Metall toping", "Metal: main streets");
            oGen = Obj(2, "Generatorni tuzating", "Repair generator: Safe Zone");
            oKey = Obj(3, "Kalit kartani toping", "Keycard: Old Cemetery");
            oWave = Obj(4, "To'lqinlardan omon qoling", "Survive the zombie waves");
            oEvac = Obj(5, "Vertolyot maydoniga yeting", "Escape from the helipad");
            for (int i = 0; i < NetworkManagerController.MaxPlayers - 1; i++) mates.Add(MakeMate(i));
        }

        Objective Obj(int i, string uz, string en)
        {
            float y = -84f - i * 38f;
            var o = new Objective { icon = Ico(hud, "UI/box", UIKit.Muted, TL, new Vector2(Margin, y - 4f), new Vector2(24, 24)) };
            o.value = Txt(hud, 27, TextAnchor.MiddleLeft, UIKit.Accent, UIKit.Semi, TL, new Vector2(Margin + 38, y), new Vector2(52, 32));
            o.label = UIKit.Label(hud, uz, en, 27, TextAnchor.MiddleLeft, UIKit.TextColor);
            o.label.horizontalOverflow = HorizontalWrapMode.Overflow;
            o.label.rectTransform.SetPlace(TL, new Vector2(Margin + 38, y), new Vector2(380, 32));
            o.label.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.75f);
            return o;
        }

        Mate MakeMate(int i)
        {
            var root = new GameObject("Mate" + i, typeof(RectTransform));
            root.transform.SetParent(hud, false);
            UIKit.Place(root.GetComponent<RectTransform>(), TL, new Vector2(Margin, -344f - i * 62f), new Vector2(330, 54));
            var m = new Mate { go = root };
            m.icon = Ico(root.transform, "UI/user", Color.white, TL, new Vector2(0, -4), new Vector2(38, 38));
            m.name = Txt(root.transform, 25, TextAnchor.UpperLeft, UIKit.TextColor, UIKit.Semi, TL, new Vector2(50, -2), new Vector2(120, 28));
            m.state = Txt(root.transform, 23, TextAnchor.UpperRight, UIKit.Muted, UIKit.Font, TL, new Vector2(150, -3), new Vector2(120, 28));
            m.fill = UIKit.MakeBar(root.transform, UIKit.Good, out var bar);
            UIKit.Place(bar, TL, new Vector2(50, -34), new Vector2(220, 9));
            root.SetActive(false);
            return m;
        }

        /// <summary>Xarita ostidagi qator: qolgan vaqt, tirik o'yinchilar, hisob.</summary>
        void BuildStatus()
        {
            statusBar = UIKit.Card(hud, "Status", UIKit.PanelColor);
            Ico(statusBar, "UI/clock", UIKit.Muted, new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(24, 24));
            timeText = Txt(statusBar, 30, TextAnchor.MiddleLeft, Color.white, UIKit.Semi, new Vector2(0, 0.5f), new Vector2(42, 0), new Vector2(64, 36));
            Ico(statusBar, "UI/user", UIKit.Muted, new Vector2(0, 0.5f), new Vector2(114, 0), new Vector2(22, 22));
            aliveText = Txt(statusBar, 28, TextAnchor.MiddleLeft, Color.white, UIKit.Font, new Vector2(0, 0.5f), new Vector2(142, 0), new Vector2(40, 36));
            Ico(statusBar, "UI/star", UIKit.Muted, new Vector2(0, 0.5f), new Vector2(186, 0), new Vector2(22, 22));
            scoreText = Txt(statusBar, 28, TextAnchor.MiddleLeft, Color.white, UIKit.Font, new Vector2(0, 0.5f), new Vector2(214, 0), new Vector2(46, 36));
            SetStatusPos(false);
        }

        void SetStatusPos(bool mapOpen) => UIKit.Place(statusBar, TR, new Vector2(MiniPos.x, mapOpen ? MiniPos.y : MiniPos.y - MiniPx - 16f), new Vector2(MiniPx + 8f, 46f));

        void BuildPrompt()
        {
            promptRect = UIKit.Card(hud, "Prompt", UIKit.PanelColor);
            promptRect.GetComponent<Image>().raycastTarget = false;
            promptBox = promptRect.gameObject;
            UIKit.Place(promptRect, BC, new Vector2(0, 250), new Vector2(400, 60));
            promptKey = new GameObject("Key", typeof(RectTransform));
            promptKey.transform.SetParent(promptRect, false);
            UIKit.Place(promptKey.GetComponent<RectTransform>(), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(38, 38));
            UIKit.KeyCap(promptKey.transform, "E", CC, Vector2.zero, 38f);
            promptText = Txt(promptRect, 30, TextAnchor.MiddleLeft, Color.white, UIKit.Font, new Vector2(0, 0.5f), new Vector2(66, 0), new Vector2(300, 44));
            promptBox.SetActive(false);

            // Sherikni tiriltirish jarayoni
            reviveGroup = new GameObject("Revive", typeof(RectTransform));
            reviveGroup.transform.SetParent(hud, false);
            UIKit.Place(reviveGroup.GetComponent<RectTransform>(), CC, new Vector2(0, -130), new Vector2(420, 60));
            UIKit.Label(reviveGroup.transform, "Sherigingiz tiriltirilmoqda", "Reviving your teammate", 28, TextAnchor.UpperCenter, Color.white, UIKit.Semi)
                .rectTransform.SetPlace(TC, Vector2.zero, new Vector2(420, 36));
            reviveFill = UIKit.MakeBar(reviveGroup.transform, UIKit.Good, out var rb);
            UIKit.Place(rb, BC, Vector2.zero, new Vector2(420, 16));
            reviveGroup.SetActive(false);
        }

        void BuildDown()
        {
            downGroup = new GameObject("Down", typeof(RectTransform));
            downGroup.transform.SetParent(hud, false);
            UIKit.Place(downGroup.GetComponent<RectTransform>(), CC, new Vector2(0, 250), new Vector2(1000, 190));
            downTitle = Txt(downGroup.transform, 76, TextAnchor.UpperCenter, new Color(1f, 0.42f, 0.36f), UIKit.Bold, TC, Vector2.zero, new Vector2(1000, 86));
            downText = Txt(downGroup.transform, 32, TextAnchor.UpperCenter, UIKit.TextColor, UIKit.Font, TC, new Vector2(0, -92), new Vector2(1000, 44));
            downFill = UIKit.MakeBar(downGroup.transform, UIKit.Danger, out var db);
            UIKit.Place(db, TC, new Vector2(0, -146), new Vector2(480, 14));
            downBar = db.gameObject;
            downGroup.SetActive(false);
        }

        // ---------------------------------------------------------------- Ustki ekranlar

        void BuildOverlays()
        {
            var root = canvas.transform;

            // Jamoa jadvali (Tab)
            var sp = UIKit.Card(root, "Scoreboard", new Color(0.035f, 0.045f, 0.05f, 0.94f));
            UIKit.Place(sp, CC, Vector2.zero, new Vector2(StatTable.Width + 88f, 380));
            SharedViews.Heading(sp, "Jamoa natijalari", "Team scores");
            scoreTable = new StatTable(sp, TL, new Vector2(44, -120));
            scoreboardPanel = sp.gameObject;
            scoreboardPanel.SetActive(false);

            BuildPause(root);
            BuildBriefing(root);
            BuildResult(root);
        }

        void BuildPause(Transform root)
        {
            var p = UIKit.Panel(root, "Pause", Dim);
            UIKit.Stretch(p);
            pausePanel = p.gameObject;
            var shade = UIKit.Img(p, "Shade", UIKit.FadeRight, new Color(0.01f, 0.015f, 0.02f, 0.9f));
            shade.rectTransform.anchorMin = Vector2.zero; shade.rectTransform.anchorMax = new Vector2(0.6f, 1f);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;

            UIKit.Label(p, "Pauza", "Paused", 110, TextAnchor.UpperLeft, UIKit.TextColor, UIKit.Bold).rectTransform.SetPlace(TL, new Vector2(116, -150), new Vector2(600, 126));
            UIKit.Label(p, "O'yin to'xtamaydi: zombilar hujum qilishi mumkin.", "The game keeps running: zombies can still attack.", 27, TextAnchor.UpperLeft, UIKit.Muted)
                .rectTransform.SetPlace(TL, new Vector2(120, -282), new Vector2(620, 40));

            MenuButton Item(int i, string uz, string en, UnityEngine.Events.UnityAction act)
            {
                var b = UIKit.MakeButton(p, uz, en, act, 40);
                UIKit.Place(b.GetComponent<RectTransform>(), TL, new Vector2(98, -372 - i * 78), new Vector2(480, 68));
                return b;
            }
            resumeButton = Item(0, "Davom etish", "Resume", () => SetPaused(false));
            settingsButton = Item(1, "Sozlamalar", "Settings", () => PauseTab(pauseSettings));
            controlsButton = Item(2, "Tugmalar", "Controls", () => PauseTab(pauseControls));
            Item(3, "Topshiriq", "How to survive", OpenBriefing);
            leaveButton = Item(4, "Bosh menyuga chiqish", "Leave to main menu", OnLeaveClicked);

            RectTransform Side(string name, float w, float h)
            {
                var s = UIKit.Card(p, name, UIKit.SolidPanel);
                UIKit.Place(s, new Vector2(1f, 0.5f), new Vector2(-90, 0), new Vector2(w, h));
                return s;
            }
            pauseTeam = Side("Team", StatTable.Width + 88f, 380);
            SharedViews.Heading(pauseTeam, "Jamoa", "Team");
            pauseTable = new StatTable(pauseTeam, TL, new Vector2(44, -120));
            pauseSettings = Side("Settings", 900, SharedViews.SettingsHeight);
            settingsFirst = SharedViews.Settings(pauseSettings);
            pauseControls = Side("Controls", 620, 740);
            SharedViews.Heading(pauseControls, "Tugmalar", "Controls");
            SharedViews.Controls(pauseControls, new Vector2(44, -128), 48f);
            pausePanel.SetActive(false);
        }

        void BuildResult(Transform root)
        {
            var p = UIKit.Panel(root, "Result", new Color(0.02f, 0.02f, 0.03f, 1f));
            UIKit.Stretch(p);
            resultBg = Backgrounds.Create(p, Backgrounds.Lose, 0.74f);
            resultTitle = Txt(p, 150, TextAnchor.UpperCenter, Color.white, UIKit.Bold, TC, new Vector2(0, -90), new Vector2(1700, 170));
            resultReason = Txt(p, 36, TextAnchor.UpperCenter, UIKit.TextColor, UIKit.Font, TC, new Vector2(0, -284), new Vector2(1400, 48));

            Text Stat(int i, string icon, string uz, string en)
            {
                float x = (i - 1) * 300f;
                Ico(p, icon, UIKit.Accent, TC, new Vector2(x - 60, -372), new Vector2(46, 46));
                UIKit.Label(p, uz, en, 26, TextAnchor.UpperCenter, UIKit.Muted).rectTransform.SetPlace(TC, new Vector2(x, -434), new Vector2(280, 36));
                return Txt(p, 64, TextAnchor.MiddleLeft, Color.white, UIKit.Bold, TC, new Vector2(x + 66, -360), new Vector2(180, 70));
            }
            resultWave = Stat(0, "UI/clock", "To'lqin", "Wave");
            resultKills = Stat(1, "UI/skull", "O'ldirilgan zombi", "Zombies killed");
            resultScore = Stat(2, "UI/star", "Jamoa hisobi", "Team score");
            resultTable = new StatTable(p, TC, new Vector2(0, -510));

            resultMenuButton = UIKit.MakeSecondary(p, "Bosh menyu", "Main menu", LeaveToMenu, 34);
            UIKit.Place(resultMenuButton.GetComponent<RectTransform>(), BC, new Vector2(-226, 100), new Vector2(420, 84));
            restartButton = UIKit.MakeButton(p, "Yana o'ynash", "Play again", () => { if (SessionManager.Instance != null) SessionManager.Instance.RestartGame(); }, 36, true);
            UIKit.Place(restartButton.GetComponent<RectTransform>(), BC, new Vector2(226, 100), new Vector2(420, 84));
            restartHint = UIKit.Label(p, "Xona egasi yangi o'yinni boshlashini kuting...", "Waiting for the host to start again...", 28, TextAnchor.MiddleCenter, UIKit.Muted);
            restartHint.rectTransform.SetPlace(BC, new Vector2(226, 100), new Vector2(420, 84));

            resultPanel = p.gameObject;
            resultPanel.SetActive(false);
        }

        // ================================================================ Yangilash

        void Update()
        {
            HandleInput();

            var local = PlayerController.Local;
            var gm = GameManager.Instance;
            if (local == null || gm == null)
            {
                waveTitle.text = Loc.T("Yuklanmoqda...", "Loading...");
                return;
            }

            var health = local.GetComponent<PlayerHealth>();
            Subscribe(health);
            StartBriefing();
            UpdateVitals(local, health);
            UpdateWeapon(local);
            UpdateWave(gm);
            UpdateObjectives(gm);
            UpdateMates(health);
            UpdatePrompt(local, health);
            UpdateMessages();
            UpdateDown(local, health);

            int up = 0;
            foreach (var p in PlayerHealth.All) if (p.IsUp) up++;
            int t = Mathf.CeilToInt(gm.TimeLeft.Value);
            timeText.text = $"{t / 60}:{t % 60:00}";
            timeText.color = t < 60 ? new Color(1f, 0.45f, 0.4f) : Color.white;
            aliveText.text = $"{up}/{PlayerHealth.All.Count}";
            scoreText.text = ScoreManager.Instance != null ? ScoreManager.Instance.TeamScore.Value.ToString() : "0";

            crosshair.SetActive(health.IsUp && !paused && !resultShown && !mapFull && !scoreboardPanel.activeSelf);
            if (scoreboardPanel.activeSelf) scoreTable.Refresh();
            if (paused)
            {
                if (pauseTeam.gameObject.activeSelf) pauseTable.Refresh();
                leaveButton.label.text = Time.unscaledTime < leaveConfirmUntil ? Loc.T("Aniqmi? Yana bosing", "Sure? Press again") : Loc.T("Bosh menyuga chiqish", "Leave to main menu");
            }
            UpdateMinimap(local);
            UpdateResult(gm);
        }

        void UpdateVitals(PlayerController local, PlayerHealth health)
        {
            float hp = health.Health.Value / PlayerHealth.MaxHealth;
            bool low = hp < 0.35f;
            trail = hp > trail ? hp : Mathf.MoveTowards(trail, hp, Time.deltaTime * 0.35f);
            UIKit.SetBar(healthFill, hp);
            UIKit.SetBar(healthTrail, trail);
            UIKit.SetBar(staminaFill, local.Stamina / local.MaxStamina);
            healthText.text = Mathf.CeilToInt(health.Health.Value).ToString();
            float beat = low ? 0.5f + 0.5f * Mathf.Sin(Time.time * 7f) : 0f;
            healthText.color = Color.Lerp(Color.white, new Color(1f, 0.4f, 0.35f), beat);
            healthImg.color = healthIcon.color = Color.Lerp(UIKit.Danger, new Color(1f, 0.45f, 0.35f), beat);

            hurtFlash = Mathf.MoveTowards(hurtFlash, 0f, Time.deltaTime * 1.5f);
            float lowGlow = Mathf.Clamp01(1f - health.Health.Value / 45f) * (0.5f + 0.15f * Mathf.Sin(Time.time * 6f));
            damageOverlay.color = new Color(0.5f, 0.01f, 0.01f, Mathf.Min(0.9f, hurtFlash * 0.6f + (health.IsUp ? lowGlow : 0.55f)));
        }

        void UpdateWeapon(PlayerController local)
        {
            var inv = local.GetComponent<InventoryManager>();
            bool rifle = local.GetComponent<PlayerCombat>().Slot == 1;
            weaponName.text = rifle ? Loc.T("Miltiq", "Rifle") : Loc.T("Lom", "Crowbar");
            bool reloading = rifle && inv.Reloading.Value;
            ammoMag.fontSize = reloading ? 40 : 76;
            ammoMag.text = !rifle ? "" : reloading ? Loc.T("O'qlanmoqda", "Reloading") : inv.Mag.Value.ToString();
            ammoReserve.text = rifle && !reloading ? "/ " + inv.Reserve.Value : "";
            ammoMag.color = rifle && !reloading && inv.Mag.Value <= 6 ? new Color(1f, 0.45f, 0.4f) : Color.white;
            ammoMag.rectTransform.anchoredPosition = new Vector2(reloading ? -Margin : -Margin - 92f, Margin + 98f);
            weaponName.rectTransform.anchoredPosition = new Vector2(-Margin, rifle ? Margin + 172f : Margin + 98f);
            Paint(slotRifle, rifle, true);
            Paint(slotCrowbar, !rifle, true);
            Paint(slotMed, false, inv.Medkits.Value > 0);
            slotMed.count.text = inv.Medkits.Value.ToString();
            slotMed.count.color = inv.Medkits.Value > 0 ? Color.white : UIKit.Muted;
        }

        static void Paint(WeaponSlot s, bool active, bool usable)
        {
            s.line.enabled = active;
            s.box.color = active ? new Color(0.13f, 0.14f, 0.14f, 0.94f) : UIKit.PanelColor;
            s.icon.color = active ? Color.white : new Color(1f, 1f, 1f, usable ? 0.55f : 0.22f);
        }

        void UpdateWave(GameManager gm)
        {
            var wm = WaveManager.Instance;
            if (wm == null) return;
            int w = wm.Wave.Value, done = w;
            string next = Mathf.CeilToInt(wm.Countdown.Value).ToString();
            switch (wm.Phase.Value)
            {
                case WavePhase.Prep:
                    done = 0;
                    waveTitle.text = Loc.T("Tayyorlaning", "Get ready");
                    waveSub.text = WaveManager.AnyoneReading() ? "Waiting for your team to read the plan" : Loc.T($"Birinchi to'lqingacha {next} soniya", $"First wave in {next} seconds");
                    break;
                case WavePhase.Fighting:
                    done = w - 1;
                    waveTitle.text = Loc.T($"{w}-to'lqin: ", $"Wave {w}: ") + WaveManager.NameOfWave(w);
                    waveSub.text = Loc.T($"Qolgan zombilar: {wm.ZombiesLeft.Value}", $"Zombies left: {wm.ZombiesLeft.Value}");
                    break;
                case WavePhase.Break:
                    waveTitle.text = Loc.T($"{w}-to'lqin yengildi", $"Wave {w} cleared");
                    waveSub.text = Loc.T($"Keyingisigacha {next} soniya", $"Next wave in {next} seconds");
                    break;
                default:
                    bool open = gm.EvacOpen.Value;
                    waveTitle.text = open ? Loc.T("Vertolyotga yuguring!", "Run to the helicopter!") : Loc.T("Hamma to'lqinlar yengildi", "All waves survived");
                    waveSub.text = open ? Loc.T("Xaritadagi yashil H belgisi", "The green H marker on the map") : Loc.T("Qolgan vazifalarni bajaring", "Finish the remaining objectives");
                    break;
            }
            for (int i = 0; i < pips.Length; i++)
                pips[i].color = i < done ? UIKit.Good : i == done && wm.Phase.Value == WavePhase.Fighting ? UIKit.Accent : new Color(1f, 1f, 1f, 0.25f);
        }

        void UpdateObjectives(GameManager gm)
        {
            var wm = WaveManager.Instance;
            bool gen = gm.GeneratorOn.Value;
            int waves = wm == null ? 0 : wm.AllWavesDone.Value ? WaveManager.TotalWaves : Mathf.Max(0, wm.Wave.Value - (wm.Phase.Value == WavePhase.Fighting ? 1 : 0));
            bool parts = gm.Batteries.Value >= GameManager.BatteriesNeeded && gm.Metal.Value >= GameManager.MetalNeeded;
            Show(oBattery, gen || gm.Batteries.Value >= GameManager.BatteriesNeeded, $"{Mathf.Min(gm.Batteries.Value, GameManager.BatteriesNeeded)}/{GameManager.BatteriesNeeded}", true);
            Show(oMetal, gen || gm.Metal.Value >= GameManager.MetalNeeded, $"{Mathf.Min(gm.Metal.Value, GameManager.MetalNeeded)}/{GameManager.MetalNeeded}", true);
            Show(oGen, gen, "", parts); // qismlar yig'ilmaguncha va evakuatsiya ochilmaguncha xira turadi
            Show(oKey, gm.HasKeycard.Value, "", true);
            Show(oWave, wm != null && wm.AllWavesDone.Value, $"{waves}/{WaveManager.TotalWaves}", true);
            Show(oEvac, gm.State.Value == GameState.Victory, "", gm.EvacOpen.Value);
        }

        static void Show(Objective o, bool done, string value, bool available)
        {
            o.icon.sprite = UIKit.Icon(done ? "UI/check" : "UI/box");
            o.icon.color = done ? UIKit.Good : available ? UIKit.TextColor : new Color(1f, 1f, 1f, 0.35f);
            bool showValue = !done && value.Length > 0;
            o.value.text = showValue ? value : "";
            o.label.color = done || !available ? new Color(0.75f, 0.77f, 0.77f, 0.6f) : UIKit.TextColor;
            o.label.rectTransform.anchoredPosition = new Vector2(Margin + (showValue ? 84f : 38f), o.label.rectTransform.anchoredPosition.y);
        }

        void UpdateMates(PlayerHealth me)
        {
            int i = 0;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || p == me || i >= mates.Count) continue;
                var m = mates[i++];
                m.go.SetActive(true);
                int hero = p.GetComponent<PlayerController>().ColorIndex.Value;
                m.icon.color = GameSettings.HeroColor(hero);
                m.name.text = GameSettings.HeroName(hero);
                m.state.text = p.IsDead.Value ? Loc.T("Halok bo'ldi", "Dead") : p.IsDown.Value ? Loc.T("Yordam kerak!", "Needs help!") : Mathf.CeilToInt(p.Health.Value).ToString();
                m.state.color = p.IsDown.Value ? new Color(1f, 0.45f, 0.4f) : UIKit.Muted;
                UIKit.SetBar(m.fill, p.IsUp ? p.Health.Value / PlayerHealth.MaxHealth : 0f);
            }
            for (; i < mates.Count; i++) mates[i].go.SetActive(false);
        }

        void UpdatePrompt(PlayerController local, PlayerHealth health)
        {
            string s = health.IsUp && !mapFull ? local.GetComponent<PlayerInteraction>().Prompt : "";
            promptBox.SetActive(s.Length > 0);
            if (s.Length > 0)
            {
                bool key = s.StartsWith("[E] ");
                promptKey.SetActive(key);
                promptText.text = key ? s.Substring(4) : s;
                float x = key ? 66f : 24f;
                promptText.rectTransform.anchoredPosition = new Vector2(x, 0);
                promptRect.sizeDelta = new Vector2(promptText.preferredWidth + x + 26f, 60f);
            }

            RevivalSystem shown = null;
            foreach (var p in PlayerHealth.All)
            {
                if (p == health || !p.IsDown.Value || p.IsDead.Value) continue;
                if (Vector3.Distance(p.transform.position, local.transform.position) > RevivalSystem.ReviveRange + 1f) continue;
                shown = p.GetComponent<RevivalSystem>();
                break;
            }
            bool reviving = shown != null && health.IsUp && shown.Progress.Value > 0f;
            reviveGroup.SetActive(reviving);
            if (reviving) UIKit.SetBar(reviveFill, shown.Progress.Value);
        }

        void UpdateDown(PlayerController local, PlayerHealth health)
        {
            bool dead = health.IsDead.Value, down = health.IsDown.Value && !dead;
            downGroup.SetActive((down || dead) && !mapFull);
            downBar.SetActive(down);
            if (down)
            {
                float rev = local.GetComponent<RevivalSystem>().Progress.Value;
                int sec = Mathf.CeilToInt(health.BleedTimeLeft.Value);
                downTitle.text = Loc.T("Siz yiqildingiz", "You are down");
                downText.text = rev > 0f ? Loc.T($"Sizni tiriltirishmoqda: {Mathf.RoundToInt(rev * 100)}%", $"You are being revived: {Mathf.RoundToInt(rev * 100)}%")
                    : Loc.T($"Sherigingiz sizni {sec} soniya ichida tiriltirishi mumkin", $"Hold on! A teammate can revive you: {sec} s");
                UIKit.SetBar(downFill, rev > 0f ? rev : health.BleedTimeLeft.Value / PlayerHealth.BleedOutTime);
            }
            else if (dead)
            {
                downTitle.text = Loc.T("Siz halok bo'ldingiz", "You died");
                bool anyUp = false;
                foreach (var p in PlayerHealth.All) if (p.IsUp) anyUp = true;
                downText.text = anyUp ? Loc.T("Jamoangiz hali kurashmoqda", "Your team is still fighting") : "The zombies got you";
            }
        }

        // ================================================================ Boshqaruv

        void HandleInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (Platform.Web && WatchPointerLock()) return;

            if (briefing)
            {
                if (kb.escapeKey.wasPressedThisFrame) CloseBriefing();
                return;
            }
            if (kb.escapeKey.wasPressedThisFrame && !resultShown)
            {
                // Esc bitta qadam orqaga: xarita, keyin pauza bo'limi, keyin pauzaning o'zi
                if (mapFull) SetMapFull(false);
                else if (paused && !pauseTeam.gameObject.activeSelf) PauseTab(pauseTeam);
                else SetPaused(!paused);
            }
            if (kb.mKey.wasPressedThisFrame && !paused && !resultShown) SetMapFull(!mapFull);
            scoreboardPanel.SetActive((kb.tabKey.isPressed || debugScores) && !paused && !resultShown);

            InputBlocked = paused || resultShown;
        }

        void PauseTab(RectTransform tab)
        {
            var from = pauseSettings.gameObject.activeSelf ? settingsButton : pauseControls.gameObject.activeSelf ? controlsButton : resumeButton;
            foreach (var t in new[] { pauseTeam, pauseSettings, pauseControls }) t.gameObject.SetActive(t == tab);
            settingsButton.Current = tab == pauseSettings; controlsButton.Current = tab == pauseControls;
            if (tab == pauseSettings) UIKit.Focus(settingsFirst);
            else if (tab == pauseControls) UIKit.Focus(controlsButton);
            else if (tab == pauseTeam) UIKit.Focus(from);
        }

        void SetPaused(bool value)
        {
            paused = value;
            leaveConfirmUntil = 0f;
            pausePanel.SetActive(value);
            hud.gameObject.SetActive(!value);
            minimapPanel.SetActive(!value);
            InputBlocked = paused || resultShown;
            ApplyCursor();
            if (value) { PauseTab(pauseTeam); UIKit.Focus(resumeButton); }
            else UIKit.Focus(null);
        }

        void OnLeaveClicked()
        {
            if (Time.unscaledTime < leaveConfirmUntil) { LeaveToMenu(); return; }
            leaveConfirmUntil = Time.unscaledTime + 3f; // tasodifan chiqib ketmaslik uchun ikkinchi bosish kerak
        }

        float lockHeld, lockLostAt = -1f;

        /// <summary>
        /// Brauzerda Esc avval sichqonchani bo'shatadi, tugma bosilgani esa o'yinga yetib kelmasligi mumkin: shuning uchun qulf yo'qolsa pauza ochiladi.
        /// True qaytsa, shu kadrda tugmalar o'qilmaydi (bitta Esc ikki marta hisoblanmasin).
        /// </summary>
        bool WatchPointerLock()
        {
            if (Time.unscaledTime - lockLostAt < 0.3f && lockLostAt >= 0f) return true;
            if (paused || resultShown || briefing) { lockHeld = 0f; return false; }
            if (Cursor.lockState == CursorLockMode.Locked) { lockHeld += Time.unscaledDeltaTime; return false; }
            if (lockHeld > 0.5f)
            {
                lockLostAt = Time.unscaledTime; lockHeld = 0f;
                if (mapFull) SetMapFull(false);
                SetPaused(true);
                return true;
            }
            lockHeld = 0f;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ApplyCursor(); // brauzer qulfni faqat bosishdan keyin beradi
            return false;
        }

        void ApplyCursor()
        {
            bool free = paused || resultShown || briefing;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        void LeaveToMenu()
        {
            Time.timeScale = 1f;
            if (NetworkManagerController.Instance != null) NetworkManagerController.Instance.Disconnect();
        }

        // ================================================================ Xabarlar

        void Subscribe(PlayerHealth health)
        {
            if (subscribedHealth == health) return;
            if (subscribedHealth != null) subscribedHealth.OnHurt -= OnHurt;
            subscribedHealth = health;
            if (health != null) { health.OnHurt += OnHurt; trail = health.Health.Value / PlayerHealth.MaxHealth; }
        }

        void OnHurt()
        {
            hurtFlash = 1f;
            Audio.Sfx.Play2D(Audio.ProceduralAudio.Hurt, 0.8f);
        }

        void AddMessage(string text)
        {
            lastMessage = text;
            messages.Add(new Msg { text = text, until = Time.time + 4.5f });
            if (messages.Count > 3) messages.RemoveAt(0);
        }

        void UpdateMessages()
        {
            messages.RemoveAll(m => m.until < Time.time);
            string s = "";
            foreach (var m in messages) s += Loc.Pick(m.text) + "\n";
            announceText.text = s;
            float left = messages.Count > 0 ? messages[messages.Count - 1].until - Time.time : 0f;
            var c = announceText.color; c.a = Mathf.Clamp01(left / 0.6f); announceText.color = c;
        }

        // ================================================================ Yakun

        void UpdateResult(GameManager gm)
        {
            bool over = gm.State.Value == GameState.Victory || gm.State.Value == GameState.Defeat;
            if (!over)
            {
                resultDelay = 0f;
                if (resultShown)
                {
                    resultShown = false;
                    resultPanel.SetActive(false);
                    hud.gameObject.SetActive(true);
                    minimapPanel.SetActive(true);
                    UIKit.Focus(null);
                    ApplyCursor();
                }
                return;
            }

            resultDelay += Time.deltaTime;
            if (resultDelay < 1.5f) return;
            if (resultShown) { resultTable.Refresh(); return; }

            resultShown = true;
            paused = briefing = false;
            pausePanel.SetActive(false);
            briefingPanel.SetActive(false);
            scoreboardPanel.SetActive(false);
            if (mapFull) SetMapFull(false);
            hud.gameObject.SetActive(false);
            minimapPanel.SetActive(false);
            resultPanel.SetActive(true);
            InputBlocked = true;
            ApplyCursor();

            bool win = gm.State.Value == GameState.Victory;
            resultBg.SetImages(win ? Backgrounds.Win : Backgrounds.Lose);
            resultTitle.text = win ? Loc.T("Omon qoldingiz!", "You survived!") : Loc.T("Mag'lubiyat", "Defeat");
            resultTitle.color = win ? UIKit.Good : new Color(1f, 0.42f, 0.36f);
            resultReason.text = win ? Loc.T("Jamoa shahardan birga qutulib chiqdi.", "The team escaped the city together.") : Loc.Pick(lastMessage);
            var wm = WaveManager.Instance; var sm = ScoreManager.Instance;
            resultWave.text = wm != null ? $"{wm.Wave.Value}/{WaveManager.TotalWaves}" : "-";
            resultKills.text = sm != null ? sm.TeamKills.Value.ToString() : "0";
            resultScore.text = sm != null ? sm.TeamScore.Value.ToString() : "0";
            resultTable.Refresh();

            bool host = NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
            restartButton.gameObject.SetActive(host);
            restartHint.gameObject.SetActive(!host);
            UIKit.Focus(host ? restartButton : resultMenuButton);
        }

        // ================================================================ Sinov uchun

        bool debugScores;
        public void DebugScores(bool on) => debugScores = on;

        public void DebugPause(int tab) // -1 yopish, 0 jamoa, 1 sozlamalar, 2 tugmalar
        {
            SetPaused(tab >= 0);
            if (tab > 0) PauseTab(tab == 1 ? pauseSettings : pauseControls);
        }
    }

    /// <summary>RectTransform uchun qisqa joylashtirish yordamchisi.</summary>
    public static class RectExt
    {
        public static void SetPlace(this RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            UIKit.Place(rt, anchor, pos, size);
        }
    }
}
