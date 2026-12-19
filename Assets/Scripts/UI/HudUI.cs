using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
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
    /// O'yin ichidagi interfeys: HUD, xabarlar, minixarita (M), hisob jadvali (Tab), pauza (Esc),
    /// g'alaba/mag'lubiyat ekrani. Interfeys koddan quriladi va faqat mahalliy o'yinchiga xizmat qiladi.
    /// </summary>
    public class HudUI : MonoBehaviour
    {
        public static bool InputBlocked { get; private set; }

        Canvas canvas;
        RectTransform healthFill, staminaFill, reviveFill, downFill;
        Text ammoText, medText, waveText, topRightText, objectiveText, promptText, announceText, downText, reviveLabel;
        Image damageOverlay;
        GameObject pausePanel, resultPanel, scoreboardPanel, minimapPanel, reviveGroup, downGroup, crosshair;
        Text resultTitle, resultStats, scoreboardText, pauseTeamText;
        Button restartButton;
        Text restartHint;

        float mapOrtho = 32f;
        RectTransform mapFrame, mapRaw;
        Text mapLabel;
        bool mapFull;
        readonly System.Collections.Generic.List<Image> markers = new System.Collections.Generic.List<Image>();

        PlayerHealth subscribedHealth;
        float hurtFlash;
        float resultDelay;
        bool paused;
        bool resultShown;

        struct Msg { public string text; public float until; }
        readonly List<Msg> messages = new List<Msg>();

        void Awake()
        {
            UIKit.EnsureEventSystem();
            BuildUI();
            BuildMinimap();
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
            var root = canvas.transform;

            // Zarar vinyeti (butun ekran)
            var dmg = UIKit.Panel(root, "DamageOverlay", new Color(0.7f, 0f, 0f, 0f));
            UIKit.Stretch(dmg);
            damageOverlay = dmg.GetComponent<Image>();
            damageOverlay.raycastTarget = false;

            // Nishon
            var ch = new GameObject("Crosshair", typeof(RectTransform));
            ch.transform.SetParent(root, false);
            UIKit.Place(ch.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 30));
            var h = UIKit.Panel(ch.transform, "h", new Color(1, 1, 1, 0.85f));
            UIKit.Place(h, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18, 2));
            var v = UIKit.Panel(ch.transform, "v", new Color(1, 1, 1, 0.85f));
            UIKit.Place(v, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2, 18));
            h.GetComponent<Image>().raycastTarget = false;
            v.GetComponent<Image>().raycastTarget = false;
            crosshair = ch;

            // Pastki-chap: salomatlik, stamina, o'q-dori
            var stats = UIKit.Panel(root, "Stats", UIKit.PanelColor);
            UIKit.Place(stats, new Vector2(0, 0), new Vector2(30, 30), new Vector2(520, 190));
            UIKit.Label(stats, "HEALTH", 22, TextAnchor.MiddleLeft, UIKit.TextColor)
                .rectTransform.SetPlace(new Vector2(0, 1), new Vector2(20, -12), new Vector2(200, 28));
            healthFill = UIKit.MakeBar(stats, new Color(0.85f, 0.15f, 0.15f), out var hb);
            UIKit.Place(hb, new Vector2(0, 1), new Vector2(20, -42), new Vector2(480, 26));
            UIKit.Label(stats, "STAMINA", 22, TextAnchor.MiddleLeft, UIKit.TextColor)
                .rectTransform.SetPlace(new Vector2(0, 1), new Vector2(20, -72), new Vector2(200, 28));
            staminaFill = UIKit.MakeBar(stats, new Color(0.95f, 0.75f, 0.15f), out var sb);
            UIKit.Place(sb, new Vector2(0, 1), new Vector2(20, -102), new Vector2(480, 18));
            ammoText = UIKit.Label(stats, "", 34, TextAnchor.MiddleLeft, Color.white);
            ammoText.rectTransform.SetPlace(new Vector2(0, 0), new Vector2(20, 14), new Vector2(300, 44));
            medText = UIKit.Label(stats, "", 26, TextAnchor.MiddleRight, UIKit.TextColor);
            medText.rectTransform.SetPlace(new Vector2(1, 0), new Vector2(-20, 14), new Vector2(190, 44));

            // Yuqori-markaz: to'lqin
            var wave = UIKit.Panel(root, "Wave", UIKit.PanelColor);
            UIKit.Place(wave, new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(720, 90));
            waveText = UIKit.Label(wave, "", 30, TextAnchor.MiddleCenter, Color.white);
            UIKit.Stretch(waveText.rectTransform);

            // Yuqori-o'ng: taymer, omon qolganlar, hisob
            var tr = UIKit.Panel(root, "TopRight", UIKit.PanelColor);
            UIKit.Place(tr, new Vector2(1, 1), new Vector2(-30, -20), new Vector2(330, 120));
            topRightText = UIKit.Label(tr, "", 26, TextAnchor.UpperLeft, Color.white);
            UIKit.Stretch(topRightText.rectTransform);
            topRightText.rectTransform.offsetMin = new Vector2(16, 8);
            topRightText.rectTransform.offsetMax = new Vector2(-8, -8);

            // Chap: vazifalar
            var obj = UIKit.Panel(root, "Objectives", UIKit.PanelColor);
            UIKit.Place(obj, new Vector2(0, 0.5f), new Vector2(30, 120), new Vector2(720, 190));
            UIKit.Label(obj, "OBJECTIVES", 24, TextAnchor.UpperLeft, UIKit.Accent)
                .rectTransform.SetPlace(new Vector2(0, 1), new Vector2(18, -10), new Vector2(300, 30));
            objectiveText = UIKit.Label(obj, "", 25, TextAnchor.UpperLeft, UIKit.TextColor);
            objectiveText.rectTransform.SetPlace(new Vector2(0, 1), new Vector2(18, -46), new Vector2(690, 140));

            // Markaz-past: maslahat
            promptText = UIKit.Label(root, "", 32, TextAnchor.MiddleCenter, Color.white);
            UIKit.Place(promptText.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 260), new Vector2(1300, 50));
            promptText.gameObject.AddComponent<Shadow>();

            // Xabarlar
            announceText = UIKit.Label(root, "", 34, TextAnchor.UpperCenter, new Color(1f, 0.85f, 0.4f));
            UIKit.Place(announceText.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(1300, 220));
            announceText.gameObject.AddComponent<Shadow>();

            // Tiriltirish jarayoni (jamoadosh yiqilganda)
            reviveGroup = new GameObject("Revive", typeof(RectTransform));
            reviveGroup.transform.SetParent(root, false);
            UIKit.Place(reviveGroup.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0, -130), new Vector2(520, 70));
            reviveLabel = UIKit.Label(reviveGroup.transform, "REVIVING...", 26, TextAnchor.UpperCenter, Color.white);
            UIKit.Place(reviveLabel.rectTransform, new Vector2(0.5f, 1), Vector2.zero, new Vector2(520, 30));
            reviveFill = UIKit.MakeBar(reviveGroup.transform, new Color(0.3f, 0.9f, 0.4f), out var rb);
            UIKit.Place(rb, new Vector2(0.5f, 0), Vector2.zero, new Vector2(520, 30));
            reviveGroup.SetActive(false);

            // O'zimiz yiqilganda
            downGroup = new GameObject("Down", typeof(RectTransform));
            downGroup.transform.SetParent(root, false);
            UIKit.Place(downGroup.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(1000, 160));
            downText = UIKit.Label(downGroup.transform, "", 40, TextAnchor.UpperCenter, new Color(1f, 0.4f, 0.4f));
            UIKit.Place(downText.rectTransform, new Vector2(0.5f, 1), Vector2.zero, new Vector2(1000, 110));
            downFill = UIKit.MakeBar(downGroup.transform, new Color(0.9f, 0.2f, 0.2f), out var db);
            UIKit.Place(db, new Vector2(0.5f, 0), Vector2.zero, new Vector2(600, 24));
            downGroup.SetActive(false);

            BuildScoreboard(root);
            BuildPause(root);
            BuildResult(root);
        }

        void BuildScoreboard(Transform root)
        {
            var p = UIKit.Panel(root, "Scoreboard", new Color(0.04f, 0.05f, 0.07f, 0.92f));
            UIKit.Place(p, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 420));
            UIKit.Label(p, "TEAM SCOREBOARD", 36, TextAnchor.UpperCenter, UIKit.Accent)
                .rectTransform.SetPlace(new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(900, 50));
            scoreboardText = UIKit.Label(p, "", 28, TextAnchor.UpperLeft, UIKit.TextColor);
            scoreboardText.rectTransform.SetPlace(new Vector2(0.5f, 1), new Vector2(0, -80), new Vector2(940, 320));
            scoreboardPanel = p.gameObject;
            scoreboardPanel.SetActive(false);
        }

        void BuildPause(Transform root)
        {
            var p = UIKit.Panel(root, "Pause", new Color(0.04f, 0.05f, 0.07f, 0.95f));
            UIKit.Place(p, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 820));
            UIKit.Label(p, "PAUSED", 48, TextAnchor.UpperCenter, UIKit.Accent)
                .rectTransform.SetPlace(new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(700, 64));
            UIKit.Label(p, "The game continues for other players.", 22, TextAnchor.UpperCenter, new Color(1, 1, 1, 0.6f))
                .rectTransform.SetPlace(new Vector2(0.5f, 1), new Vector2(0, -80), new Vector2(700, 30));

            var resume = UIKit.MakeButton(p, "Resume", () => SetPaused(false));
            UIKit.Place(resume.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(520, 64));

            UIKit.Label(p, "Mouse sensitivity", 24, TextAnchor.MiddleLeft, UIKit.TextColor)
                .rectTransform.SetPlace(new Vector2(0.5f, 1), new Vector2(-130, -220), new Vector2(240, 32));
            var s1 = UIKit.MakeSlider(p, 0.02f, 0.3f, GameSettings.Sensitivity, v => GameSettings.Sensitivity = v);
            UIKit.Place(s1.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(150, -220), new Vector2(260, 32));

            UIKit.Label(p, "Volume", 24, TextAnchor.MiddleLeft, UIKit.TextColor)
                .rectTransform.SetPlace(new Vector2(0.5f, 1), new Vector2(-130, -270), new Vector2(240, 32));
            var s2 = UIKit.MakeSlider(p, 0f, 1f, GameSettings.MasterVolume, v => GameSettings.MasterVolume = v);
            UIKit.Place(s2.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(150, -270), new Vector2(260, 32));

            UIKit.Label(p, "TEAM STATUS", 26, TextAnchor.UpperLeft, UIKit.Accent)
                .rectTransform.SetPlace(new Vector2(0.5f, 1), new Vector2(0, -330), new Vector2(660, 34));
            pauseTeamText = UIKit.Label(p, "", 24, TextAnchor.UpperLeft, UIKit.TextColor);
            pauseTeamText.rectTransform.SetPlace(new Vector2(0.5f, 1), new Vector2(0, -370), new Vector2(660, 200));

            UIKit.Label(p, "WASD move · Shift sprint · Space jump · LMB attack · 1 rifle · 2 axe · Q switch\nR reload · H medkit · E interact/revive · F flashlight · Tab scores · M map",
                    20, TextAnchor.UpperLeft, new Color(1, 1, 1, 0.55f))
                .rectTransform.SetPlace(new Vector2(0.5f, 1), new Vector2(0, -580), new Vector2(680, 70));

            var menu = UIKit.MakeButton(p, "Return to Main Menu", LeaveToMenu);
            UIKit.Place(menu.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(520, 64));

            pausePanel = p.gameObject;
            pausePanel.SetActive(false);
        }

        Backgrounds resultBg;

        void BuildResult(Transform root)
        {
            var p = UIKit.Panel(root, "Result", new Color(0.02f, 0.02f, 0.03f, 0.93f));
            UIKit.Place(p, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 720));
            resultBg = Backgrounds.Create(p, Backgrounds.Lose, 0.6f);
            resultTitle = UIKit.Label(p, "", 72, TextAnchor.UpperCenter, Color.white);
            resultTitle.rectTransform.SetPlace(new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(900, 100));
            resultStats = UIKit.Label(p, "", 28, TextAnchor.UpperLeft, UIKit.TextColor);
            resultStats.rectTransform.SetPlace(new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(900, 360));

            restartButton = UIKit.MakeButton(p, "Restart (new round)", () =>
            {
                if (SessionManager.Instance != null) SessionManager.Instance.RestartGame();
            });
            UIKit.Place(restartButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0, 130), new Vector2(560, 64));
            restartHint = UIKit.Label(p, "Waiting for the host to restart...", 24, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.6f));
            UIKit.Place(restartHint.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 130), new Vector2(700, 64));

            var menu = UIKit.MakeButton(p, "Main Menu", LeaveToMenu);
            UIKit.Place(menu.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(560, 64));

            resultPanel = p.gameObject;
            resultPanel.SetActive(false);
        }

        RectTransform mapImg;
        readonly List<Text> mapLabels = new List<Text>();

        void BuildMinimap()
        {
            var frame = UIKit.Panel(canvas.transform, "Minimap", new Color(0, 0, 0, 0.75f));
            mapFrame = frame;
            UIKit.Place(frame, new Vector2(1, 1), new Vector2(-30, -150), new Vector2(276, 296));

            // Niqob (kesuvchi) konteyner: ichida xarita rasmi o'yinchi atrofida aylanadi
            var cont = new GameObject("MapMask", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            cont.transform.SetParent(frame, false);
            cont.GetComponent<Image>().color = new Color(0.08f, 0.1f, 0.09f, 1f);
            mapRaw = cont.GetComponent<RectTransform>();
            UIKit.Place(mapRaw, new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(256, 256));

            var img = new GameObject("MapImage", typeof(RectTransform), typeof(RawImage));
            img.transform.SetParent(mapRaw, false);
            var tex = SurvivalSceneRefs.Instance != null ? SurvivalSceneRefs.Instance.mapTexture : null;
            var ri = img.GetComponent<RawImage>();
            ri.texture = tex; ri.raycastTarget = false;
            mapImg = img.GetComponent<RectTransform>();
            mapImg.anchorMin = mapImg.anchorMax = new Vector2(0.5f, 0.5f);

            mapLabel = UIKit.Label(frame, "MAP  [M]", 20, TextAnchor.LowerCenter, new Color(1, 1, 1, 0.6f));
            mapLabel.rectTransform.SetPlace(new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(256, 24));

            // O'yinchi belgisi: sariq nuqta + oldinga ko'rsatkich (har doim tepaga qaraydi)
            var tick = UIKit.Panel(mapRaw, "YouTick", Color.white);
            UIKit.Place(tick, new Vector2(0.5f, 0.5f), new Vector2(0, 9), new Vector2(4, 12));
            tick.GetComponent<Image>().raycastTarget = false;
            var dot = UIKit.Panel(mapRaw, "You", new Color(1f, 0.9f, 0.2f));
            UIKit.Place(dot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12, 12));
            dot.GetComponent<Image>().raycastTarget = false;

            BuildLegend();
            minimapPanel = frame.gameObject;
            minimapPanel.SetActive(true); // doim ko'rinadi; M uni butun ekranga kattalashtiradi
        }

        // ================================================================ Yangilash

        void Update()
        {
            HandleInput();

            var local = PlayerController.Local;
            var gm = GameManager.Instance;
            var wm = WaveManager.Instance;

            if (local == null || gm == null)
            {
                waveText.text = "Loading...";
                return;
            }

            var health = local.GetComponent<PlayerHealth>();
            var inv = local.GetComponent<InventoryManager>();
            var inter = local.GetComponent<PlayerInteraction>();
            var rev = local.GetComponent<RevivalSystem>();
            Subscribe(health);

            // Salomatlik / stamina / o'q-dori
            UIKit.SetBar(healthFill, health.Health.Value / PlayerHealth.MaxHealth);
            UIKit.SetBar(staminaFill, local.Stamina / local.MaxStamina);
            ammoText.text = inv.Reloading.Value
                ? "RELOADING..."
                : $"AMMO  {inv.Mag.Value} / {inv.Reserve.Value}";
            medText.text = $"Medkits: {inv.Medkits.Value}  [H]";

            // To'lqin paneli
            if (wm != null)
            {
                switch (wm.Phase.Value)
                {
                    case WavePhase.Prep:
                        waveText.text = $"PREPARE\nFirst wave in {Mathf.CeilToInt(wm.Countdown.Value)}s";
                        break;
                    case WavePhase.Fighting:
                        waveText.text = $"WAVE {wm.Wave.Value}/{WaveManager.TotalWaves} - {WaveManager.NameOfWave(wm.Wave.Value)}\nZombies left: {wm.ZombiesLeft.Value}";
                        break;
                    case WavePhase.Break:
                        waveText.text = $"WAVE {wm.Wave.Value} CLEARED\nNext wave in {Mathf.CeilToInt(wm.Countdown.Value)}s";
                        break;
                    default:
                        waveText.text = gm.EvacOpen.Value ? "EVACUATE NOW!" : "ALL WAVES SURVIVED\nFinish the objectives";
                        break;
                }
            }

            // Yuqori-o'ng
            int up = 0, total = PlayerHealth.All.Count;
            foreach (var p in PlayerHealth.All) if (p.IsUp) up++;
            int t = Mathf.CeilToInt(gm.TimeLeft.Value);
            string score = ScoreManager.Instance != null ? ScoreManager.Instance.TeamScore.Value.ToString() : "0";
            topRightText.text = $"TIME  {t / 60:00}:{t % 60:00}\nSURVIVORS  {up}/{total}\nSCORE  {score}";

            objectiveText.text = gm.ObjectiveText();

            // Maslahat va xabarlar
            promptText.text = health.IsUp ? inter.Prompt : "";
            UpdateMessages();

            // Tiriltirish jarayoni: yaqin jamoadoshning progressi
            RevivalSystem shown = null;
            foreach (var p in PlayerHealth.All)
            {
                if (p == health || !p.IsDown.Value || p.IsDead.Value) continue;
                if (Vector3.Distance(p.transform.position, local.transform.position) > RevivalSystem.ReviveRange + 1f) continue;
                shown = p.GetComponent<RevivalSystem>();
                break;
            }
            reviveGroup.SetActive(shown != null && health.IsUp);
            if (shown != null) UIKit.SetBar(reviveFill, shown.Progress.Value);

            // O'zimiz yiqilganmiz
            bool down = health.IsDown.Value && !health.IsDead.Value;
            bool dead = health.IsDead.Value;
            downGroup.SetActive(down || dead);
            if (down)
            {
                downText.text = $"YOU ARE DOWN\nA teammate can revive you - {Mathf.CeilToInt(health.BleedTimeLeft.Value)}s";
                UIKit.SetBar(downFill, health.BleedTimeLeft.Value / PlayerHealth.BleedOutTime);
                if (rev.Progress.Value > 0f) downText.text += $"\nReviving... {Mathf.RoundToInt(rev.Progress.Value * 100)}%";
            }
            else if (dead)
            {
                downText.text = "YOU DIED\nWatch your team...";
                UIKit.SetBar(downFill, 0f);
            }

            // Zarar vinyeti
            hurtFlash = Mathf.MoveTowards(hurtFlash, 0f, Time.deltaTime * 1.5f);
            float low = Mathf.Clamp01(1f - health.Health.Value / 45f) * (0.25f + 0.1f * Mathf.Sin(Time.time * 6f));
            damageOverlay.color = new Color(0.7f, 0f, 0f, Mathf.Clamp01(hurtFlash * 0.5f + (health.IsUp ? low : 0.35f)));

            crosshair.SetActive(health.IsUp && !paused && !resultShown);

            UpdateScoreboard();
            UpdateMinimap(local);
            UpdateResult(gm);
        }

        void HandleInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.escapeKey.wasPressedThisFrame && !resultShown) SetPaused(!paused);
            if (kb.mKey.wasPressedThisFrame && !paused && !resultShown) SetMapFull(!mapFull);
            scoreboardPanel.SetActive(kb.tabKey.isPressed && !paused);

            InputBlocked = paused || resultShown;
        }

        void SetPaused(bool value)
        {
            paused = value;
            pausePanel.SetActive(value);
            InputBlocked = paused || resultShown;
            ApplyCursor();
            if (value) RefreshPauseTeam();
        }

        void ApplyCursor()
        {
            bool free = paused || resultShown;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        void RefreshPauseTeam()
        {
            var sb = new StringBuilder();
            foreach (var p in PlayerHealth.All) sb.AppendLine(PlayerLine(p));
            pauseTeamText.text = sb.ToString();
        }

        static string PlayerLine(PlayerHealth p)
        {
            var pc = p.GetComponent<PlayerController>();
            string hex = ColorUtility.ToHtmlStringRGB(GameSettings.HeroColor(pc.ColorIndex.Value));
            string name = GameSettings.HeroName(pc.ColorIndex.Value) + (p.IsOwner ? " (you)" : "");
            string status = p.IsDead.Value ? "<color=#ff5555>dead</color>"
                : p.IsDown.Value ? "<color=#ffaa33>down</color>"
                : $"<color=#88dd88>HP {Mathf.CeilToInt(p.Health.Value)}</color>";
            return $"<color=#{hex}>■</color> {name} - {status}";
        }

        void LeaveToMenu()
        {
            Time.timeScale = 1f;
            if (NetworkManagerController.Instance != null) NetworkManagerController.Instance.Disconnect();
        }

        // ================================================================ Qismlar

        void Subscribe(PlayerHealth health)
        {
            if (subscribedHealth == health) return;
            if (subscribedHealth != null) subscribedHealth.OnHurt -= OnHurt;
            subscribedHealth = health;
            if (health != null) health.OnHurt += OnHurt;
        }

        void OnHurt()
        {
            hurtFlash = 1f;
            Audio.Sfx.Play2D(Audio.ProceduralAudio.Hurt, 0.8f);
        }

        void AddMessage(string text)
        {
            messages.Add(new Msg { text = text, until = Time.time + 5f });
            if (messages.Count > 4) messages.RemoveAt(0);
        }

        void UpdateMessages()
        {
            messages.RemoveAll(m => m.until < Time.time);
            var sb = new StringBuilder();
            foreach (var m in messages) sb.AppendLine(m.text);
            announceText.text = sb.ToString();
        }

        void UpdateScoreboard()
        {
            if (!scoreboardPanel.activeSelf) return;
            var sb = new StringBuilder();
            sb.AppendLine("<color=#aaaaaa>HERO            KILLS   REVIVES   ITEMS   REPAIRS   STATUS</color>");
            foreach (var p in PlayerHealth.All)
            {
                var pc = p.GetComponent<PlayerController>();
                var st = p.GetComponent<PlayerStats>();
                string hex = ColorUtility.ToHtmlStringRGB(GameSettings.HeroColor(pc.ColorIndex.Value));
                string name = (GameSettings.HeroName(pc.ColorIndex.Value) + (p.IsOwner ? "*" : "")).PadRight(12);
                string status = p.IsDead.Value ? "dead" : p.IsDown.Value ? "down" : "alive";
                sb.AppendLine($"<color=#{hex}>{name}</color>   {st.Kills.Value,5}   {st.Revives.Value,7}   {st.Items.Value,5}   {st.Repairs.Value,7}   {status}");
            }
            if (ScoreManager.Instance != null)
                sb.AppendLine($"\nTEAM SCORE: {ScoreManager.Instance.TeamScore.Value}    TEAM KILLS: {ScoreManager.Instance.TeamKills.Value}");
            scoreboardText.text = sb.ToString();
        }

        public void DebugMapFull(bool f) { SetMapFull(f); }

        void SetMapFull(bool full)
        {
            mapFull = full;
            if (full)
            {
                UIKit.Place(mapFrame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700, 720));
                UIKit.Place(mapRaw, new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(680, 680));
                mapLabel.rectTransform.SetPlace(new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(680, 24));
                mapLabel.text = "[M] close map";
                legendPanel.SetActive(true);
                mapLabel.fontSize = 14;
                mapOrtho = 70f;
            }
            else
            {
                UIKit.Place(mapFrame, new Vector2(1, 1), new Vector2(-30, -150), new Vector2(276, 296));
                UIKit.Place(mapRaw, new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(256, 256));
                mapLabel.rectTransform.SetPlace(new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(256, 24));
                mapLabel.text = "MAP  [M]";
                legendPanel.SetActive(false);
                mapLabel.fontSize = 20;
                mapOrtho = 32f;
            }
        }

        static string KindLetter(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.Medkit: return "+";
                case ItemKind.Battery: return "B";
                case ItemKind.Metal: return "M";
                case ItemKind.Food: return "F";
                case ItemKind.Keycard: return "K";
                default: return "A";
            }
        }

        GameObject legendPanel;
        void BuildLegend()
        {
            var lp = UIKit.Panel(mapFrame, "Legend", new Color(0.05f, 0.05f, 0.08f, 0.92f));
            lp.anchorMin = lp.anchorMax = new Vector2(0f, 0.5f);
            lp.pivot = new Vector2(1f, 0.5f);
            lp.anchoredPosition = new Vector2(-10f, 0f);
            lp.sizeDelta = new Vector2(230f, 440f);
            UIKit.Label(lp, "KEY", 24, TextAnchor.UpperLeft, new Color(1f, 0.6f, 0.9f))
                .rectTransform.SetPlace(new Vector2(0, 1), new Vector2(14, -8), new Vector2(200, 32));
            var rows = new[]
            {
                ("You", new Color(1f, 0.9f, 0.2f), "^"),
                ("Teammate", new Color(0.35f, 0.6f, 1f), "P"),
                ("Generator (repair)", new Color(0.2f, 0.9f, 1f), "G"),
                ("Helipad (evacuate)", new Color(0.3f, 1f, 0.3f), "H"),
                ("Medkit", new Color(1f, 0.25f, 0.25f), "+"),
                ("Battery", new Color(1f, 0.9f, 0.2f), "B"),
                ("Metal scrap", new Color(0.75f, 0.75f, 0.8f), "M"),
                ("Food", new Color(1f, 0.55f, 0.15f), "F"),
                ("Keycard", new Color(0.9f, 0.3f, 1f), "K"),
                ("Ammo box", new Color(0.6f, 1f, 0.4f), "A"),
            };
            float y = -48f;
            foreach (var r in rows)
            {
                var ic = UIKit.Panel(lp, "I", r.Item2);
                UIKit.Place(ic, new Vector2(0, 1), new Vector2(14, y), new Vector2(26, 26));
                var lt = UIKit.Label(ic, r.Item3, 17, TextAnchor.MiddleCenter, Color.black);
                UIKit.Stretch(lt.rectTransform);
                UIKit.Label(lp, r.Item1, 17, TextAnchor.MiddleLeft, Color.white)
                    .rectTransform.SetPlace(new Vector2(0, 1), new Vector2(50, y), new Vector2(175, 26));
                y -= 36f;
            }
            legendPanel = lp.gameObject;
            legendPanel.SetActive(false);
        }

        static Color KindColor(ZombieSurvival.Inventory.ItemKind k)
        {
            switch (k)
            {
                case ZombieSurvival.Inventory.ItemKind.Medkit: return new Color(1f, 0.25f, 0.25f);
                case ZombieSurvival.Inventory.ItemKind.Battery: return new Color(1f, 0.9f, 0.2f);
                case ZombieSurvival.Inventory.ItemKind.Metal: return new Color(0.75f, 0.75f, 0.8f);
                case ZombieSurvival.Inventory.ItemKind.Food: return new Color(1f, 0.55f, 0.15f);
                case ZombieSurvival.Inventory.ItemKind.Keycard: return new Color(0.9f, 0.3f, 1f);
                default: return new Color(0.6f, 1f, 0.4f);
            }
        }

        int markerIdx;
        void Marker(Vector3 world, Vector3 center, Color col, float size, float ppm, float yaw, float half, string letter = "")
        {
            Vector3 rel = world - center;
            float rad = yaw * Mathf.Deg2Rad;
            Vector3 fwd = new Vector3(Mathf.Sin(rad), 0, Mathf.Cos(rad));
            Vector3 right = new Vector3(fwd.z, 0, -fwd.x);
            float x = Vector3.Dot(rel, right) * ppm, y = Vector3.Dot(rel, fwd) * ppm;
            if (Mathf.Abs(x) > half || Mathf.Abs(y) > half) return;
            while (markers.Count <= markerIdx)
            {
                var m = UIKit.Panel(mapRaw, "Marker", Color.white);
                m.GetComponent<Image>().raycastTarget = false;
                markers.Add(m.GetComponent<Image>());
                var lt = UIKit.Label(m, "", 13, TextAnchor.MiddleCenter, Color.black);
                UIKit.Stretch(lt.rectTransform);
                lt.raycastTarget = false;
            }
            var img = markers[markerIdx++];
            img.gameObject.SetActive(true);
            img.color = col;
            var lbl = img.GetComponentInChildren<Text>(true);
            if (lbl != null) { lbl.text = mapFull ? letter : ""; lbl.fontSize = mapFull ? 13 : 10; }
            UIKit.Place(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(size, size));
        }

        void UpdateMinimap(PlayerController local)
        {
            Vector3 p = local.transform.position;
            float yaw = local.transform.eulerAngles.y;
            var refs0 = SurvivalSceneRefs.Instance;
            float H = refs0 != null ? refs0.mapHalf : 80f;
            float ppm0 = mapRaw.sizeDelta.x / (2f * mapOrtho);
            var mri = mapImg.GetComponent<RawImage>();
            if (mri.texture == null && refs0 != null && refs0.mapTexture != null) mri.texture = refs0.mapTexture;
            mri.enabled = mri.texture != null;
            mapImg.sizeDelta = new Vector2(2f * H * ppm0, 2f * H * ppm0);
            mapImg.pivot = new Vector2((p.x + H) / (2f * H), (p.z + H) / (2f * H));
            mapImg.anchoredPosition = Vector2.zero;
            mapImg.localRotation = Quaternion.Euler(0, 0, yaw);

            markerIdx = 0;
            float ppm = ppm0;
            float half = mapRaw.sizeDelta.x * 0.5f - 4f;
            float sz = mapFull ? 20f : 9f;
            foreach (var it in ZombieSurvival.Inventory.ItemPickup.All)
                if (it != null) Marker(it.transform.position, p, KindColor(it.Kind), sz, ppm, yaw, half, KindLetter(it.Kind));
            var refs = SurvivalSceneRefs.Instance;
            if (refs != null)
            {
                if (refs.generatorPoint != null) Marker(refs.generatorPoint.position, p, new Color(0.2f, 0.9f, 1f), sz + 4f, ppm, yaw, half, "G");
                if (refs.evacPoint != null) Marker(refs.evacPoint.position, p, new Color(0.3f, 1f, 0.3f), sz + 4f, ppm, yaw, half, "H");
            }
            foreach (var ph in PlayerHealth.All)
                if (ph != null && ph.transform != local.transform) Marker(ph.transform.position, p, new Color(0.35f, 0.6f, 1f), sz + 2f, ppm, yaw, half, "P");
            for (int i = markerIdx; i < markers.Count; i++) markers[i].gameObject.SetActive(false);
            // Joy nomlari (faqat katta xaritada)
            int li = 0;
            if (mapFull)
            {
                var names = new List<KeyValuePair<string, Vector3>>
                {
                    new KeyValuePair<string, Vector3>("BASE", new Vector3(0, 0, 12)),
                    new KeyValuePair<string, Vector3>("GRAVEYARD", new Vector3(-50, 0, -52)),
                };
                if (refs != null && refs.evacPoint != null) names.Add(new KeyValuePair<string, Vector3>("HELIPAD", refs.evacPoint.position + Vector3.forward * 6f));
                if (refs != null && refs.generatorPoint != null) names.Add(new KeyValuePair<string, Vector3>("GENERATOR", refs.generatorPoint.position + Vector3.forward * 5f));
                float rad = yaw * Mathf.Deg2Rad;
                Vector3 fwdv = new Vector3(Mathf.Sin(rad), 0, Mathf.Cos(rad));
                Vector3 rightv = new Vector3(fwdv.z, 0, -fwdv.x);
                foreach (var kv in names)
                {
                    Vector3 rel = kv.Value - p;
                    float lx = Vector3.Dot(rel, rightv) * ppm, ly = Vector3.Dot(rel, fwdv) * ppm;
                    if (Mathf.Abs(lx) > half - 40f || Mathf.Abs(ly) > half - 10f) continue;
                    while (mapLabels.Count <= li)
                    {
                        var t = UIKit.Label(mapRaw, "", 15, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.85f));
                        t.raycastTarget = false;
                        mapLabels.Add(t);
                    }
                    var lab = mapLabels[li++];
                    lab.gameObject.SetActive(true);
                    lab.text = kv.Key;
                    lab.rectTransform.SetPlace(new Vector2(0.5f, 0.5f), new Vector2(lx, ly), new Vector2(140, 22));
                }
            }
            for (int i = li; i < mapLabels.Count; i++) mapLabels[i].gameObject.SetActive(false);
        }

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
                    ApplyCursor();
                }
                return;
            }

            resultDelay += Time.deltaTime;
            if (resultDelay < 1.5f || resultShown) return;

            resultShown = true;
            paused = false;
            pausePanel.SetActive(false);
            resultPanel.SetActive(true);
            InputBlocked = true;
            ApplyCursor();

            bool win = gm.State.Value == GameState.Victory;
            if (resultBg != null) resultBg.SetImages(win ? Backgrounds.Win : Backgrounds.Lose);
            resultTitle.text = win ? "<color=#6fdc6f>VICTORY</color>" : "<color=#ff5555>DEFEAT</color>";

            var sb = new StringBuilder();
            sb.AppendLine(win ? "The team escaped the city together." : "The city claimed another team.");
            sb.AppendLine();
            foreach (var p in PlayerHealth.All)
            {
                var pc = p.GetComponent<PlayerController>();
                var st = p.GetComponent<PlayerStats>();
                string hex = ColorUtility.ToHtmlStringRGB(GameSettings.HeroColor(pc.ColorIndex.Value));
                sb.AppendLine($"<color=#{hex}>{GameSettings.HeroName(pc.ColorIndex.Value)}</color>: {st.Kills.Value} kills, {st.Revives.Value} revives, {st.Items.Value} items");
            }
            var wm = WaveManager.Instance;
            if (wm != null) sb.AppendLine($"\nWave reached: {wm.Wave.Value}/{WaveManager.TotalWaves}");
            if (ScoreManager.Instance != null) sb.AppendLine($"Team score: {ScoreManager.Instance.TeamScore.Value}");
            resultStats.text = sb.ToString();

            bool host = NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
            restartButton.gameObject.SetActive(host);
            restartHint.gameObject.SetActive(!host);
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
