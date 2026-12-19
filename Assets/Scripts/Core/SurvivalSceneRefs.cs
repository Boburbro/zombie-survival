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
        public Transform[] itemSpawns;
        public Transform generatorPoint;
        public Transform evacPoint;
        public Camera sceneCamera;
        public NavMeshSurface navSurface;
        public Texture2D mapTexture;   // xaritaning sxematik rasmi (build paytida yaratiladi)
        public float mapHalf = 80f;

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
