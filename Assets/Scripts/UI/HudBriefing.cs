using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZombieSurvival.Core;
using ZombieSurvival.Player;

namespace ZombieSurvival.UI
{
    /// <summary>O'yin boshidagi topshiriq ekrani: nima qilish, qayerdan topish va keyin nima bo'lishi, xaritada raqamlar bilan.</summary>
    public partial class HudUI
    {
        /// <summary>Bosh menyudan yangi o'yin boshlanganda qayta ko'rsatiladi, "Yana o'ynash"da ko'rsatilmaydi.</summary>
        public static bool BriefingSeen;

        static readonly Color YardColor = new Color(1f, 0.76f, 0.2f), StreetColor = new Color(0.75f, 0.82f, 0.9f), BaseColor = new Color(0.25f, 0.65f, 1f),
            GraveColor = new Color(0.72f, 0.4f, 0.95f), WaveColor = new Color(0.95f, 0.35f, 0.3f), EvacColor = new Color(0.35f, 0.82f, 0.42f);

        // Har bosqich: xaritadagi rang, ikonka, nima qilinadi, qayerda va keyin nima bo'ladi
        static readonly (Color color, string icon, string title, string text)[] Steps =
        {
            (YardColor, "MapIcons/battery", "Find 3 batteries", "Search the house yards in the north-west and south-east."),
            (StreetColor, "MapIcons/metal", "Collect 4 metal scraps", "They lie along the four main streets."),
            (BaseColor, "MapIcons/generator", "Repair the generator", "Bring the parts to the Safe Zone, where you start. The power comes back on."),
            (GraveColor, "MapIcons/keycard", "Get the keycard", "It is hidden in the Old Cemetery, in the south-west. It unlocks the evacuation."),
            (WaveColor, "MapIcons/ammo", "Survive 5 zombie waves", "Zombies attack while you search. Find supplies in the Safe Zone and streets."),
            (EvacColor, "MapIcons/helipad", "Escape by helicopter", "When all of this is done, the helipad in the north-east opens. Reach it to win."),
        };

        GameObject briefingPanel;
        MenuButton briefingButton;
        Text briefingButtonText;
        RawImage briefingMap;
        bool briefing;

        static bool AutoTest { get { var m = System.Environment.GetEnvironmentVariable("ZS_SMOKE"); return !string.IsNullOrEmpty(m) && m != "ui"; } }

        void BuildBriefing(Transform root)
        {
            var p = UIKit.Panel(root, "Briefing", new Color(0.012f, 0.018f, 0.022f, 0.95f));
            UIKit.Stretch(p);
            briefingPanel = p.gameObject;

            var box = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(p, false);
            UIKit.Place(box, CC, Vector2.zero, new Vector2(1760, 1000));

            UIKit.Label(box, "How to survive", "How to survive", 84, TextAnchor.UpperLeft, UIKit.TextColor, UIKit.Bold).rectTransform.SetPlace(TL, new Vector2(0, -14), new Vector2(900, 100));
            string minutes = Mathf.RoundToInt(GameManager.MissionSeconds / 60f).ToString();
            string intro = "Escape the city with your team. You have " + minutes + " minutes.";
            UIKit.Label(box, intro, intro, 32, TextAnchor.UpperLeft, UIKit.Muted).rectTransform.SetPlace(TL, new Vector2(2, -116), new Vector2(900, 44));

            for (int i = 0; i < Steps.Length; i++)
            {
                var s = Steps[i];
                float y = -188f - i * 112f;
                Number(box, i + 1, s.color, TL, new Vector2(0, y - 4f), 50f);
                Ico(box, s.icon, Color.white, TL, new Vector2(68, y - 2f), new Vector2(54, 54));
                UIKit.Label(box, s.title, s.title, 34, TextAnchor.UpperLeft, UIKit.TextColor, UIKit.Semi).rectTransform.SetPlace(TL, new Vector2(142, y + 4f), new Vector2(740, 42));
                var d = UIKit.Label(box, s.text, s.text, 27, TextAnchor.UpperLeft, UIKit.Muted);
                d.rectTransform.SetPlace(TL, new Vector2(142, y - 35f), new Vector2(720, 70));
            }

            BuildBriefingMap(box);

            briefingButton = UIKit.MakeButton(box, "Start mission", "Start mission", CloseBriefing, 38, true);
            UIKit.Place(briefingButton.GetComponent<RectTransform>(), BL, new Vector2(0, 10), new Vector2(420, 84));
            briefingButtonText = briefingButton.label;
            float x = 460f;
            foreach (var (key, what) in new[] { ("M", "Map"), ("Esc", "Pause and this guide") })
            {
                x += UIKit.KeyCap(box, key, BL, new Vector2(x, 34), 36f) + 12f;
                var l = UIKit.Label(box, what, what, 27, TextAnchor.MiddleLeft, UIKit.Muted);
                l.rectTransform.SetPlace(BL, new Vector2(x, 34), new Vector2(300, 36));
                x += l.preferredWidth + 40f;
            }
            briefingPanel.SetActive(false);
        }

