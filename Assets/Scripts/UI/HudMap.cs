using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Core;
using ZombieSurvival.Inventory;
using ZombieSurvival.Player;

namespace ZombieSurvival.UI
{
    /// <summary>HUD'ning xarita qismi: burchakdagi kichik xarita va M bilan ochiladigan katta xarita.</summary>
    public partial class HudUI
    {
        const float MiniPx = 256f;     // kichik xarita tomoni
        static readonly Vector2 MiniPos = new Vector2(-44, -44);
        const float MiniOrtho = 30f;   // kichik xaritada markazdan chetgacha metr
        const float FullMapPx = 850f;  // katta xarita tomoni (1920x1080 hisobida)
        float mapOrtho = MiniOrtho;
        RectTransform mapFrame, mapRaw;
        GameObject miniKey, fullClose, minimapPanel;
        bool mapFull;
        readonly List<Image> markers = new List<Image>();
        RectTransform mapImg;
        readonly List<Text> mapLabels = new List<Text>();

        void BuildMinimap()
        {
            var frame = UIKit.Card(canvas.transform, "Minimap", new Color(0.02f, 0.03f, 0.03f, 0.9f));
            mapFrame = frame;
            UIKit.Place(frame, new Vector2(1, 1), MiniPos, new Vector2(MiniPx + 8f, MiniPx + 8f));

            // Niqob (kesuvchi) konteyner: ichida xarita rasmi o'yinchi atrofida aylanadi
            var cont = new GameObject("MapMask", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            cont.transform.SetParent(frame, false);
            cont.GetComponent<Image>().color = new Color(0.08f, 0.1f, 0.09f, 1f);
            mapRaw = cont.GetComponent<RectTransform>();
            UIKit.Place(mapRaw, new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(MiniPx, MiniPx));

            var img = new GameObject("MapImage", typeof(RectTransform), typeof(RawImage));
            img.transform.SetParent(mapRaw, false);
            var tex = SurvivalSceneRefs.Instance != null ? SurvivalSceneRefs.Instance.mapTexture : null;
            var ri = img.GetComponent<RawImage>();
            ri.texture = tex; ri.raycastTarget = false;
            mapImg = img.GetComponent<RectTransform>();
            mapImg.anchorMin = mapImg.anchorMax = new Vector2(0.5f, 0.5f);

            // Kichik xaritada [M] tugmasi, katta xaritada "yopish" yozuvi
            miniKey = new GameObject("MiniKey", typeof(RectTransform));
            miniKey.transform.SetParent(mapRaw, false);
            UIKit.Stretch(miniKey.GetComponent<RectTransform>());
            UIKit.KeyCap(miniKey.transform, "M", new Vector2(1, 0), new Vector2(-6, 6), 30f);
            fullClose = new GameObject("FullClose", typeof(RectTransform));
            fullClose.transform.SetParent(frame, false);
            UIKit.Place(fullClose.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(230, 34));
            UIKit.KeyCap(fullClose.transform, "M", new Vector2(0, 0.5f), new Vector2(20, 0), 30f);
            UIKit.Label(fullClose.transform, "Xaritani yopish", "Close map", 24, TextAnchor.MiddleLeft, UIKit.TextColor)
                .rectTransform.SetPlace(new Vector2(0, 0.5f), new Vector2(60, 0), new Vector2(170, 34));
            fullClose.SetActive(false);

            compass = MapIcon(mapRaw, "Compass", "compass", 34f);
            BuildScaleBar();
            BuildLegend();
            minimapPanel = frame.gameObject;
            minimapPanel.SetActive(true); // doim ko'rinadi; M uni butun ekranga kattalashtiradi
        }

        public void DebugMapFull(bool f) { SetMapFull(f); }

        void SetMapFull(bool full)
        {
            mapFull = full;
            if (full)
            {
                UIKit.Place(mapFrame, new Vector2(0.5f, 0.5f), new Vector2(70f, -40f), new Vector2(FullMapPx + 20f, FullMapPx + 48f));
                UIKit.Place(mapRaw, new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(FullMapPx, FullMapPx));
                var r = SurvivalSceneRefs.Instance;
                mapOrtho = r != null ? r.mapHalf : 74f; // butun shahar sig'adi
                mapFrame.SetAsLastSibling();
            }
            else
            {
                UIKit.Place(mapFrame, new Vector2(1, 1), MiniPos, new Vector2(MiniPx + 8f, MiniPx + 8f));
                UIKit.Place(mapRaw, new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(MiniPx, MiniPx));
                mapOrtho = MiniOrtho;
            }
            miniKey.SetActive(!full);
            fullClose.SetActive(full);
            announceText.enabled = !full;
            SetStatusPos(full);
            legendPanel.SetActive(full);
            scaleBar.gameObject.SetActive(full);
        }

        // ---------------------------------------------------------------- Belgilar (Resources/MapIcons)

        static Sprite MapSprite(string name) => UIKit.Icon("MapIcons/" + name);

        static Image MapIcon(Transform parent, string objName, string icon, float size)
        {
            var img = UIKit.Panel(parent, objName, Color.white).GetComponent<Image>();
            img.sprite = MapSprite(icon);
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            return img;
        }

        static string KindIcon(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.Medkit: return "medkit";
                case ItemKind.Battery: return "battery";
                case ItemKind.Metal: return "metal";
                case ItemKind.Food: return "food";
                case ItemKind.Keycard: return "keycard";
                default: return "ammo";
            }
        }

