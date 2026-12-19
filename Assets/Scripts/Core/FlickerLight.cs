using UnityEngine;

namespace ZombieSurvival.Core
{
    /// <summary>Chiroqni miltillatadi (lampochka, olov, yorug'lik buzilishi). Faqat vizual effekt.</summary>
    [RequireComponent(typeof(Light))]
    public class FlickerLight : MonoBehaviour
    {
        [SerializeField] float baseIntensity = 3f;
        [SerializeField] float amount = 0.35f;     // 0..1 qancha o'zgaradi
        [SerializeField] float speed = 8f;
        [SerializeField] bool dropouts;            // ba'zan butunlay o'chib qoladi (buzilgan lampa)
        [SerializeField] Renderer glowRenderer;    // lampochka materiali (emission)

        Light l;
        float seed;
        float offUntil;

        void Awake()
        {
            l = GetComponent<Light>();
            seed = Random.value * 100f;
        }

        public void Configure(float intensity, float flickerAmount, float flickerSpeed, bool canDropOut)
        {
            baseIntensity = intensity; amount = flickerAmount; speed = flickerSpeed; dropouts = canDropOut;
        }

        void Update()
        {
            float n = Mathf.PerlinNoise(seed, Time.time * speed);
            float k = 1f - amount + amount * n * 2f;
            if (dropouts)
            {
                if (Time.time > offUntil && Random.value < 0.4f * Time.deltaTime) offUntil = Time.time + Random.Range(0.05f, 0.3f);
                if (Time.time < offUntil) k = 0.03f;
            }
            l.intensity = baseIntensity * Mathf.Max(0f, k);
        }
    }
}
