using Unity.AI.Navigation;
using UnityEngine;

namespace ZombieSurvival.Core
{
    /// <summary>
    /// O'yin sahnasidagi muhim nuqtalar va obyektlar (spawn nuqtalari, generator, evakuatsiya).
    /// Sahna yuklanganda NavMesh shu yerda quriladi. Generator va evakuatsiya vizuallari
    /// GameManager'dagi NetworkVariable'larga qarab yangilanadi (hamma klientda bir xil ko'rinadi).
    /// </summary>
    public class SurvivalSceneRefs : MonoBehaviour
    {
        public static SurvivalSceneRefs Instance { get; private set; }

        public Transform[] playerSpawns;
        public Transform[] zombieSpawns;
        public Transform[] itemSpawns;     // hamma nuqta (tekshiruv va zaxira uchun)
        public Transform[] yardItems;      // uylar hovlisi: batareyalar
        public Transform[] streetItems;    // ko'chalar: metall
        public Transform[] graveItems;     // qabriston: kalit karta
        public Transform[] supplyItems;    // boshpana va ko'chalar: aptechka, o'q-dori, ovqat
        public Transform generatorPoint;
        public Transform evacPoint;
        public Camera sceneCamera;
        public NavMeshSurface navSurface;
        public Texture2D mapTexture;   // sahnaning tepadan olingan surati (MapBaker yaratadi)
        public float mapHalf = 80f;

        /// <summary>Xarita hududlari (x, z, metr). Buyumlar shu yerda paydo bo'ladi, topshiriq ekrani ham shularni ko'rsatadi.</summary>
        public static class Zones
        {
            public static readonly Rect[] yards = { Rect.MinMaxRect(-66f, 21f, -20f, 66f), Rect.MinMaxRect(20f, -66f, 66f, -21f) };
            public static readonly Rect grave = Rect.MinMaxRect(-66f, -66f, -34f, -38f);
            public static readonly Rect evac = Rect.MinMaxRect(38f, 38f, 64f, 64f);
        }

        [Header("Vizuallar")]
        public Light generatorLight;
        public Renderer generatorGlow;
        public GameObject evacBeam;
        public Light evacLight;

        Material generatorMat;

        void Awake()
        {
            Instance = this;
            if (navSurface != null) navSurface.BuildNavMesh();
            if (generatorGlow != null) generatorMat = generatorGlow.material;
            if (evacBeam != null) evacBeam.SetActive(false);
            if (generatorLight != null) generatorLight.enabled = false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            bool on = gm.GeneratorOn.Value;
            if (generatorLight != null) generatorLight.enabled = on;
            if (generatorMat != null)
            {
                generatorMat.SetColor("_EmissionColor", on ? new Color(0.3f, 1f, 0.4f) * 2f : Color.black);
            }

            bool open = gm.EvacOpen.Value;
            if (evacBeam != null && evacBeam.activeSelf != open) evacBeam.SetActive(open);
            if (evacLight != null) evacLight.enabled = open;
        }
    }
}