        GameObject legendPanel;
        Image compass, playerIcon;
        RectTransform scaleBar;

        void BuildLegend()
        {
            var lp = UIKit.Card(mapFrame, "Legend", new Color(0.035f, 0.045f, 0.05f, 0.92f));
            lp.anchorMin = lp.anchorMax = new Vector2(1f, 0.5f); // xaritaning o'ng tomonida: vazifalar ro'yxatini yopmaydi
            lp.pivot = new Vector2(0f, 0.5f);
            lp.anchoredPosition = new Vector2(10f, 0f);
            lp.sizeDelta = new Vector2(260f, 520f);
            UIKit.Label(lp, "Belgilar", "Legend", 28, TextAnchor.UpperLeft, UIKit.TextColor, UIKit.Semi)
                .rectTransform.SetPlace(new Vector2(0, 1), new Vector2(18, -14), new Vector2(200, 32));
            var rows = new[]
            {
                ("Siz", "You", "player"), ("Sherigingiz", "Teammate", "mate"), ("Generator", "Generator", "generator"), ("Vertolyot maydoni", "Helipad", "helipad"),
                ("Aptechka", "Medkit", "medkit"), ("Batareya", "Battery", "battery"), ("Metall", "Metal scrap", "metal"), ("Ovqat", "Food", "food"),
                ("Kalit karta", "Keycard", "keycard"), ("O'q-dori", "Ammo box", "ammo"),
            };
            float y = -58f;
            foreach (var r in rows)
            {
                var ic = MapIcon(lp, "I", r.Item3, 34f);
                UIKit.Place(ic.rectTransform, new Vector2(0, 1), new Vector2(16, y), new Vector2(34, 34));
                UIKit.Label(lp, r.Item1, r.Item2, 25, TextAnchor.MiddleLeft, UIKit.TextColor)
                    .rectTransform.SetPlace(new Vector2(0, 1), new Vector2(62, y), new Vector2(190, 34));
                y -= 45f;
            }
            legendPanel = lp.gameObject;
            legendPanel.SetActive(false);
        }

