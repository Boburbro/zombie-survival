using UnityEngine;
using ZombieSurvival.Core;

namespace ZombieSurvival.Audio
{
    /// <summary>
    /// Menyu musiqasi: bosh menyu va lobbida uzilmasdan davom etadi, o'yin boshlanganda asta so'nadi.
    /// Musiqa faylini (mp3, ogg yoki wav) Assets/Resources/Music papkasiga tashlash kifoya. Fayl bo'lmasa faqat fon ovozi eshitiladi.
    /// </summary>
    public class MenuMusic : MonoBehaviour
    {
        const float Level = 0.55f;
        static MenuMusic instance;
        static AudioClip song;
        AudioSource source;
        bool wanted;

        static AudioClip Song
        {
            get
            {
                if (song == null) { var all = Resources.LoadAll<AudioClip>("Music"); if (all.Length > 0) song = all[0]; }
                return song;
            }
        }

        /// <summary>Papkada musiqa bormi (bo'lmasa sozlamalarda musiqa qatori ham ko'rinmaydi).</summary>
        public static bool HasSong => Song != null;

        public static bool IsPlaying => instance != null && instance.source.isPlaying && instance.source.volume > 0.01f;

        public static void Play()
        {
            if (instance == null)
            {
                if (!HasSong) return;
                var go = new GameObject("MenuMusic");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<MenuMusic>();
                instance.source = go.AddComponent<AudioSource>();
                instance.source.clip = Song; instance.source.loop = true; instance.source.spatialBlend = 0f; instance.source.volume = 0f;
            }
            instance.wanted = true;
            if (!instance.source.isPlaying) instance.source.Play(); // o'yindan qaytganda boshidan chalinadi
        }

        public static void Stop() { if (instance != null) instance.wanted = false; }

        void Update()
        {
            float target = wanted ? Level * GameSettings.MusicVolume : 0f;
            source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * 0.35f);
            if (!wanted && source.volume <= 0f && source.isPlaying) source.Stop();
        }
    }
}
