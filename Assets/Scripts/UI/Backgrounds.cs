using UnityEngine;
using UnityEngine.UI;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Menyu/lobbi/natija orqasida kinematografik rasmlar (Resources/Backgrounds): bir-biriga o'tib turadi,
    /// sekin yaqinlashadi va ustiga qorong'u qatlam tushadi, shunda matn o'qiladi.
    /// </summary>
    public class Backgrounds : MonoBehaviour
    {
        public static readonly string[] Menu = { "bg02", "bg05", "bg11", "bg07", "bg12", "bg09" };
        public static readonly string[] Lobby = { "bg01", "bg03", "bg10", "bg06", "bg08" };
        public static readonly string[] Win = { "bg07", "bg12" };
        public static readonly string[] Lose = { "bg04", "bg08", "bg02" };

        RawImage a, b;
        Texture2D[] textures;
        int index;
        float timer, interval = 8f;
        const float Fade = 1.5f;

        public static Backgrounds Create(Transform parent, string[] names, float darken = 0.42f, float interval = 8f)
        {
            var go = new GameObject("Backgrounds", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.SetAsFirstSibling();
            var rt = (RectTransform)go.transform;
            UIKit.Stretch(rt);
            var bg = go.AddComponent<Backgrounds>();
            bg.interval = interval;
            bg.a = bg.MakeImage(go.transform, "A");
            bg.b = bg.MakeImage(go.transform, "B");
            var dark = new GameObject("Darken", typeof(RectTransform), typeof(Image));
            dark.transform.SetParent(go.transform, false);
            UIKit.Stretch((RectTransform)dark.transform);
            var img = dark.GetComponent<Image>();
            img.color = new Color(0.01f, 0.02f, 0.03f, darken);
            img.raycastTarget = false;
            bg.SetImages(names);
            return bg;
        }

        RawImage MakeImage(Transform parent, string n)
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            UIKit.Stretch((RectTransform)go.transform);
            var r = go.GetComponent<RawImage>();
            r.raycastTarget = false;
            r.color = new Color(1, 1, 1, 0);
            return r;
        }

        public void SetImages(string[] names)
        {
            var list = new System.Collections.Generic.List<Texture2D>();
            foreach (var n in names)
            {
                var t = Resources.Load<Texture2D>("Backgrounds/" + n);
                if (t != null) list.Add(t);
            }
            textures = list.ToArray();
            index = 0;
            timer = 0f;
            if (textures.Length == 0) return;
            Show(a, textures[0]);
            a.color = Color.white;
            b.color = new Color(1, 1, 1, 0);
        }

        // Rasmni ekranni to'ldiradigan qilib kesadi (cover), tomonlar nisbati buzilmaydi.
        void Show(RawImage img, Texture2D tex)
        {
            img.texture = tex;
            float screen = Screen.width / (float)Mathf.Max(1, Screen.height);
            float pic = tex.width / (float)tex.height;
            var uv = new Rect(0, 0, 1, 1);
            if (pic > screen) { uv.width = screen / pic; uv.x = (1f - uv.width) / 2f; }
            else { uv.height = pic / screen; uv.y = (1f - uv.height) / 2f; }
            img.uvRect = uv;
            img.rectTransform.localScale = Vector3.one;
        }

        void Update()
        {
            if (textures == null || textures.Length == 0) return;
            timer += Time.unscaledDeltaTime;

            // Sekin yaqinlashish
            float zoom = 1f + Mathf.Clamp01(timer / (interval + Fade)) * 0.08f;
            a.rectTransform.localScale = Vector3.one * zoom;

            if (textures.Length > 1 && timer >= interval)
            {
                float f = Mathf.Clamp01((timer - interval) / Fade);
                if (f <= 0.001f || b.texture == null || b.color.a <= 0.001f && f < 0.1f)
                    Show(b, textures[(index + 1) % textures.Length]);
                b.color = new Color(1, 1, 1, f);
                if (f >= 1f)
                {
                    index = (index + 1) % textures.Length;
                    Show(a, textures[index]);
                    a.color = Color.white;
                    b.color = new Color(1, 1, 1, 0);
                    timer = 0f;
                }
            }
        }
    }
}
