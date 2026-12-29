using UnityEngine;
using ZombieSurvival.WaveSystem;

namespace ZombieSurvival.Audio
{
    /// <summary>
    /// Fon ovozlari: shamol, past drone musiqa va to'lqin paytidagi "xavf" qatlami.
    /// Hammasi kod orqali yaratilgan (ProceduralAudio), tashqi fayl kerak emas.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        [SerializeField] bool gameplayScene;

        AudioSource wind, drone, danger, rain;

        void Start()
        {
            if (gameplayScene) MenuMusic.Stop(); else MenuMusic.Play();
            var amb = ProceduralAudio.Ambience;
            // Haqiqiy fon ovozi bo'lsa, sun'iy shamol/drone o'rniga shuni ishlatamiz
            wind = Make(ProceduralAudio.Wind, amb != null ? 0.05f : (gameplayScene ? 0.5f : 0.3f));
            drone = Make(amb != null ? amb : ProceduralAudio.Drone, (amb != null ? 0.55f : 0.35f) * (!gameplayScene && MenuMusic.HasSong ? 0.35f : 1f)); // fon ovozi menyu musiqasini bosib ketmasin
            if (gameplayScene && ProceduralAudio.Rain != null) rain = Make(ProceduralAudio.Rain, 0f);
            danger = Make(ProceduralAudio.Danger, 0f);
        }

        AudioSource Make(AudioClip clip, float volume)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.volume = volume;
            src.spatialBlend = 0f;
            src.Play();
            return src;
        }

        void Update()
        {
            if (!gameplayScene || danger == null) return;
            if (rain != null)
            {
                var wmr = WaveManager.Instance;
                bool raining = wmr != null && wmr.Wave.Value >= 1;
                float tr = !raining ? 0f : (ZombieSurvival.Core.WeatherSystem.Indoors ? 0.12f : 0.6f);
                rain.volume = Mathf.MoveTowards(rain.volume, tr, Time.deltaTime * 0.5f);
            }
            var wm = WaveManager.Instance;
            float target = wm != null && wm.Phase.Value == WavePhase.Fighting ? 0.4f : 0f;
            danger.volume = Mathf.MoveTowards(danger.volume, target, Time.deltaTime * 0.3f);
        }
    }
}
