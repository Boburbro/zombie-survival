using UnityEngine;

namespace ZombieSurvival.Core
{
    /// <summary>Sahna nomlari (Build Settings'dagi nomlar bilan bir xil bo'lishi shart).</summary>
    public static class SceneNames
    {
        public const string MainMenu = "MainMenu";
        public const string Lobby = "Lobby";
        public const string Game = "SurvivalMap";
    }

    /// <summary>Sozlamalar (PlayerPrefs'da saqlanadi) va qahramon ranglari.</summary>
    public static class GameSettings
    {
        public static readonly Color[] HeroColors =
        {
            new Color(0.85f, 0.25f, 0.2f),  // Ember
            new Color(0.25f, 0.5f, 0.9f),   // Frost
            new Color(0.3f, 0.7f, 0.35f),   // Moss
            new Color(0.95f, 0.75f, 0.2f),  // Sun
        };

        public static readonly string[] HeroNames = { "Ember", "Frost", "Moss", "Sun" };

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat("zs_volume", 0.8f);
            set { PlayerPrefs.SetFloat("zs_volume", value); AudioListener.volume = value; }
        }

        /// <summary>Menyu musiqasi balandligi (umumiy ovozdan alohida).</summary>
        public static float MusicVolume
        {
            get => PlayerPrefs.GetFloat("zs_music", 0.8f);
            set => PlayerPrefs.SetFloat("zs_music", value);
        }

        public static float Sensitivity
        {
            get => PlayerPrefs.GetFloat("zs_sens", 0.1f);
            set => PlayerPrefs.SetFloat("zs_sens", value);
        }

        /// <summary>Oxirgi muvaffaqiyatli kiritilgan xona manzili.</summary>
        public static string LastAddress
        {
            get => PlayerPrefs.GetString("zs_ip", "");
            set { PlayerPrefs.SetString("zs_ip", value); PlayerPrefs.Save(); }
        }

        public static Color HeroColor(int index) => HeroColors[Mathf.Abs(index) % HeroColors.Length];
        public static string HeroName(int index) => HeroNames[Mathf.Abs(index) % HeroNames.Length];
    }
}