        static void Number(Transform p, int n, Color c, Vector2 anchor, Vector2 pos, float size)
        {
            var bg = UIKit.Img(p, "Number", UIKit.Rounded, c);
            UIKit.Place(bg.rectTransform, anchor, pos, new Vector2(size, size));
            bg.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            var t = UIKit.Label(bg.transform, n.ToString(), Mathf.RoundToInt(size * 0.72f), TextAnchor.MiddleCenter, new Color(0.05f, 0.06f, 0.07f));
            t.font = UIKit.Bold;
            UIKit.Stretch(t.rectTransform);
        }

        void BuildBriefingMap(RectTransform box)
        {
            const float size = 800f;
            var frame = UIKit.Card(box, "MapFrame", new Color(0.02f, 0.03f, 0.03f, 1f));
            UIKit.Place(frame, Vector2.one, new Vector2(0, -30), new Vector2(size + 12f, size + 12f));
            var go = new GameObject("Map", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(frame, false);
            briefingMap = go.GetComponent<RawImage>();
            briefingMap.color = new Color(0.82f, 0.86f, 0.9f);
            UIKit.Place(briefingMap.rectTransform, CC, Vector2.zero, new Vector2(size, size));

            // Hududlar dunyo koordinatasida: markaz va o'lcham (metr)
            float k = size / (2f * 74f);
            void Zone(Color c, float x, float z, float w, float h)
            {
                var fill = UIKit.Img(go.transform, "Zone", null, new Color(c.r, c.g, c.b, 0.3f));
                UIKit.Place(fill.rectTransform, CC, new Vector2(x, z) * k, new Vector2(w, h) * k);
                var o = UIKit.Img(fill.transform, "Edge", UIKit.Outline, c); UIKit.Stretch(o.rectTransform);
            }
            void Pin(int n, float x, float z, string name)
            {
                Number(go.transform, n, Steps[n - 1].color, CC, new Vector2(x, z) * k, 46f);
                if (name == null) return;
                var t = UIKit.Label(go.transform, name, name, 26, TextAnchor.UpperCenter, Color.white, UIKit.Semi);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.rectTransform.SetPlace(CC, new Vector2(x * k, z * k - 42f), new Vector2(240, 34));
                t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);
            }
            Zone(StreetColor, 0f, 46f, 9f, 46f); Zone(StreetColor, 0f, -46f, 9f, 46f); Zone(StreetColor, 46f, 0f, 46f, 9f); Zone(StreetColor, -46f, 0f, 46f, 9f);
            foreach (var y in SurvivalSceneRefs.Zones.yards) Zone(YardColor, y.center.x, y.center.y, y.width, y.height);
            Zone(BaseColor, 0f, 0f, 36f, 36f);
            Zone(GraveColor, SurvivalSceneRefs.Zones.grave.center.x, SurvivalSceneRefs.Zones.grave.center.y, SurvivalSceneRefs.Zones.grave.width, SurvivalSceneRefs.Zones.grave.height);
            Zone(EvacColor, SurvivalSceneRefs.Zones.evac.center.x, SurvivalSceneRefs.Zones.evac.center.y, SurvivalSceneRefs.Zones.evac.width, SurvivalSceneRefs.Zones.evac.height);
            foreach (var y in SurvivalSceneRefs.Zones.yards) Pin(1, y.center.x, y.center.y, "House yards");
            Pin(2, 0f, 46f, null); Pin(2, 0f, -46f, null); Pin(2, 46f, 0f, null); Pin(2, -46f, 0f, "Streets");
            Pin(3, 0f, 4f, "Safe Zone");
            Pin(4, SurvivalSceneRefs.Zones.grave.center.x, SurvivalSceneRefs.Zones.grave.center.y, "Old Cemetery");
            Pin(6, SurvivalSceneRefs.Zones.evac.center.x, SurvivalSceneRefs.Zones.evac.center.y, "Helipad");
        }

        void OpenBriefing()
        {
            if (paused) SetPaused(false);
            if (mapFull) SetMapFull(false);
            briefing = true;
            var refs = SurvivalSceneRefs.Instance;
            if (refs != null) briefingMap.texture = refs.mapTexture;
            briefingButtonText.text = BriefingSeen ? "Back to the game" : "Start mission";
            briefingPanel.SetActive(true);
            hud.gameObject.SetActive(false);
            minimapPanel.SetActive(false);
            InputBlocked = true;
            ApplyCursor();
            UIKit.Focus(briefingButton);
        }

        void CloseBriefing()
        {
            if (!briefing) return;
            briefing = false;
            BriefingSeen = true;
            briefingPanel.SetActive(false);
            hud.gameObject.SetActive(true);
            minimapPanel.SetActive(true);
            InputBlocked = paused || resultShown;
            ApplyCursor();
            UIKit.Focus(null);
            MarkBriefed();
        }

        static void MarkBriefed()
        {
            var me = PlayerController.Local;
            if (me != null && !me.Briefed.Value) me.Briefed.Value = true; // hamma o'qib bo'lgach to'lqin taymeri yuradi
        }

        bool briefingChecked;

        /// <summary>O'yinchi paydo bo'lgan birinchi kadrda bir marta: topshiriqni ochish yoki o'tkazib yuborish.</summary>
        void StartBriefing()
        {
            if (briefingChecked) return;
            briefingChecked = true;
            if (BriefingSeen || AutoTest) MarkBriefed(); else OpenBriefing();
        }

        public void DebugBriefing(bool open) { if (open) OpenBriefing(); else CloseBriefing(); }
    }
}
