using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// O'yin xaritasi uchun "sun'iy yo'ldosh" surati: ochiq sahnani kunduzgi yorug'likda tepadan ortografik
    /// kamera bilan chizadi. Shu sabab xaritadagi har bir uy, daraxt va mashina o'yindagi joyi bilan bir xil.
    /// </summary>
    public static class MapBaker
    {
        public const float MapHalf = 74f; // chegara devori 72 m da
        public const string Path = "Assets/Art/Generated/MapSatellite.png";

        /// <summary>Ochiq sahnani suratga oladi. Grafikasiz (-nographics) ishga tushsa, avvalgi rasmni qaytaradi.</summary>
        public static Texture2D Bake(float half, int size = 2048)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Debug.LogWarning("[MapBaker] Grafika yo'q: eski xarita rasmi ishlatiladi.");
                return AssetDatabase.LoadAssetAtPath<Texture2D>(Path);
            }
            // --- Sahnaning tungi holatini vaqtincha kunduzga almashtiramiz
            bool fog = RenderSettings.fog; var amb = RenderSettings.ambientLight; var ambMode = RenderSettings.ambientMode;
            float refl = RenderSettings.reflectionIntensity;
            RenderSettings.fog = false; RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.66f, 0.74f); RenderSettings.reflectionIntensity = 0.3f;
            var offLights = new List<Light>();
            foreach (var l in Object.FindObjectsByType<Light>()) if (l.enabled) { l.enabled = false; offLights.Add(l); }
            var hidden = new List<Renderer>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
                if (r.enabled && (r.name == "Beam" || r is ParticleSystemRenderer || r.name.StartsWith("Mist"))) { r.enabled = false; hidden.Add(r); }
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float sd = urp != null ? urp.shadowDistance : 0f;
            if (urp != null) urp.shadowDistance = 400f;
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;

            var roofs = AddRoofDetails();
            var sunGo = new GameObject("MapSun"); var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.95f, 0.86f); sun.intensity = 1.7f; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.6f;
            sunGo.transform.rotation = Quaternion.Euler(66f, 135f, 0f);
            var camGo = new GameObject("MapCam"); var cam = camGo.AddComponent<Camera>();
            var cd = camGo.AddComponent<UniversalAdditionalCameraData>(); cd.renderPostProcessing = false; cd.renderShadows = true;
            cam.orthographic = true; cam.orthographicSize = half; cam.aspect = 1f; cam.nearClipPlane = 1f; cam.farClipPlane = 140f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.12f, 0.14f, 0.12f);
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 100f, 0f), Quaternion.Euler(90f, 0f, 0f));

            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, size, size), 0, 0); tex.Apply();
            RenderTexture.active = null; cam.targetTexture = null;

            // --- Hammasini joyiga qaytaramiz
            Object.DestroyImmediate(roofs); Object.DestroyImmediate(camGo); Object.DestroyImmediate(sunGo); Object.DestroyImmediate(rt);
            foreach (var l in offLights) l.enabled = true;
            foreach (var r in hidden) r.enabled = true;
            if (urp != null) urp.shadowDistance = sd;
            ShaderUtil.allowAsyncCompilation = async;
            RenderSettings.fog = fog; RenderSettings.ambientMode = ambMode; RenderSettings.ambientLight = amb; RenderSettings.reflectionIntensity = refl;

            Grade(tex);
            Directory.CreateDirectory("Assets/Art/Generated");
            File.WriteAllBytes(Path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(Path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(Path);
            imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Clamp; imp.filterMode = FilterMode.Trilinear; imp.maxTextureSize = 2048;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(Path);
        }

        /// <summary>Katta binolar tomiga parapet, shamollatgich va lyuklar qo'yadi (faqat surat uchun, keyin o'chiriladi).</summary>
        static GameObject AddRoofDetails()
        {
            var root = new GameObject("MapRoofs");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Material Mk(Color c) { var m = new Material(lit) { color = c }; m.SetFloat("_Smoothness", 0.05f); return m; }
            Material edge = Mk(new Color(0.62f, 0.6f, 0.56f)), unit = Mk(new Color(0.72f, 0.74f, 0.75f)), dark = Mk(new Color(0.16f, 0.17f, 0.18f)), patch = Mk(new Color(0.33f, 0.32f, 0.31f)), glass = Mk(new Color(0.3f, 0.42f, 0.5f));
            var rng = new System.Random(5);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            foreach (var r in Object.FindObjectsByType<Renderer>())
            {
                if (r.name != "FacadeBack") continue;
                var b = r.bounds; float top = b.max.y; bool alongX = b.size.x > b.size.z;
                float len = alongX ? b.extents.x : b.extents.z, wid = alongX ? b.extents.z : b.extents.x;
                void Box(float l, float w, float sl, float sw, float h, Material m, float y = 0f)
                {
                    var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.SetParent(root.transform, false);
                    g.transform.position = new Vector3(b.center.x + (alongX ? l : w), top + y + h / 2f, b.center.z + (alongX ? w : l));
                    g.transform.localScale = alongX ? new Vector3(sl, h, sw) : new Vector3(sw, h, sl); g.GetComponent<Renderer>().sharedMaterial = m;
                }
                Box(0, wid - 0.15f, len * 2f, 0.35f, 0.7f, edge); Box(0, -wid + 0.15f, len * 2f, 0.35f, 0.7f, edge);
                Box(len - 0.15f, 0, 0.35f, wid * 2f, 0.7f, edge); Box(-len + 0.15f, 0, 0.35f, wid * 2f, 0.7f, edge);
                for (float l = -len + 8f; l < len - 6f; l += R(8f, 12f)) Box(l, 0, 0.3f, wid * 2f, 0.5f, edge); // bo'limlar orasidagi devorcha
                for (float l = -len + 3f; l < len - 3f; l += R(3.5f, 6.5f))
                {
                    double k = rng.NextDouble(); float w = R(-wid * 0.45f, wid * 0.45f);
                    if (k < 0.4) { Box(l, w, 1.5f, 1.1f, 1f, unit); Box(l, w, 0.8f, 0.8f, 0.06f, dark, 1f); }
                    else if (k < 0.6) Box(l, w, 1.9f, 1.3f, 0.35f, glass);
                    else if (k < 0.8) Box(l, w, R(2f, 4f), R(1.2f, 2.4f), 0.03f, patch);
                    else Box(l, w, 0.6f, 0.6f, 1.4f, dark);
                }
            }
            return root;
        }

        /// <summary>Yorug'likni avtomatik tekislaydi (1%..99.5%) va aerosurat kabi biroz so'ndiradi.</summary>
        static void Grade(Texture2D t)
        {
            var px = t.GetPixels32(); var hist = new int[256];
            foreach (var c in px) hist[(c.r * 3 + c.g * 6 + c.b) / 10]++;
            int lo = 0, hi = 255, acc = 0;
            while (lo < 254 && (acc += hist[lo]) < px.Length * 0.01f) lo++;
            acc = 0; while (hi > lo + 1 && (acc += hist[hi]) < px.Length * 0.005f) hi--;
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i]; float a = lo / 255f, b = hi / 255f;
                c.r = Mathf.Clamp01((c.r - a) / (b - a)); c.g = Mathf.Clamp01((c.g - a) / (b - a)); c.b = Mathf.Clamp01((c.b - a) / (b - a));
                // Yer plitkasi takrorlanmasin: yirik dog'lar (faqat o't-tuproq ranglarida)
                if (c.r < 0.6f && c.g >= c.b)
                {
                    float u = i % t.width / (float)t.width, v = i / t.width / (float)t.height;
                    float n = Mathf.PerlinNoise(u * 9f + 3f, v * 9f + 7f) * 0.6f + Mathf.PerlinNoise(u * 28f, v * 28f) * 0.4f;
                    float gr = Mathf.Clamp01((c.g - c.b) * 7f);
                    c = Color.Lerp(c, new Color(c.r * (0.72f + n * 0.75f), c.g * (0.85f + n * 0.5f), c.b * (0.75f + n * 0.5f)), gr);
                }
                float mxc = Mathf.Max(c.r, Mathf.Max(c.g, c.b)); if (mxc > 0.7f) { float k2 = (0.7f + (mxc - 0.7f) * 0.45f) / mxc; c.r *= k2; c.g *= k2; c.b *= k2; }
                float g = c.r * 0.3f + c.g * 0.6f + c.b * 0.1f;
                c = Color.Lerp(new Color(g, g, g), c, 0.85f);
                px[i] = new Color(Mathf.Pow(c.r, 0.66f) * 0.86f + 0.02f, Mathf.Pow(c.g, 0.66f) * 0.87f + 0.025f, Mathf.Pow(c.b, 0.66f) * 0.86f + 0.03f, 1f);
            }
            t.SetPixels32(px); t.Apply();
        }

        /// <summary>Faqat xarita rasmini qayta olish (buyruq qatori).</summary>
        public static void BakeBatch()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SurvivalMap.unity");
            Bake(MapHalf);
            EditorApplication.Exit(0);
        }
    }
}
