using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ZombieSurvival.Core
{
    /// <summary>
    /// Brauzer versiyasining farqlari. Brauzer server ocholmaydi va UDP ishlatolmaydi, shuning uchun u yerda faqat yakka o'yin bor.
    /// </summary>
    public static class Platform
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        public static bool Web => true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init() => WebGLInput.stickyCursorLock = false; // Esc sichqonchani bo'shatganini bilib turishimiz uchun
#elif DEVELOPMENT_BUILD
        static readonly bool simulate = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ZS_WEB")); // sinov: brauzer rejimini kompyuterda tekshirish
        public static bool Web => simulate;
#else
        public static bool Web => false;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AddLightBudget()
        {
            if (!Web) return;
            var go = new GameObject("WebLightBudget");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<WebLightBudget>();
        }
    }

    /// <summary>WebGL bir kadrda 32 tagacha chiroqni ko'rsatadi: sahna chiroqlaridan kameraga eng yaqinlari yoniq qoladi.</summary>
    public class WebLightBudget : MonoBehaviour
    {
        const int Max = 24; // qolgani fonar, otish chaqnashi va buyumlar uchun
        readonly List<Light> lights = new List<Light>();
        readonly HashSet<Light> culled = new HashSet<Light>();
        float timer;

        void OnEnable() { SceneManager.sceneLoaded += Collect; Collect(default, default); }
        void OnDisable() => SceneManager.sceneLoaded -= Collect;

        void Collect(Scene s, LoadSceneMode m)
        {
            lights.Clear(); culled.Clear();
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (l.type == LightType.Point && l.GetComponentInParent<Unity.Netcode.NetworkObject>() == null) lights.Add(l);
        }

        void Update()
        {
            if ((timer -= Time.unscaledDeltaTime) > 0f) return;
            timer = 0.3f;
            var cam = Camera.main;
            if (cam == null || lights.Count <= Max) return;
            Vector3 p = cam.transform.position;
            lights.RemoveAll(l => l == null);
            lights.Sort((a, b) => (a.transform.position - p).sqrMagnitude.CompareTo((b.transform.position - p).sqrMagnitude));
            int on = 0;
            foreach (var l in lights)
            {
                if (!l.enabled && !culled.Contains(l)) continue; // o'yinning o'zi o'chirgan (masalan, generator)
                bool keep = on < Max;
                if (keep) { on++; culled.Remove(l); } else culled.Add(l);
                l.enabled = keep;
            }
        }
    }
}