        /// <summary>Haqiqiy xaritalardagi kabi masshtab chizig'i: 20 metr.</summary>
        void BuildScaleBar()
        {
            const float Metres = 20f;
            var half = SurvivalSceneRefs.Instance != null ? SurvivalSceneRefs.Instance.mapHalf : 74f;
            float w = Metres * FullMapPx / (2f * half);
            scaleBar = UIKit.Panel(mapRaw, "ScaleBar", new Color(0, 0, 0, 0.6f));
            UIKit.Place(scaleBar, Vector2.zero, new Vector2(16, 16), new Vector2(w + 24f, 40f));
            UIKit.Label(scaleBar, "20 m", 20, TextAnchor.UpperCenter, Color.white).rectTransform.SetPlace(new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(w, 22));
            UIKit.Place(UIKit.Panel(scaleBar, "L", Color.white), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(w, 3));
            UIKit.Place(UIKit.Panel(scaleBar, "A", Color.white), Vector2.zero, new Vector2(12, 8), new Vector2(3, 11));
            UIKit.Place(UIKit.Panel(scaleBar, "B", Color.white), new Vector2(1, 0), new Vector2(-12, 8), new Vector2(3, 11));
            scaleBar.gameObject.SetActive(false);
        }

        // Xaritaning hozirgi ko'rinishi: markaz, burilish va masshtab (piksel/metr)
        Vector3 mapCenter; float mapYaw, mapPpm, mapHalfPx;

        Vector2 ToMap(Vector3 world)
        {
            Vector3 rel = Quaternion.Euler(0f, -mapYaw, 0f) * (world - mapCenter);
            return new Vector2(rel.x, rel.z) * mapPpm;
        }

        int markerIdx;
        /// <summary>clamp: xaritadan tashqarida bo'lsa ham chetida ko'rinib, yo'nalishni bildiradi (vazifa joylari).</summary>
        void Marker(Vector3 world, string icon, float size, bool clamp = false, bool pin = false)
        {
            Vector2 m = ToMap(world);
            float lim = mapHalfPx - size * 0.5f;
            if (clamp) m = new Vector2(Mathf.Clamp(m.x, -lim, lim), Mathf.Clamp(m.y, -lim, lim - (pin ? size * 0.5f : 0f)));
            else if (Mathf.Abs(m.x) > lim || Mathf.Abs(m.y) > lim) return;
            while (markers.Count <= markerIdx) markers.Add(MapIcon(mapRaw, "Marker", icon, size));
            var img = markers[markerIdx++];
            img.gameObject.SetActive(true);
            img.sprite = MapSprite(icon);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, pin ? 0f : 0.5f); // pin uchi aniq nuqtani ko'rsatadi
            rt.anchoredPosition = m;
            rt.sizeDelta = new Vector2(size, size);
        }

        // Joy nomlari: matn, joyi, burchagi, o'lchami
        static readonly (string uz, string en, Vector3 pos, float angle, int size, bool street)[] PlaceNames =
        {
            ("BOSHPANA", "SAFE ZONE", new Vector3(11.5f, 0, 15.5f), 0f, 24, false),
            ("ESKI QABRISTON", "OLD CEMETERY", new Vector3(-50f, 0, -34f), 0f, 26, false),
            ("VERTOLYOT MAYDONI", "HELIPAD", new Vector3(50f, 0, 39f), 0f, 26, false),
            ("Shimoliy ko'cha", "North Street", new Vector3(2.4f, 0, 44f), 90f, 22, true),
            ("Janubiy ko'cha", "South Street", new Vector3(2.4f, 0, -48f), 90f, 22, true),
            ("G'arbiy ko'cha", "West Avenue", new Vector3(-50f, 0, 2.4f), 0f, 22, true),
            ("Sharqiy ko'cha", "East Avenue", new Vector3(36f, 0, 2.4f), 0f, 22, true),
        };

