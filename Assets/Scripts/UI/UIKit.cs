using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Interfeysni koddan yig'ish uchun yordamchi funksiyalar (uGUI). Hamma elementlar
    /// "markaz nuqtasi + o'lcham" bilan joylashtiriladi: Place(rt, anchor, pos, size).
    /// </summary>
    public static class UIKit
    {
        // Ranglar: bitta urg'u rangi (kahrabo), qizil faqat xavf uchun, yashil faqat "bajarildi" uchun
        public static readonly Color Accent = new Color(0.95f, 0.58f, 0.18f);
        public static readonly Color Danger = new Color(0.86f, 0.22f, 0.18f);
        public static readonly Color Good = new Color(0.47f, 0.78f, 0.38f);
        public static readonly Color PanelColor = new Color(0.035f, 0.045f, 0.05f, 0.82f);
        public static readonly Color SolidPanel = new Color(0.035f, 0.045f, 0.05f, 0.94f); // ko'p matnli bo'limlar uchun
        public static readonly Color TextColor = new Color(0.93f, 0.92f, 0.89f);
        public static readonly Color Muted = new Color(0.68f, 0.71f, 0.71f);
        static readonly Color Ink = new Color(0.06f, 0.05f, 0.04f);

        // Shrift: Barlow Condensed (OFL), Resources/Fonts
        static Font regular, semi, bold;
        static Font LoadFont(ref Font f, string n)
        {
            if (f == null) f = Resources.Load<Font>("Fonts/BarlowCondensed-" + n);
            if (f == null) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return f;
        }
        public static Font Font => LoadFont(ref regular, "Medium");
        public static Font Semi => LoadFont(ref semi, "SemiBold");
        public static Font Bold => LoadFont(ref bold, "Bold");

        // ------------------------------------------------ Kichik spraytlar (koddan, bir marta yasaladi)

        static readonly System.Collections.Generic.Dictionary<string, Sprite> sprites = new System.Collections.Generic.Dictionary<string, Sprite>();

        static Sprite Gen(string key, int w, int h, float border, System.Func<float, float, float> alpha)
        {
            if (sprites.TryGetValue(key, out var s) && s != null) return s;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = key };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f)) * 255f));
            t.SetPixels32(px); t.Apply();
            s = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * border);
            return sprites[key] = s;
        }

        static float RoundBox(float x, float y, float size, float r)
        {
            float qx = Mathf.Abs(x - size / 2f) - (size / 2f - r), qy = Mathf.Abs(y - size / 2f) - (size / 2f - r);
            return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }
        public static Sprite Rounded => Gen("round", 24, 24, 10f, (x, y) => 0.5f - RoundBox(x, y, 24f, 6f));
        public static Sprite Outline => Gen("outline", 24, 24, 10f, (x, y) => Mathf.Min(0.5f - RoundBox(x, y, 24f, 6f), RoundBox(x, y, 24f, 6f) + 2.5f));
        /// <summary>Chapdan o'ngga so'nadigan soya.</summary>
        public static Sprite FadeRight => Gen("fade", 128, 4, 0f, (x, y) => { float k = 1f - x / 128f; return k * k * (3f - 2f * k); });
        public static Sprite Soft => Gen("soft", 128, 128, 0f, (x, y) => { float d = Mathf.Clamp01(1f - new Vector2(x - 64f, y - 64f).magnitude / 64f); return d * d * (3f - 2f * d); });
        public static Sprite Vignette => Gen("vignette", 256, 144, 0f, (x, y) => Mathf.Pow(Mathf.Clamp01(new Vector2((x - 128f) / 128f, (y - 72f) / 72f).magnitude / 1.4f), 3.4f));

        /// <summary>Resources ichidagi belgi: "MapIcons/battery" yoki "UI/skull".</summary>
        public static Sprite Icon(string path)
        {
            if (sprites.TryGetValue(path, out var s) && s != null) return s;
            var t = Resources.Load<Texture2D>(path);
            if (t == null) { Debug.LogWarning("[UIKit] Belgi topilmadi: " + path); return null; }
            return sprites[path] = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
        }

        public static Canvas CreateCanvas(string name, int sortingOrder = 0)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // 1920x1080 maydon har qanday ekranga to'liq sig'adi
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
            module.deselectOnBackgroundClick = false; // bo'sh joy bosilsa ham tanlov yo'qolmaydi
        }

        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static RectTransform Panel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return go.GetComponent<RectTransform>();
        }

        public static Text Label(Transform parent, string text, int size, TextAnchor align, Color color)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Ikki tilli yozuv: til almashganda o'zi yangilanadi.</summary>
        public static Text Label(Transform parent, string uz, string en, int size, TextAnchor align, Color color, Font f = null)
        {
            var t = Label(parent, "", size, align, color);
            if (f != null) t.font = f;
            t.gameObject.AddComponent<LocText>().Set(uz, en);
            return t;
        }

        public static Image Img(Transform parent, string name, Sprite sprite, Color color)
        {
            var img = Panel(parent, name, color).GetComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            if (sprite != null && sprite.border.x > 0f) img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>Yumaloq burchakli panel.</summary>
        public static RectTransform Card(Transform parent, string name, Color color)
        {
            var img = Img(parent, name, Rounded, color);
            img.raycastTarget = true;
            return img.rectTransform;
        }

        /// <summary>Klaviatura tugmasi rasmi: [E], [Shift] ... Eni matnga qarab; qaytadi: egallagan eni.</summary>
        public static float KeyCap(Transform parent, string key, Vector2 anchor, Vector2 pos, float h = 34f)
        {
            float w = Mathf.Max(h, 18f + key.Length * h * 0.36f);
            var bg = Img(parent, "Key_" + key, Rounded, new Color(0.9f, 0.89f, 0.85f, 0.95f));
            Place(bg.rectTransform, anchor, pos, new Vector2(w, h));
            var t = Label(bg.transform, key, Mathf.RoundToInt(h * (h < 32f ? 0.8f : 0.64f)), TextAnchor.MiddleCenter, Ink);
            t.font = Bold; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            Stretch(t.rectTransform);
            return w;
        }

        public static void Focus(Selectable s)
        {
            if (EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(null);
            if (s != null) s.Select();
        }

        /// <summary>Ro'yxat tugmasi (menyu ustuni): shaffof, tanlanganda yonadi.</summary>
        public static MenuButton MakeButton(Transform parent, string uz, string en, UnityEngine.Events.UnityAction onClick, int fontSize = 34, bool primary = false)
        {
            var img = Img(parent, "Button_" + en, primary ? Rounded : FadeRight, Color.white);
            img.raycastTarget = true;
            var btn = img.gameObject.AddComponent<MenuButton>();
            btn.targetGraphic = img;
            btn.fill = img;
            btn.label = Label(img.transform, uz, en, fontSize, primary ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft, TextColor, primary ? Bold : Semi);
            btn.label.horizontalOverflow = HorizontalWrapMode.Overflow;
            Stretch(btn.label.rectTransform);
            if (primary)
            {
                btn.fillOff = Accent; btn.fillOn = new Color(1f, 0.72f, 0.36f); btn.textOff = btn.textOn = Ink;
            }
            else
            {
                btn.label.rectTransform.offsetMin = new Vector2(24f, 0f);
                btn.fillOff = new Color(1f, 1f, 1f, 0.001f); btn.fillOn = new Color(Accent.r, Accent.g, Accent.b, 0.42f);
                btn.textOff = TextColor; btn.textOn = Color.white; btn.slide = 14f;
                btn.bar = Img(img.transform, "Bar", null, Accent);
                btn.bar.rectTransform.anchorMin = Vector2.zero; btn.bar.rectTransform.anchorMax = new Vector2(0f, 1f);
                btn.bar.rectTransform.pivot = new Vector2(0f, 0.5f);
                btn.bar.rectTransform.sizeDelta = new Vector2(5f, 0f); btn.bar.rectTransform.anchoredPosition = Vector2.zero;
            }
            btn.Init();
            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        /// <summary>Ikkinchi darajali tugma: kulrang quti.</summary>
        public static MenuButton MakeSecondary(Transform parent, string uz, string en, UnityEngine.Events.UnityAction onClick, int fontSize = 28)
        {
            var b = MakeButton(parent, uz, en, onClick, fontSize, true);
            b.fillOff = new Color(0.2f, 0.225f, 0.235f, 0.95f); b.fillOn = new Color(0.36f, 0.39f, 0.4f, 1f);
            b.textOff = TextColor; b.textOn = Color.white;
            b.Init();
            return b;
        }

        /// <summary>Ikki holatli tanlov (masalan til). Tanlangani kahrabo rangda.</summary>
        public static MenuButton[] MakeChoice(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, (string uz, string en)[] opts, System.Func<int> get, System.Action<int> set)
        {
            var bs = new MenuButton[opts.Length];
            float w = size.x / opts.Length;
            void Paint()
            {
                for (int i = 0; i < bs.Length; i++)
                {
                    bool on = get() == i;
                    bs[i].fillOff = on ? Accent : new Color(0.2f, 0.225f, 0.235f, 0.95f);
                    bs[i].fillOn = on ? new Color(1f, 0.72f, 0.36f) : new Color(0.36f, 0.39f, 0.4f, 1f);
                    bs[i].textOff = bs[i].textOn = on ? Ink : TextColor;
                    bs[i].Init();
                }
            }
            for (int i = 0; i < opts.Length; i++)
            {
                int n = i;
                bs[i] = MakeButton(parent, opts[i].uz, opts[i].en, () => { set(n); Paint(); }, 26, true);
                Place(bs[i].GetComponent<RectTransform>(), anchor, pos + new Vector2(w * i, 0f), new Vector2(w - 6f, size.y));
            }
            Paint();
            return bs;
        }

        public static InputField MakeInput(Transform parent, string placeholder, string initial)
        {
            var rt = Card(parent, "Input", new Color(0.01f, 0.015f, 0.02f, 0.9f));
            var line = Img(rt, "Outline", Outline, new Color(1f, 1f, 1f, 0.35f)); Stretch(line.rectTransform);
            var input = rt.gameObject.AddComponent<InputField>();
            Text Inner(string txt, Color c)
            {
                var t = Label(rt, txt, 32, TextAnchor.MiddleLeft, c);
                Stretch(t.rectTransform);
                t.rectTransform.offsetMin = new Vector2(18, 4); t.rectTransform.offsetMax = new Vector2(-18, -4);
                return t;
            }
            input.textComponent = Inner("", TextColor);
            input.textComponent.supportRichText = false;
            input.placeholder = Inner(placeholder, new Color(1, 1, 1, 0.38f));
            input.targetGraphic = line;
            var cb = input.colors;
            cb.normalColor = new Color(1, 1, 1, 0.6f); cb.highlightedColor = Color.white; cb.selectedColor = cb.pressedColor = new Color(1f, 0.7f, 0.3f); cb.colorMultiplier = 2.5f;
            input.colors = cb;
            input.customCaretColor = true; input.caretColor = Accent; input.caretWidth = 3;
            input.text = initial;
            return input;
        }

        public static Slider MakeSlider(Transform parent, float min, float max, float value, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var root = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            root.transform.SetParent(parent, false);
            var hit = Img(root.transform, "Hit", null, new Color(0, 0, 0, 0.001f)); hit.raycastTarget = true; Stretch(hit.rectTransform); // butun balandlik bosiladi
            var bg = Img(root.transform, "Track", Rounded, new Color(1f, 1f, 1f, 0.16f)).rectTransform;
            bg.anchorMin = new Vector2(0, 0.5f); bg.anchorMax = new Vector2(1, 0.5f); bg.sizeDelta = new Vector2(0, 12);
            var area = new GameObject("Area", typeof(RectTransform)).GetComponent<RectTransform>();
            area.SetParent(root.transform, false); area.anchorMin = new Vector2(0, 0.5f); area.anchorMax = new Vector2(1, 0.5f); area.sizeDelta = new Vector2(-20, 12);
            var fill = Img(area, "Fill", Rounded, Accent).rectTransform;
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1); fill.sizeDelta = new Vector2(20, 0);
            var handle = Img(area, "Handle", Rounded, Color.white); handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = new Vector2(16, 24);

            var slider = root.GetComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            var cb = slider.colors; cb.normalColor = new Color(0.85f, 0.85f, 0.85f); cb.highlightedColor = cb.selectedColor = cb.pressedColor = new Color(1f, 0.72f, 0.36f); slider.colors = cb;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            if (onChanged != null) slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        /// <summary>Gorizontal ko'rsatkich (salomatlik, stamina). Qaytadi: to'ldiruvchi qism (SetBar bilan boshqariladi).</summary>
        public static RectTransform MakeBar(Transform parent, Color fillColor, out RectTransform root)
        {
            root = Img(parent, "Bar", null, new Color(0, 0, 0, 0.55f)).rectTransform;
            var fill = Img(root, "Fill", null, fillColor).rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = new Vector2(2, 2);
            fill.offsetMax = new Vector2(-2, -2);
            return fill;
        }

        public static void SetBar(RectTransform fill, float value01)
        {
            fill.anchorMax = new Vector2(Mathf.Clamp01(value01), 1f);
        }
    }
}
