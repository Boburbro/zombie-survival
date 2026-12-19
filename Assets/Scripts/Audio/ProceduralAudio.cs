using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Audio
{
    /// <summary>
    /// Barcha ovoz effektlari kod orqali yaratiladi (tashqi audio fayl kerak emas).
    /// Keyinroq Freesound/Pixabay'dan olingan haqiqiy ovozlarga almashtirish mumkin.
    /// </summary>
    public static class ProceduralAudio
    {
        const int Rate = 44100;
        static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();
        static readonly System.Random Rng = new System.Random(1234);

        static float Noise() => (float)(Rng.NextDouble() * 2.0 - 1.0);

        static AudioClip Make(string name, float seconds, Func<float, float> sample, bool loop = false)
        {
            if (Cache.TryGetValue(name, out var cached) && cached != null) return cached;
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float v = sample(t);
                if (loop)
                {
                    // Cho'zilgan ovozning boshi va oxirida "chiqillash" bo'lmasligi uchun yumshatamiz.
                    float fade = Mathf.Clamp01(Mathf.Min(t, seconds - t) / 0.05f);
                    v *= fade;
                }
                data[i] = Mathf.Clamp(v, -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            Cache[name] = clip;
            return clip;
        }

        // Haqiqiy (CC0) ovoz fayllari Resources/Sounds ichida; topilmasa kod orqali yaratilgan ovoz ishlatiladi.
        static readonly Dictionary<string, AudioClip> Loaded = new Dictionary<string, AudioClip>();

        static AudioClip LoadReal(string file)
        {
            if (!Loaded.TryGetValue(file, out var c))
            {
                c = Resources.Load<AudioClip>("Sounds/" + file);
                Loaded[file] = c;
            }
            return c;
        }

        static AudioClip RealPick(string prefix, int count)
        {
            return LoadReal(prefix + "_" + (Rng.Next(count) + 1));
        }

        public static AudioClip Voice => RealPick("voice", 10);
        public static AudioClip Step => RealPick("step", 6);
        public static AudioClip Rain => LoadReal("rain");
        public static AudioClip Ambience => LoadReal("ambience");

        static float Sine(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t);

        public static AudioClip Gunshot => RealPick("gun", 3) ?? GunshotSynth;
        static AudioClip GunshotSynth => Make("gunshot", 0.3f, t =>
            (Noise() * 0.9f + Sine(110f - 120f * t, t) * 0.7f) * Mathf.Exp(-t * 22f));

        public static AudioClip AxeSwing => RealPick("swing", 4) ?? AxeSwingSynth;
        public static AudioClip MeleeHit => RealPick("thwack", 6) ?? Hit;
        static AudioClip AxeSwingSynth => Make("axe_swing", 0.3f, t =>
            Noise() * 0.35f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.3f)));

        public static AudioClip Hit => RealPick("zhit", 5) ?? HitSynth;
        static AudioClip HitSynth => Make("hit", 0.18f, t =>
            (Sine(80f, t) * 0.8f + Noise() * 0.4f) * Mathf.Exp(-t * 24f));

        public static AudioClip Growl => RealPick("growl", 7) ?? GrowlSynth;
        static AudioClip GrowlSynth => Make("growl", 0.9f, t =>
        {
            float f = 62f + 12f * Mathf.Sin(t * 9f);
            float saw = (f * t % 1f) * 2f - 1f;
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.9f));
            return (saw * 0.5f + Noise() * 0.25f) * env * (0.6f + 0.4f * Mathf.Sin(t * 30f));
        });

        public static AudioClip Pickup => Make("pickup", 0.25f, t =>
            Sine(t < 0.1f ? 660f : 990f, t) * 0.45f * Mathf.Exp(-t * 9f));

        public static AudioClip Hurt => RealPick("voice", 10) ?? HurtSynth;
        static AudioClip HurtSynth => Make("hurt", 0.25f, t =>
            (Noise() * 0.5f + Sine(140f, t) * 0.5f) * Mathf.Exp(-t * 14f));

        public static AudioClip Click => Make("click", 0.06f, t =>
            Noise() * 0.6f * Mathf.Exp(-t * 90f));

        public static AudioClip Reload => Make("reload", 0.5f, t =>
            (t < 0.08f || (t > 0.3f && t < 0.38f) ? Noise() * 0.6f : 0f) * Mathf.Exp(-(t % 0.3f) * 40f));

        public static AudioClip Heal => Make("heal", 0.5f, t =>
            (Sine(523f, t) + Sine(659f, t) * 0.7f + Sine(784f, t) * 0.5f) * 0.25f * Mathf.Exp(-t * 5f));

        public static AudioClip GeneratorOn => Make("generator_on", 1.8f, t =>
        {
            float f = Mathf.Lerp(40f, 95f, Mathf.Clamp01(t / 1.5f));
            return (Sine(f, t) * 0.6f + Noise() * 0.15f) * Mathf.Clamp01(t / 0.3f) * Mathf.Exp(-Mathf.Max(0f, t - 1.4f) * 8f);
        });

        public static AudioClip Victory => Make("victory", 1.2f, t =>
            (Sine(523f, t) * (t < 0.4f ? 1f : 0f) + Sine(659f, t) * (t >= 0.4f && t < 0.8f ? 1f : 0f) + Sine(784f, t) * (t >= 0.8f ? 1f : 0f)) * 0.4f * Mathf.Exp(-(t % 0.4f) * 3f));

        public static AudioClip Defeat => Make("defeat", 1.5f, t =>
            (Sine(Mathf.Lerp(220f, 90f, t / 1.5f), t) * 0.6f + Noise() * 0.1f) * Mathf.Exp(-t * 1.5f));

        // 8 soniyali halqa: butun sonli davrlar bo'lgani uchun uzilishsiz takrorlanadi.
        public static AudioClip Wind => Make("wind", 8f, t =>
            Noise() * 0.12f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * t / 8f * 2f)), true);

        public static AudioClip Drone => Make("drone", 8f, t =>
            (Sine(55f, t) * 0.5f + Sine(82.5f, t) * 0.3f + Sine(110f, t) * 0.2f) *
            (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / 8f * 1f)) * 0.5f, true);

        public static AudioClip Danger => Make("danger", 4f, t =>
            (Sine(73.5f, t) * 0.5f + Sine(77.5f, t) * 0.4f) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * t * 1.5f)) * 0.6f, true);
    }

    /// <summary>Ovoz chalish uchun qisqa yordamchi.</summary>
    public static class Sfx
    {
        public static void Play3D(AudioClip clip, Vector3 pos, float volume = 1f)
        {
            if (clip == null) return;
            AudioSource.PlayClipAtPoint(clip, pos, volume);
        }

        /// <summary>2D ovoz (interfeys, o'z qurolimiz).</summary>
        public static void Play2D(AudioClip clip, float volume = 1f)
        {
            if (clip == null) return;
            var cam = Camera.main;
            Vector3 pos = cam != null ? cam.transform.position : Vector3.zero;
            AudioSource.PlayClipAtPoint(clip, pos, volume);
        }
    }
}