        void UpdateMinimap(PlayerController local)
        {
            var refs = SurvivalSceneRefs.Instance;
            float H = refs != null ? refs.mapHalf : 74f;
            float heading = local.transform.eulerAngles.y;
            // Katta xarita haqiqiy xaritadek qotib turadi (shimol tepada); kichigi o'yinchi bilan aylanadi
            mapCenter = mapFull ? Vector3.zero : local.transform.position;
            mapYaw = mapFull ? 0f : heading;
            mapPpm = mapRaw.sizeDelta.x / (2f * mapOrtho);
            mapHalfPx = Mathf.Min(mapRaw.sizeDelta.x, mapRaw.sizeDelta.y) * 0.5f;

            var mri = mapImg.GetComponent<RawImage>();
            if (mri.texture == null && refs != null && refs.mapTexture != null) mri.texture = refs.mapTexture;
            mri.enabled = mri.texture != null;
            mapImg.sizeDelta = Vector2.one * (2f * H * mapPpm);
            mapImg.pivot = new Vector2((mapCenter.x + H) / (2f * H), (mapCenter.z + H) / (2f * H));
            mapImg.anchoredPosition = Vector2.zero;
            mapImg.localRotation = Quaternion.Euler(0, 0, mapYaw);

            markerIdx = 0;
            float sz = mapFull ? 30f : 20f;
            foreach (var it in ItemPickup.All)
                if (it != null) Marker(it.transform.position, KindIcon(it.Kind), sz);
            if (refs != null)
            {
                if (refs.generatorPoint != null) Marker(refs.generatorPoint.position, "generator", mapFull ? 52f : 32f, true, true);
                if (refs.evacPoint != null) Marker(refs.evacPoint.position, "helipad", mapFull ? 52f : 32f, true, true);
            }
            foreach (var ph in PlayerHealth.All)
                if (ph != null && ph.transform != local.transform) Marker(ph.transform.position, "mate", mapFull ? 32f : 22f, true);
            for (int i = markerIdx; i < markers.Count; i++) markers[i].gameObject.SetActive(false);

            // O'yinchi strelkasi: qarayotgan tomoni
            if (playerIcon == null) playerIcon = MapIcon(mapRaw, "You", "player", 26f);
            playerIcon.rectTransform.anchoredPosition = ToMap(local.transform.position);
            playerIcon.rectTransform.sizeDelta = Vector2.one * (mapFull ? 38f : 26f);
            playerIcon.rectTransform.localRotation = Quaternion.Euler(0, 0, mapYaw - heading);
            playerIcon.transform.SetAsLastSibling();

            // Kompas: N doim shimolni ko'rsatadi
            float edge = mapFull ? 34f : 22f;
            compass.rectTransform.anchorMin = compass.rectTransform.anchorMax = new Vector2(0f, 1f);
            compass.rectTransform.anchoredPosition = new Vector2(edge, -edge);
            compass.rectTransform.sizeDelta = Vector2.one * (mapFull ? 52f : 32f);
            compass.rectTransform.localRotation = Quaternion.Euler(0, 0, mapYaw);
            compass.transform.SetAsLastSibling();

            while (mapLabels.Count < PlaceNames.Length)
            {
                var n = PlaceNames[mapLabels.Count];
                var t = UIKit.Label(mapRaw, n.uz, n.en, n.size, TextAnchor.MiddleCenter, Color.white, n.street ? UIKit.Font : UIKit.Bold);
                t.raycastTarget = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.85f); o.effectDistance = new Vector2(1.5f, -1.5f);
                t.transform.SetSiblingIndex(mapImg.GetSiblingIndex() + 1); // nomlar belgilar ostida
                mapLabels.Add(t);
            }
            for (int i = 0; i < mapLabels.Count; i++)
            {
                mapLabels[i].gameObject.SetActive(mapFull);
                if (!mapFull) continue;
                mapLabels[i].rectTransform.SetPlace(new Vector2(0.5f, 0.5f), ToMap(PlaceNames[i].pos), new Vector2(200, 26));
                mapLabels[i].rectTransform.localRotation = Quaternion.Euler(0, 0, PlaceNames[i].angle);
            }
        }
    }
}
