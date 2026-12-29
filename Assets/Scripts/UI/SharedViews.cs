using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Core;
using ZombieSurvival.Player;

namespace ZombieSurvival.UI
{
    /// <summary>Bosh menyu va pauzada bir xil ko'rinadigan bo'limlar: sozlamalar, boshqaruv, natijalar jadvali.</summary>
    public static class SharedViews
    {
        static readonly Vector2 TL = new Vector2(0f, 1f);

        public static void Heading(Transform panel, string uz, string en)
        {
            UIKit.Label(panel, uz, en, 46, TextAnchor.UpperLeft, UIKit.TextColor, UIKit.Bold).rectTransform.SetPlace(TL, new Vector2(44, -30), new Vector2(800, 60));
            UIKit.Place(UIKit.Img(panel, "Rule", null, UIKit.Accent).rectTransform, TL, new Vector2(44, -92), new Vector2(64, 4));
        }

        /// <summary>Sozlamalar. Qaytadi: birinchi tanlanadigan element.</summary>
        public static float SettingsHeight => Audio.MenuMusic.HasSong ? 480f : 402f;

        public static Selectable Settings(RectTransform panel)
        {
            Heading(panel, "Sozlamalar", "Settings");
            float y = -140f;
            Slider Row(string uz, string en, float min, float max, float val, System.Func<float, string> show, System.Action<float> set)
            {
                UIKit.Label(panel, uz, en, 30, TextAnchor.MiddleLeft, UIKit.TextColor).rectTransform.SetPlace(TL, new Vector2(44, y), new Vector2(320, 48));
                var v = UIKit.Label(panel, show(val), 30, TextAnchor.MiddleRight, UIKit.Accent); v.font = UIKit.Semi;
                v.rectTransform.SetPlace(TL, new Vector2(770, y), new Vector2(86, 48));
                var s = UIKit.MakeSlider(panel, min, max, val, x => { set(x); v.text = show(x); });
                UIKit.Place(s.GetComponent<RectTransform>(), TL, new Vector2(370, y), new Vector2(390, 48));
                y -= 78f;
                return s;
            }
            var first = Row("Sichqoncha sezgirligi", "Mouse sensitivity", 0.02f, 0.3f, GameSettings.Sensitivity,
                x => (1f + 9f * Mathf.InverseLerp(0.02f, 0.3f, x)).ToString("0.0"), x => GameSettings.Sensitivity = x);
            Row("Ovoz balandligi", "Volume", 0f, 1f, GameSettings.MasterVolume, x => Mathf.RoundToInt(x * 100f) + "%", x => GameSettings.MasterVolume = x);

            if (Audio.MenuMusic.HasSong) Row("Menyu musiqasi", "Menu music", 0f, 1f, GameSettings.MusicVolume, x => Mathf.RoundToInt(x * 100f) + "%", x => GameSettings.MusicVolume = x);
            UIKit.Label(panel, "Ekran", "Display", 30, TextAnchor.MiddleLeft, UIKit.TextColor).rectTransform.SetPlace(TL, new Vector2(44, y), new Vector2(320, 48));
            bool full = Screen.fullScreen; // Screen.fullScreen keyingi kadrda yangilanadi, shuning uchun o'zimiz eslab turamiz
            UIKit.MakeChoice(panel, TL, new Vector2(370, y), new Vector2(490, 52), new[] { ("To'liq ekran", "Full screen"), ("Oyna", "Window") }, () => full ? 0 : 1, i =>
            {
                if (full == (i == 0)) return;
                full = i == 0;
                if (Platform.Web) { Screen.fullScreen = full; return; } // oyna o'lchamini sahifa belgilaydi
                if (full) { var d = Screen.currentResolution; Screen.SetResolution(d.width, d.height, FullScreenMode.FullScreenWindow); }
                else Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
            });
            return first;
        }

        static readonly (string[] keys, string uz, string en)[] ControlRows =
        {
            (new[] { "W", "A", "S", "D" }, "Yurish", "Move"),
            (new[] { "Shift" }, "Yugurish", "Sprint"),
            (new[] { "Space" }, "Sakrash", "Jump"),
            (new[] { "LMB" }, "Hujum (chap tugma)", "Attack (left button)"),
            (new[] { "1", "2" }, "Miltiq / Lom", "Rifle / Crowbar"),
            (new[] { "R" }, "Qayta o'qlash", "Reload"),
            (new[] { "E" }, "Olish, tuzatish, tiriltirish", "Pick up, repair, revive"),
            (new[] { "H" }, "Aptechka ishlatish", "Use a medkit"),
            (new[] { "F" }, "Fonar", "Flashlight"),
            (new[] { "M" }, "Xarita", "Map"),
            (new[] { "Tab" }, "Jamoa natijalari", "Team scores"),
            (new[] { "Esc" }, "Pauza", "Pause"),
        };

