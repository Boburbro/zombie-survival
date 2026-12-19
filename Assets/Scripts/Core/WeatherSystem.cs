using UnityEngine;
using ZombieSurvival.WaveSystem;

namespace ZombieSurvival.Core
{
    /// <summary>
    /// Dynamic Weather: to'lqin raqamiga qarab tuman quyuqlashadi, yomg'ir boshlanadi.
    /// Ob-havo to'lqin raqamidan hisoblanadi, shuning uchun alohida tarmoq trafigi kerak emas
    /// va hamma o'yinchida bir xil ko'rinadi.
    /// </summary>
    public class WeatherSystem : MonoBehaviour
    {
        [SerializeField] ParticleSystem rain;
        [SerializeField] ParticleSystem splash;
        [SerializeField] float baseFog = 0.02f;
        [SerializeField] float stormFog = 0.045f;

        public static bool Indoors { get; private set; }

        float fog;

        void Start()
        {
            fog = baseFog;
            RenderSettings.fog = true;
            RenderSettings.fogDensity = fog;
        }

        void Update()
        {
            var wm = WaveManager.Instance;
            int wave = wm != null ? wm.Wave.Value : 0;
            float t = Mathf.Clamp01(wave / (float)WaveManager.TotalWaves);

            fog = Mathf.Lerp(fog, Mathf.Lerp(baseFog, stormFog, t), Time.deltaTime * 0.5f);
            RenderSettings.fogDensity = fog;

            if (rain != null)
            {
                bool raining = wave >= 1;
                var cam = Camera.main;
                // Tom ostida (uy, xona) yomg'ir yog'masligi kerak
                bool indoors = false;
                if (cam != null)
                    indoors = Physics.Raycast(cam.transform.position, Vector3.up, 30f, ~0, QueryTriggerInteraction.Ignore);
                Indoors = indoors;
                bool emit = raining && !indoors;

                var emission = rain.emission;
                emission.enabled = emit;
                if (raining && !rain.isPlaying) rain.Play();
                if (splash != null)
                {
                    var se = splash.emission;
                    se.enabled = emit;
                    if (raining && !splash.isPlaying) splash.Play();
                    if (cam != null) splash.transform.position = new Vector3(cam.transform.position.x, 0.06f, cam.transform.position.z);
                }
                // Yomg'ir o'yinchi ustida yuradi.
                if (cam != null) rain.transform.position = cam.transform.position + Vector3.up * 12f;
            }
        }
    }
}
