using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Menyu tugmasi: sichqoncha, klaviatura va geympad uchun bitta tanlangan holat. Tanlanganda
    /// chap chiziq va fon yonadi, matn biroz suriladi (faqat rangga tayanmaymiz).
    /// </summary>
    public class MenuButton : Button
    {
        public Image fill, bar;
        public Text label;
        public Color fillOff, fillOn, textOff, textOn;
        public float slide;
        public System.Action onFocus;

        float target, k;
        bool pressed, ready, current;
        Vector2 labelMin;

        public void Init()
        {
            if (!ready && label != null) labelMin = label.rectTransform.offsetMin; // avval o'lchaymiz: transition o'zgarishi Apply() ni chaqiradi
            ready = true;
            transition = Transition.None;
            Apply();
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            pressed = state == SelectionState.Pressed;
            target = state == SelectionState.Normal || state == SelectionState.Disabled ? 0f : 1f;
            if (instant) k = target;
            Apply();
        }

        public override void OnPointerEnter(PointerEventData e)
        {
            base.OnPointerEnter(e);
            if (IsInteractable()) Select(); // sichqoncha tanlovni ham ko'chiradi: ikkita yongan tugma bo'lmaydi
        }

        public override void OnSelect(BaseEventData e) { base.OnSelect(e); onFocus?.Invoke(); }

        void Update()
        {
            if (Mathf.Approximately(k, target)) return;
            k = Mathf.MoveTowards(k, target, Time.unscaledDeltaTime * 9f);
            Apply();
        }

        /// <summary>Shu tugmaning bo'limi ochiq: tanlov boshqa joyga o'tsa ham belgisi qoladi.</summary>
        public bool Current { set { current = value; Apply(); } }

        void Apply()
        {
            if (!ready) return;
            float a = IsInteractable() ? 1f : 0.4f;
            float e = k * k * (3f - 2f * k);
            if (current) e = Mathf.Max(e, 0.55f);
            if (fill != null) { var c = Color.Lerp(fillOff, fillOn, e); if (pressed) c = Color.Lerp(c, Color.black, 0.2f); c.a *= a; fill.color = c; }
            if (bar != null) bar.rectTransform.localScale = new Vector3(1f, e, 1f);
            if (label != null)
            {
                var c = Color.Lerp(textOff, textOn, e); c.a *= a; label.color = c;
                if (slide > 0f) label.rectTransform.offsetMin = labelMin + new Vector2(slide * e, 0f);
            }
        }
    }
}
