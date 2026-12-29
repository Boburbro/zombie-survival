using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ZombieSurvival.Core
{
    /// <summary>
    /// Ikki tilli matnlar. O'yin tili inglizcha; o'zbekcha matnlar zaxirada (Uz = true). T(uz, en) hozirgi tildagisini qaytaradi. Tarmoq orqali yuboriladigan xabarlar
    /// Both(uz, en) bilan ikkala tilda ketadi va har bir o'yinchida Pick() orqali o'z tilida ko'rinadi.
    /// </summary>
    public static class Loc
    {
        const char Sep = '\u0001';
        static bool uz;
        static readonly Dictionary<string, string> typo = new Dictionary<string, string>();

        public static event Action Changed;

        public static bool Uz
        {
            get => uz;
            set { if (value == uz) return; uz = value; Changed?.Invoke(); }
        }

        public static string T(string uzText, string en) => Uz ? Typo(uzText) : en;
        public static string Both(string uzText, string en) => uzText + Sep + en;

        public static string Pick(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int i = s.IndexOf(Sep); // ajratgich bo'lmasa matn o'zgarishsiz qaytadi
            return i < 0 ? s : T(s.Substring(0, i), s.Substring(i + 1));
        }

        /// <summary>Oddiy ' belgisini to'g'ri imlo belgisiga almashtiradi: o', g' uchun ‘, qolganida ’.</summary>
        static string Typo(string s)
        {
            if (s.IndexOf('\'') < 0) return s;
            if (typo.TryGetValue(s, out var r)) return r;
            var sb = new StringBuilder(s);
            for (int i = 0; i < sb.Length; i++)
                if (sb[i] == '\'') sb[i] = i > 0 && "oOgG".IndexOf(sb[i - 1]) >= 0 ? '\u2018' : '\u2019';
            r = sb.ToString();
            if (typo.Count < 512) typo[s] = r;
            return r;
        }
    }
}