        /// <summary>Tugmalar ro'yxati, klaviatura tugmasi rasmlari bilan.</summary>
        public static void Controls(Transform parent, Vector2 topLeft, float rowH = 47f)
        {
            float y = topLeft.y;
            foreach (var r in ControlRows)
            {
                float x = topLeft.x;
                foreach (var k in r.keys) x += UIKit.KeyCap(parent, k, TL, new Vector2(x, y), 36f) + 5f;
                UIKit.Label(parent, r.uz, r.en, 26, TextAnchor.MiddleLeft, UIKit.TextColor).rectTransform.SetPlace(TL, new Vector2(topLeft.x + 180f, y), new Vector2(330, 36));
                y -= rowH;
            }
        }

        /// <summary>Shu kompyuterning lokal tarmoqdagi manzili (do'stlar shu manzilni yozadi).</summary>
        public static string LocalIPv4()
        {
            if (Platform.Web) return ""; // brauzerda tarmoq manzili yo'q
            try
            {
                using (var socket = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Dgram, 0))
                {
                    socket.Connect("8.8.8.8", 65530); // paket yuborilmaydi, faqat chiqish interfeysi aniqlanadi
                    if (socket.LocalEndPoint is System.Net.IPEndPoint ep) return ep.Address.ToString();
                }
            }
            catch { /* tarmoq yo'q bo'lsa pastdagi usulga o'tamiz */ }
            try
            {
                foreach (var ip in System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName()).AddressList)
                    if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) return ip.ToString();
            }
            catch { /* nom topilmadi */ }
            return "127.0.0.1";
        }
    }

    /// <summary>Jamoa jadvali: qahramon, holat va ko'rsatkichlar ustunlar bo'yicha tekis turadi.</summary>
    public class StatTable
    {
        const float RowH = 58f;
        static readonly (string uz, string en, float x, float w)[] Cols =
        {
            ("Qahramon", "Hero", 24f, 230f), ("Holat", "Status", 262f, 170f), ("O'ldirdi", "Kills", 440f, 100f),
            ("Tiriltirdi", "Revives", 548f, 110f), ("Topdi", "Items", 666f, 90f), ("Tuzatdi", "Repairs", 760f, 100f),
        };
        public const float Width = 880f;

        class Row { public GameObject go; public Image swatch; public Text[] cells; }
        readonly List<Row> rows = new List<Row>();

        public StatTable(Transform parent, Vector2 anchor, Vector2 pos)
        {
            var root = UIKit.Card(parent, "StatTable", new Color(0f, 0f, 0f, 0.35f));
            UIKit.Place(root, anchor, pos, new Vector2(Width, 52f + RowH * 3f));
            for (int c = 0; c < Cols.Length; c++)
                UIKit.Label(root, Cols[c].uz, Cols[c].en, 22, c < 2 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, UIKit.Muted)
                    .rectTransform.SetPlace(new Vector2(0, 1), new Vector2(Cols[c].x, -8f), new Vector2(Cols[c].w, 36f));
            for (int i = 0; i < 3; i++)
            {
                var r = new Row { cells = new Text[Cols.Length] };
                var bg = UIKit.Img(root, "Row", null, new Color(1f, 1f, 1f, i % 2 == 0 ? 0.05f : 0.02f));
                UIKit.Place(bg.rectTransform, new Vector2(0, 1), new Vector2(0, -48f - i * RowH), new Vector2(Width, RowH - 4f));
                r.go = bg.gameObject;
                r.swatch = UIKit.Img(bg.transform, "Hero", UIKit.Icon("UI/user"), Color.white);
                UIKit.Place(r.swatch.rectTransform, new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(32, 32));
                for (int c = 0; c < Cols.Length; c++)
                {
                    r.cells[c] = UIKit.Label(bg.transform, "", 28, c < 2 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, UIKit.TextColor);
                    float inset = c == 0 ? 44f : 0f;
                    r.cells[c].rectTransform.SetPlace(new Vector2(0, 0.5f), new Vector2(Cols[c].x + inset, 0), new Vector2(Cols[c].w - inset, RowH));
                }
                rows.Add(r);
            }
        }

        public void Refresh()
        {
            int i = 0;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || i >= rows.Count) continue;
                var r = rows[i++];
                r.go.SetActive(true);
                int hero = p.GetComponent<PlayerController>().ColorIndex.Value;
                var st = p.GetComponent<PlayerStats>();
                r.swatch.color = GameSettings.HeroColor(hero);
                r.cells[0].text = GameSettings.HeroName(hero) + (p.IsOwner ? Loc.T(" (siz)", " (you)") : "");
                r.cells[1].text = p.IsDead.Value ? Loc.T("Halok bo'ldi", "Dead") : p.IsDown.Value ? Loc.T("Yiqildi", "Down") : Loc.T("Tirik, ", "Alive, ") + Mathf.CeilToInt(p.Health.Value) + "%";
                r.cells[1].color = p.IsUp ? UIKit.Good : p.IsDead.Value ? new Color(1f, 0.45f, 0.4f) : UIKit.Accent;
                r.cells[2].text = st.Kills.Value.ToString();
                r.cells[3].text = st.Revives.Value.ToString();
                r.cells[4].text = st.Items.Value.ToString();
                r.cells[5].text = st.Repairs.Value.ToString();
            }
            for (; i < rows.Count; i++) rows[i].go.SetActive(false);
        }
    }
}
