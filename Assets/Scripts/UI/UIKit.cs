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
        public static readonly Color Accent = new Color(0.95f, 0.55f, 0.15f);
        public static readonly Color PanelColor = new Color(0.06f, 0.07f, 0.09f, 0.88f);
        public static readonly Color ButtonColor = new Color(0.14f, 0.15f, 0.18f, 0.95f);
        public static readonly Color TextColor = new Color(0.92f, 0.92f, 0.92f);

        static Font font;
        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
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
            scaler.matchWidthOrHeight = 0.5f;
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

        public static Button MakeButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick, int fontSize = 30)
        {
            var rt = Panel(parent, "Button_" + label, ButtonColor);
            var btn = rt.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.75f, 0.45f);
            colors.pressedColor = new Color(0.8f, 0.45f, 0.1f);
            colors.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.6f);
            btn.colors = colors;
            btn.targetGraphic = rt.GetComponent<Image>();
            if (onClick != null) btn.onClick.AddListener(onClick);

            var text = Label(rt, label, fontSize, TextAnchor.MiddleCenter, TextColor);
            Stretch(text.rectTransform);
            return btn;
        }

        public static InputField MakeInput(Transform parent, string placeholder, string initial)
        {
            var rt = Panel(parent, "Input", new Color(0.1f, 0.1f, 0.12f, 1f));
            var input = rt.gameObject.AddComponent<InputField>();

            var text = Label(rt, "", 30, TextAnchor.MiddleLeft, TextColor);
            text.rectTransform.offsetMin = new Vector2(14, 4);
            text.rectTransform.offsetMax = new Vector2(-14, -4);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;

            var ph = Label(rt, placeholder, 30, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.35f));
            ph.fontStyle = FontStyle.Italic;
            ph.rectTransform.anchorMin = Vector2.zero;
            ph.rectTransform.anchorMax = Vector2.one;
            ph.rectTransform.offsetMin = new Vector2(14, 4);
            ph.rectTransform.offsetMax = new Vector2(-14, -4);

            input.textComponent = text;
            input.placeholder = ph;
            input.targetGraphic = rt.GetComponent<Image>();
            input.text = initial;
            return input;
        }

        public static Slider MakeSlider(Transform parent, float min, float max, float value, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var root = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            root.transform.SetParent(parent, false);

            var bg = Panel(root.transform, "Background", new Color(0.12f, 0.12f, 0.14f, 1f));
            bg.anchorMin = new Vector2(0, 0.35f);
            bg.anchorMax = new Vector2(1, 0.65f);
            bg.offsetMin = Vector2.zero;
            bg.offsetMax = Vector2.zero;

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(root.transform, false);
            var faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0, 0.35f);
            faRt.anchorMax = new Vector2(1, 0.65f);
            faRt.offsetMin = new Vector2(5, 0);
            faRt.offsetMax = new Vector2(-15, 0);

            var fill = Panel(fillArea.transform, "Fill", Accent);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0, 1);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = new Vector2(10, 0);

            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(root.transform, false);
            var haRt = handleArea.GetComponent<RectTransform>();
            Stretch(haRt);
            haRt.offsetMin = new Vector2(10, 0);
            haRt.offsetMax = new Vector2(-10, 0);

            var handle = Panel(handleArea.transform, "Handle", Color.white);
            handle.sizeDelta = new Vector2(20, 0);
            handle.anchorMin = new Vector2(0, 0);
            handle.anchorMax = new Vector2(0, 1);

            var slider = root.GetComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            if (onChanged != null) slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        /// <summary>Gorizontal ko'rsatkich (salomatlik, stamina). Qaytadi: to'ldiruvchi qism (SetBar bilan boshqariladi).</summary>
        public static RectTransform MakeBar(Transform parent, Color fillColor, out RectTransform root)
        {
            root = Panel(parent, "Bar", new Color(0, 0, 0, 0.55f));
            var fill = Panel(root, "Fill", fillColor);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = new Vector2(3, 3);
            fill.offsetMax = new Vector2(-3, -3);
            return fill;
        }

        public static void SetBar(RectTransform fill, float value01)
        {
            fill.anchorMax = new Vector2(Mathf.Clamp01(value01), 1f);
        }
    }
}
