using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ZombieSurvival.Audio;
using ZombieSurvival.Core;
using ZombieSurvival.Inventory;
using ZombieSurvival.Network;
using ZombieSurvival.Objectives;
using ZombieSurvival.Player;
using ZombieSurvival.UI;
using ZombieSurvival.WaveSystem;
using ZombieSurvival.Zombies;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Barcha prefablar, materiallar va 3 ta sahnani (MainMenu, Lobby, SurvivalMap) koddan yaratadi.
    /// Menu: Zombie Survival > Build Everything. Tashqi asset (model, tekstura) bo'lmagani uchun hammasi
    /// Unity primitivlaridan quriladi; keyinroq har bir qismni haqiqiy modelga almashtirish mumkin.
    /// </summary>
    public static class GameBuilder
    {
        const string MatDir = "Assets/Art/Materials";
        const string PrefabDir = "Assets/Prefabs";
        const string SceneDir = "Assets/Scenes";

        const string ZombieDir = "Assets/Art/Zombies";
        static GameObject zombieFbx;
        static AnimatorController zombieController;
        const string RealDir = "Assets/Art/Realistic/Zombie";
        static GameObject realZombieFbx;
        static AnimatorController realZombieCtrl;

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        // ====================================================================== Kirish nuqtalari

        [MenuItem("Zombie Survival/Build Everything")]
        public static void BuildAll()
        {
            EnsureFolders();
            Mats.Clear();
            CreateMaterials();

            SetupZombieAssets();
            SetupRealisticZombie();
            var player = BuildPlayerPrefab();
            var walker = BuildZombiePrefab("Zombie_Walker", ZombieType.Walker, 1.0f, new Color(0.38f, 0.5f, 0.35f), 60f, 2.0f, 1.0f, 10f, 1.9f, 1.4f, 10, 1.55f);
            var runner = BuildZombiePrefab("Zombie_Runner", ZombieType.Runner, 0.92f, new Color(0.62f, 0.55f, 0.45f), 40f, 4.2f, 1.6f, 8f, 1.8f, 0.9f, 15, 1.45f);
            var tank = BuildZombiePrefab("Zombie_Tank", ZombieType.Tank, 1.55f, new Color(0.45f, 0.18f, 0.16f), 400f, 1.7f, 0.9f, 28f, 2.8f, 2.0f, 60, 2.4f);
            var pickup = BuildPickupPrefab();
            var director = BuildDirectorPrefab(new[] { walker, runner, tank });
            var session = BuildSessionPrefab(player, director, pickup);

            RefreshHashes(new[] { player, walker, runner, tank, pickup, director, session });

            var prefabs = new List<GameObject> { player, walker, runner, tank, pickup, director, session };
            BuildMainMenuScene(prefabs, session);
            BuildLobbyScene();
            BuildGameScene();

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene($"{SceneDir}/{SceneNames.MainMenu}.unity", true),
                new EditorBuildSettingsScene($"{SceneDir}/{SceneNames.Lobby}.unity", true),
                new EditorBuildSettingsScene($"{SceneDir}/{SceneNames.Game}.unity", true),
            };

            PlayerSettings.productName = "Zombie Survival";
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene($"{SceneDir}/{SceneNames.MainMenu}.unity");
            Debug.Log("[GameBuilder] Hamma narsa qurildi: 7 prefab, 3 sahna. MainMenu sahnasidan o'ynashni boshlang.");
        }

        /// <summary>Buyruq qatori uchun: Unity -batchmode -executeMethod ZombieSurvival.EditorTools.GameBuilder.BuildAllBatch</summary>
        /// <summary>Kenney modellarining o'lchamlarini logga yozadi (xarita masshtabini sozlash uchun).</summary>
        public static void MeasureBatch()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Art/Kenney", "Assets/Art/PolyHaven" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                var mats = new System.Text.StringBuilder();
                foreach (var m in rs[0].sharedMaterials) mats.Append(m != null ? m.shader.name + "|" + m.name + "|tex=" + (m.mainTexture != null) + ";" : "null;");
                Debug.Log($"[Measure] {path.Replace("Assets/Art/", "")} size=({b.size.x:0.00},{b.size.y:0.00},{b.size.z:0.00}) min=({b.min.x:0.00},{b.min.y:0.00},{b.min.z:0.00}) mats={mats}");
            }
        }

        public static void BuildAllBatch()
        {
            BuildAll();
            EditorApplication.Exit(0);
        }

        /// <summary>Qurilgan prefablar va sahnalarni tekshiradi (hash, havolalar). Buyruq: -executeMethod ZombieSurvival.EditorTools.GameBuilder.VerifyBatch</summary>
        [MenuItem("Zombie Survival/Verify Build")]
        public static void Verify()
        {
            int problems = 0;
            foreach (var path in new[]
            {
                $"{PrefabDir}/Players/Player.prefab", $"{PrefabDir}/Zombies/Zombie_Walker.prefab",
                $"{PrefabDir}/Zombies/Zombie_Runner.prefab", $"{PrefabDir}/Zombies/Zombie_Tank.prefab",
                $"{PrefabDir}/Items/ItemPickup.prefab", $"{PrefabDir}/Network/GameDirector.prefab",
                $"{PrefabDir}/Network/SessionManager.prefab",
            })
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var no = go != null ? go.GetComponent<NetworkObject>() : null;
                if (no == null || no.PrefabIdHash == 0) { problems++; Debug.LogError($"[Verify] {path}: NetworkObject hash = 0 yoki prefab yo'q"); }
                else Debug.Log($"[Verify] {go.name}: hash {no.PrefabIdHash}");
            }

            var scene = EditorSceneManager.OpenScene($"{SceneDir}/{SceneNames.Game}.unity");
            var refs = Object.FindFirstObjectByType<SurvivalSceneRefs>();
            if (refs == null) { problems++; Debug.LogError("[Verify] SurvivalSceneRefs yo'q"); }
            else
            {
                Debug.Log($"[Verify] playerSpawns={refs.playerSpawns.Length} zombieSpawns={refs.zombieSpawns.Length} itemSpawns={refs.itemSpawns.Length} generator={refs.generatorPoint != null} evac={refs.evacPoint != null} nav={refs.navSurface != null}");
                if (refs.itemSpawns.Length < 21) { problems++; Debug.LogError("[Verify] Buyum nuqtalari yetarli emas (kamida 21 kerak)"); }
                refs.navSurface.BuildNavMesh();
                var tri = NavMesh.CalculateTriangulation();
                Debug.Log($"[Verify] NavMesh uchburchaklar: {tri.indices.Length / 3}");
                if (tri.indices.Length < 100) { problems++; Debug.LogError("[Verify] NavMesh bo'sh"); }
                foreach (var z in refs.zombieSpawns)
                    if (!NavMesh.SamplePosition(z.position, out _, 6f, NavMesh.AllAreas)) { problems++; Debug.LogError("[Verify] Zombi nuqtasi NavMesh'da emas: " + z.name); }
                if (!NavMesh.SamplePosition(refs.evacPoint.position, out _, 6f, NavMesh.AllAreas)) { problems++; Debug.LogError("[Verify] Evakuatsiya nuqtasi NavMesh'da emas"); }
            }
            foreach (var name in new[] { SceneNames.MainMenu, SceneNames.Lobby })
                EditorSceneManager.OpenScene($"{SceneDir}/{name}.unity");
            Debug.Log(problems == 0 ? "[Verify] HAMMASI YAXSHI" : $"[Verify] {problems} ta muammo topildi");
        }

        public static void VerifyBatch()
        {
            Verify();
            EditorApplication.Exit(0);
        }

        /// <summary>ZS_SMOKE=1 bilan: MainMenu'ni ochib Play rejimiga kiradi (SmokeTest o'zi o'yinni boshlaydi va chiqadi).</summary>
        public static void PlaySmoke()
        {
            EditorSceneManager.OpenScene($"{SceneDir}/{SceneNames.MainMenu}.unity");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>Linux uchun sinov build'i (ikki jarayonli multiplayer sinovi uchun). Yo'l: env ZS_BUILD_DIR.</summary>
        public static void BuildLinuxDev()
        {
            string dir = System.Environment.GetEnvironmentVariable("ZS_BUILD_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "Build";
            Directory.CreateDirectory(dir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { $"{SceneDir}/{SceneNames.MainMenu}.unity", $"{SceneDir}/{SceneNames.Lobby}.unity", $"{SceneDir}/{SceneNames.Game}.unity" },
                locationPathName = Path.Combine(dir, "ZombieSurvival.x86_64"),
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.Development,
            });
            Debug.Log("[Build] " + report.summary.result + " " + report.summary.totalSize + " bytes");
            EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }

        // ====================================================================== Yordamchilar

        static void EnsureFolders()
        {
            foreach (var dir in new[] { MatDir, $"{PrefabDir}/Players", $"{PrefabDir}/Zombies", $"{PrefabDir}/Items", $"{PrefabDir}/Network", SceneDir, "Assets/Settings" })
                Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
        }

        static Material Mat(string name, Color color, float smoothness = 0.15f, Color? emission = null, bool unlit = false)
        {
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", color);
            m.color = color;
            if (!unlit) m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);
            Mats[name] = m;
            return m;
        }

        static Material M(string name) => Mats[name];

        static void CreateMaterials()
        {
            Mat("Ground", new Color(0.1f, 0.16f, 0.09f), 0.05f);
            Mat("Asphalt", new Color(0.08f, 0.08f, 0.09f), 0.3f);
            Mat("Concrete", new Color(0.34f, 0.34f, 0.35f), 0.1f);
            Mat("ConcreteDark", new Color(0.2f, 0.21f, 0.22f), 0.1f);
            Mat("Brick", new Color(0.36f, 0.2f, 0.16f), 0.1f);
            Mat("Wood", new Color(0.3f, 0.2f, 0.12f), 0.1f);
            Mat("Metal", new Color(0.35f, 0.37f, 0.4f), 0.5f);
            Mat("Rust", new Color(0.4f, 0.2f, 0.1f), 0.3f);
            Mat("Roof", new Color(0.12f, 0.12f, 0.13f), 0.1f);
            Mat("Window", new Color(0.03f, 0.04f, 0.05f), 0.8f);
            Mat("WindowLit", new Color(0.9f, 0.6f, 0.2f), 0.2f, new Color(0.9f, 0.5f, 0.1f) * 1.2f);
            Mat("Grass", new Color(0.12f, 0.2f, 0.1f), 0.05f);
            Mat("Foliage", new Color(0.08f, 0.2f, 0.09f), 0.05f);
            Mat("Trunk", new Color(0.18f, 0.12f, 0.08f), 0.05f);
            Mat("CarRed", new Color(0.45f, 0.1f, 0.08f), 0.4f);
            Mat("CarBlue", new Color(0.12f, 0.2f, 0.4f), 0.4f);
            Mat("CarGrey", new Color(0.3f, 0.3f, 0.32f), 0.4f);
            Mat("Lamp", new Color(1f, 0.85f, 0.55f), 0.2f, new Color(1f, 0.75f, 0.35f) * 2f);
            Mat("Generator", new Color(0.8f, 0.55f, 0.1f), 0.4f);
            Mat("GeneratorGlow", new Color(0.15f, 0.15f, 0.15f), 0.3f, Color.black);
            Mat("Helipad", new Color(0.18f, 0.2f, 0.2f), 0.3f);
            Mat("HelipadMark", new Color(0.9f, 0.9f, 0.9f), 0.2f, new Color(0.6f, 0.6f, 0.6f));
            Mat("Beam", new Color(0.2f, 1f, 0.4f, 0.35f), 0.0f, new Color(0.2f, 1f, 0.4f) * 2f, true);
            Mat("PlayerBody", Color.white, 0.2f);
            Mat("Skin", new Color(0.8f, 0.62f, 0.5f), 0.1f);
            Mat("Gun", new Color(0.12f, 0.12f, 0.14f), 0.6f);
            Mat("AxeHead", new Color(0.6f, 0.62f, 0.65f), 0.7f);
            Mat("Tracer", new Color(1f, 0.85f, 0.4f), 0f, null, true);
            Mat("Item", Color.white, 0.4f, new Color(0.5f, 0.5f, 0.5f));
            Mat("Eye", new Color(1f, 0.1f, 0.05f), 0.2f, new Color(1f, 0.1f, 0.05f) * 3f);
            Mat("Crate", new Color(0.32f, 0.24f, 0.14f), 0.1f);
            Mat("Barrel", new Color(0.15f, 0.3f, 0.45f), 0.4f);
            Mat("Tube", new Color(0.8f, 1f, 1f), 0.2f, new Color(0.7f, 1f, 0.95f) * 2.2f);
            Mat("Blood", new Color(0.22f, 0.015f, 0.015f), 0.75f);
            Mat("Floor", new Color(0.13f, 0.14f, 0.14f), 0.5f);
            Mat("LineYellow", new Color(0.65f, 0.55f, 0.18f), 0.2f);

            // Yomg'ir zarrachalari uchun shaffof material
            var rain = Mat("Rain", new Color(0.8f, 0.88f, 1f, 0.5f), 0f, null, true);
            var particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particleShader != null)
            {
                rain.shader = particleShader;
                rain.SetColor("_BaseColor", new Color(0.8f, 0.88f, 1f, 0.5f));
            }
            rain.SetFloat("_Surface", 1f);
            rain.SetFloat("_Blend", 0f);
            rain.SetFloat("_SrcBlend", 5f);
            rain.SetFloat("_DstBlend", 10f);
            rain.SetFloat("_ZWrite", 0f);
            rain.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            rain.SetOverrideTag("RenderType", "Transparent");
            rain.renderQueue = 3000;
            EditorUtility.SetDirty(rain);
            rain.SetTexture("_BaseMap", SoftTex("soft", false));
            MakeParticleMat("Mist", new Color(0.62f, 0.68f, 0.72f, 0.10f), SoftTex("soft", false));
            MakeParticleMat("Splash", new Color(0.8f, 0.88f, 1f, 0.35f), SoftTex("ring", true));
        }

        static Texture2D SoftTex(string name, bool ring)
        {
            string path = $"Assets/Art/Generated/{name}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            System.IO.Directory.CreateDirectory("Assets/Art/Generated");
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f - 0.5f, n / 2f - 0.5f)) / (n / 2f);
                    float a = ring ? Mathf.Clamp01(1f - Mathf.Abs(r - 0.7f) / 0.18f) : Mathf.Clamp01(1f - r);
                    a = ring ? a : a * a;
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            System.IO.File.WriteAllBytes(path, t.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material MakeParticleMat(string name, Color color, Texture2D tex)
        {
            var m = Mat(name, color, 0f, null, true);
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh != null) { m.shader = sh; m.SetColor("_BaseColor", color); }
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000;
            if (tex != null) m.SetTexture("_BaseMap", tex);
            EditorUtility.SetDirty(m);
            return m;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, string mat,
            bool collider = true, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = M(mat);
            if (!collider)
            {
                var c = go.GetComponent<Collider>();
                if (c != null) Object.DestroyImmediate(c);
            }
            return go;
        }

        static void SetField(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogError($"[GameBuilder] '{target.GetType().Name}.{field}' topilmadi."); return; }
            switch (value)
            {
                case int i: if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = i; else p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                case Object o: p.objectReferenceValue = o; break;
                default: Debug.LogError("[GameBuilder] Noma'lum tur: " + field); break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetArray(Object target, string field, IList<Object> values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogError($"[GameBuilder] '{target.GetType().Name}.{field}' topilmadi."); return; }
            p.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject SavePrefab(GameObject go, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>NetworkObject.GlobalObjectIdHash OnValidate paytida yaratiladi; skript orqali yaratilgan prefablar uchun uni majburlaymiz.</summary>
        static void RefreshHashes(IEnumerable<GameObject> prefabs)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            foreach (var p in prefabs)
            {
                var no = p.GetComponent<NetworkObject>();
                if (no.PrefabIdHash == 0)
                {
                    var so = new SerializedObject(no);
                    var prop = so.FindProperty("AlwaysReplicateAsRoot");
                    prop.boolValue = !prop.boolValue;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    prop.boolValue = !prop.boolValue;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(p);
                    AssetDatabase.SaveAssetIfDirty(p);
                }
                if (no.PrefabIdHash == 0)
                    Debug.LogError($"[GameBuilder] {p.name}: GlobalObjectIdHash hali 0. Prefabni Inspector'da oching va Ctrl+S bosing.");
            }
        }

        /// <summary>FBX materiallari ishonchsiz bo'lishi mumkin: tekstura nomlaridan URP Lit materiallarini o'zimiz yasaymiz.</summary>
        static void RebuildRealZombieMaterials(Renderer[] rs)
        {
            Texture2D Tex(string part, string suffix) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{RealDir}/InfectedCityMan_{part}_{suffix}.png");
            var cache = new Dictionary<string, Material>();
            foreach (var r in rs)
            {
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                {
                    string nm = arr[i] != null ? arr[i].name : "";
                    string part = nm.ToLowerInvariant().Contains("outfit") ? "City_Man_Infected_Outfit1" : "City_Infected_Man_Body1";
                    if (!cache.TryGetValue(part, out var m))
                    {
                        string path = $"{MatDir}/RealZombie_{part}.mat";
                        AssetDatabase.DeleteAsset(path);
                        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "RealZombie_" + part };
                        var bc = Tex(part, "BaseColor");
                        var nmTex = Tex(part, "Normal");
                        if (bc != null) { m.SetTexture("_BaseMap", bc); m.SetColor("_BaseColor", new Color(0.9f, 0.9f, 0.9f)); }
                        if (nmTex != null)
                        {
                            var ni = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(nmTex));
                            if (ni != null && ni.textureType != TextureImporterType.NormalMap) { ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport(); }
                            m.SetTexture("_BumpMap", nmTex); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f);
                        }
                        m.SetFloat("_Smoothness", 0.25f);
                        m.SetFloat("_Metallic", 0f);
                        AssetDatabase.CreateAsset(m, path);
                        cache[part] = m;
                    }
                    arr[i] = m;
                }
                r.sharedMaterials = arr;
            }
        }

        /// <summary>Assets/Art/Realistic/Zombie ichidagi model va animatsiyalarni topib, animator yaratadi (bo'lmasa o'tkazib yuboradi).</summary>
        static void SetupRealisticZombie()
        {
            realZombieFbx = null;
            realZombieCtrl = null;
            if (!AssetDatabase.IsValidFolder(RealDir)) return;
            string modelPath = null;
            var clipPaths = new Dictionary<string, string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { RealDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string n = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                string kind = n.Contains("idle") ? "idle" : n.Contains("walk") ? "walk" : n.Contains("run") ? "run" : n.Contains("attack") || n.Contains("punch") ? "attack" : n.Contains("death") || n.Contains("die") || n.Contains("dying") ? "die" : null;
                if (kind == null) { if (modelPath == null) modelPath = path; }
                else if (!clipPaths.ContainsKey(kind)) clipPaths[kind] = path;
            }
            if (modelPath == null) return;
            Debug.Log($"[GameBuilder] Realistik zombi topildi: {modelPath}, animatsiyalar: {string.Join(",", clipPaths.Keys)}");

            var mi0 = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            mi0.animationType = ModelImporterAnimationType.Human;
            mi0.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi0.SaveAndReimport();
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var kv in clipPaths)
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(kv.Value);
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                var cl = mi.defaultClipAnimations;
                foreach (var c in cl)
                {
                    c.loopTime = kv.Key != "die" && kv.Key != "attack";
                    // Ildiz (root) harakatini poza ichiga "pishiramiz": zombi sakramaydi, uchib ketmaydi, joyida yiqiladi
                    c.lockRootRotation = true; c.lockRootHeightY = true; c.lockRootPositionXZ = true;
                    c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true;
                }
                mi.clipAnimations = cl;
                mi.SaveAndReimport();
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(kv.Value))
                    if (o is AnimationClip ac && !ac.name.StartsWith("__preview__") && (!clips.ContainsKey(kv.Key) || ac.length > clips[kv.Key].length)) clips[kv.Key] = ac;
            }
            AnimationClip move = clips.ContainsKey("run") ? clips["run"] : clips.ContainsKey("walk") ? clips["walk"] : null;
            AnimationClip idle = clips.ContainsKey("idle") ? clips["idle"] : move;
            if (move == null) { Debug.LogWarning("[GameBuilder] Realistik zombi uchun walk/run animatsiyasi yo'q, Kenney ishlatiladi."); return; }

            string ctrlPath = $"{RealDir}/RealZombie.controller";
            AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            var sm = ctrl.layers[0].stateMachine;
            var sIdle = sm.AddState("Idle"); sIdle.motion = idle;
            var sMove = sm.AddState("Move"); sMove.motion = move;
            sm.defaultState = sIdle;
            var t1 = sIdle.AddTransition(sMove); t1.hasExitTime = false; t1.duration = 0.2f; t1.AddCondition(AnimatorConditionMode.Greater, 0.3f, "Speed");
            var t2 = sMove.AddTransition(sIdle); t2.hasExitTime = false; t2.duration = 0.2f; t2.AddCondition(AnimatorConditionMode.Less, 0.3f, "Speed");
            if (clips.ContainsKey("attack"))
            {
                var sAtk = sm.AddState("Attack"); sAtk.motion = clips["attack"];
                var ta = sm.AddAnyStateTransition(sAtk); ta.hasExitTime = false; ta.duration = 0.1f; ta.AddCondition(AnimatorConditionMode.If, 0f, "Attack"); ta.canTransitionToSelf = false;
                var tb = sAtk.AddTransition(sIdle); tb.hasExitTime = true; tb.exitTime = 0.9f; tb.duration = 0.15f;
            }
            if (clips.ContainsKey("die"))
            {
                var sDie = sm.AddState("Die"); sDie.motion = clips["die"];
                var td = sm.AddAnyStateTransition(sDie); td.hasExitTime = false; td.duration = 0.1f; td.AddCondition(AnimatorConditionMode.If, 0f, "Die"); td.canTransitionToSelf = false;
            }
            EditorUtility.SetDirty(ctrl);
            realZombieFbx = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            realZombieCtrl = ctrl;
        }

        /// <summary>Kenney "Animated Characters 3" (CC0) modelini sozlaydi va animator yaratadi. Fayllar bo'lmasa primitivlarga qaytadi.</summary>
        static void SetupZombieAssets()
        {
            zombieFbx = null;
            zombieController = null;
            string modelPath = $"{ZombieDir}/Model/characterMedium.fbx";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(modelPath) == null) { Debug.LogWarning("[GameBuilder] Kenney modeli topilmadi, primitiv zombi ishlatiladi."); return; }

            // Model: Humanoid avatar yaratadi; animatsiyalar shu avatardan foydalanadi (o'lchov birliklari mos tushadi).
            var modelImporter = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            modelImporter.animationType = ModelImporterAnimationType.Human;
            modelImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            modelImporter.SaveAndReimport();

            foreach (var path in new[] { $"{ZombieDir}/Animations/idle.fbx", $"{ZombieDir}/Animations/run.fbx" })
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; // Humanoid: klip modelga avtomatik moslanadi
                var clips = mi.defaultClipAnimations;
                foreach (var c in clips) c.loopTime = true;
                mi.clipAnimations = clips;
                mi.SaveAndReimport();
            }

            AnimationClip Clip(string file)
            {
                // FBX ichida 1 kadrli "Targeting Pose" ham bor: eng uzun klipni olamiz.
                AnimationClip best = null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath($"{ZombieDir}/Animations/{file}.fbx"))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview__") && (best == null || c.length > best.length)) best = c;
                return best;
            }
            var idle = Clip("idle");
            var run = Clip("run");
            if (idle == null || run == null) { Debug.LogWarning("[GameBuilder] Animatsiya klipi topilmadi."); return; }

            string ctrlPath = $"{ZombieDir}/ZombieAnimator.controller";
            AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var sm = ctrl.layers[0].stateMachine;
            var sIdle = sm.AddState("Idle");
            // (idle klipi endi to'g'ri tanlanadi) // idle klipi T-pose ko'rinadi: to'xtaganda sekinlashtirilgan yurish ishlatiladi
            var sRun = sm.AddState("Run");
            sRun.motion = run;
            sm.defaultState = sIdle;
            var toRun = sIdle.AddTransition(sRun);
            toRun.hasExitTime = false;
            toRun.duration = 0.15f;
            toRun.AddCondition(AnimatorConditionMode.Greater, 0.3f, "Speed");
            var toIdle = sRun.AddTransition(sIdle);
            toIdle.hasExitTime = false;
            toIdle.duration = 0.15f;
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.3f, "Speed");
            EditorUtility.SetDirty(ctrl);

            zombieFbx = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            zombieController = ctrl;
        }

        // ====================================================================== Prefablar

        const float RifleYaw = 90f; // miltiq uzun o'qi modelda X bo'ylab: kameraga qarab buriladi

        static readonly Dictionary<string, Color> GunColors = new Dictionary<string, Color>
        {
            { "purple", new Color(0.2f, 0.24f, 0.18f) }, { "yellow", new Color(0.26f, 0.27f, 0.2f) }, { "pink", new Color(0.22f, 0.22f, 0.24f) },
            { "metal", new Color(0.42f, 0.43f, 0.46f) },
        };

        /// <summary>Odam modelini (Kenney) tanaga qo'yadi va animatorni ulaydi.</summary>
        static Animator AttachCharacter(Transform parent, string skinFile, float height)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(zombieFbx);
            inst.name = "Character";
            inst.transform.SetParent(parent, false);
            var smrs = inst.GetComponentsInChildren<SkinnedMeshRenderer>();
            Bounds bounds = smrs[0].bounds;
            foreach (var r in smrs) bounds.Encapsulate(r.bounds);
            float k = height / Mathf.Max(0.01f, bounds.size.y);
            inst.transform.localScale = Vector3.one * k;
            inst.transform.localPosition = new Vector3(0f, -bounds.min.y * k, 0f);

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ZombieDir}/Skins/{skinFile}.png");
            string matPath = $"{MatDir}/Char_{skinFile}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Char_" + skinFile };
                mat.SetTexture("_BaseMap", tex);
                mat.SetFloat("_Smoothness", 0.08f);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            foreach (var r in smrs)
            {
                var arr = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
            }
            var anim = inst.GetComponent<Animator>();
            if (anim == null) anim = inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = zombieController;
            anim.applyRootMotion = false;
            return anim;
        }

        static GameObject BuildPlayerPrefab()
        {
            var root = new GameObject("Player");
            root.AddComponent<NetworkObject>();

            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.4f;

            var nt = root.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner; // o'yinchi o'z harakatini boshqaradi
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.SyncRotAngleX = false;
            nt.SyncRotAngleZ = false;
            nt.Interpolate = true;

            // Boshqalarga ko'rinadigan tana
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            Renderer tintRenderer;
            Animator bodyAnim = null;
            if (zombieFbx != null)
            {
                // Haqiqiy odam modeli (Kenney) + jamoa rangi: yelka xalta
                bodyAnim = AttachCharacter(body, "humanMaleA", 1.8f);
                var pack = Prim(PrimitiveType.Cube, "Backpack", body, new Vector3(0, 1.2f, -0.28f), new Vector3(0.38f, 0.5f, 0.2f), "PlayerBody", false);
                tintRenderer = pack.GetComponent<Renderer>();
            }
            else
            {
                var torso = Prim(PrimitiveType.Capsule, "Torso", body, new Vector3(0, 0.9f, 0), new Vector3(0.7f, 0.8f, 0.7f), "PlayerBody", false);
                Prim(PrimitiveType.Sphere, "Head", body, new Vector3(0, 1.68f, 0), new Vector3(0.32f, 0.34f, 0.32f), "Skin", false);
                tintRenderer = torso.GetComponent<Renderer>();
            }
            var worldGun = Place("PH", "bolt_action_rifle_7_62", body, new Vector3(0.28f, 1.12f, 0.35f), RifleYaw, 1f);
            if (worldGun == null) Prim(PrimitiveType.Cube, "WorldGun", body, new Vector3(0.28f, 1.15f, 0.4f), new Vector3(0.08f, 0.12f, 0.6f), "Gun", false);

            // Kamera
            var camRoot = new GameObject("CameraRoot").transform;
            camRoot.SetParent(root.transform, false);
            camRoot.localPosition = new Vector3(0, 1.6f, 0);

            var camGo = new GameObject("PlayerCamera");
            camGo.transform.SetParent(camRoot, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.07f, 0.095f, 0.105f);
            cam.enabled = false;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            var listener = camGo.AddComponent<AudioListener>();
            listener.enabled = false;

            // Fonar
            var flashGo = new GameObject("Flashlight");
            flashGo.transform.SetParent(camGo.transform, false);
            flashGo.transform.localPosition = new Vector3(0.1f, -0.1f, 0.75f); // qurol oldida: yaqin masofada qurolni yoritib yubormasin
            var flash = flashGo.AddComponent<Light>();
            flash.type = LightType.Spot;
            flash.spotAngle = 62f;
            flash.innerSpotAngle = 22f;
            flash.range = 34f;
            flash.intensity = 7f;
            flash.color = new Color(1f, 0.95f, 0.8f);
            flash.shadows = LightShadows.Soft;

            // O'zimizga ko'rinadigan qurol va bolta (viewmodel)
            var vm = new GameObject("ViewModel").transform;
            vm.SetParent(camGo.transform, false);

            var gun = new GameObject("Gun").transform;
            gun.SetParent(vm, false);
            gun.localPosition = new Vector3(0.16f, -0.19f, 0.55f);
            var gunModel = Place("PH", "bolt_action_rifle_7_62", gun, Vector3.zero, RifleYaw, 0.6f);
            if (gunModel == null) gunModel = Place("Blaster", "blasterF", gun, Vector3.zero, 0f, 0.3f);
            if (gunModel == null)
            {
                Prim(PrimitiveType.Cube, "GunBody", gun, Vector3.zero, new Vector3(0.05f, 0.09f, 0.34f), "Gun", false);
                Prim(PrimitiveType.Cube, "GunGrip", gun, new Vector3(0, -0.09f, -0.08f), new Vector3(0.045f, 0.12f, 0.06f), "Gun", false);
            }
            var muzzle = new GameObject("MuzzleFlash").transform;
            muzzle.SetParent(gun, false);
            muzzle.localPosition = new Vector3(0, 0.03f, 0.5f);
            var muzzleLight = muzzle.gameObject.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.range = 8f;
            muzzleLight.intensity = 5f;
            muzzleLight.color = new Color(1f, 0.7f, 0.3f);
            muzzleLight.enabled = false;

            var axe = new GameObject("Axe").transform;
            axe.SetParent(vm, false);
            axe.localPosition = new Vector3(0.24f, -0.3f, 0.55f);
            var cbHolder = new GameObject("CrowbarHolder").transform;
            cbHolder.SetParent(axe, false);
            cbHolder.localEulerAngles = new Vector3(-90f, 0f, 0f);
            var axeModel = Place("PH", "crowbar_01", cbHolder, Vector3.zero, 0f, 60f, 0f, 0f, true, 0.0f);
            if (axeModel != null) Debug.Log("[Builder] crowbar size " + lastSize);
            if (axeModel == null) { Object.DestroyImmediate(cbHolder.gameObject); axeModel = Place("PH", "hatchet", axe, new Vector3(0, 0.0f, 0), 0f, 1f, 0f, 0f, true, 0.22f); }
            if (axeModel == null) axeModel = Place("Survival", "tool-axe", axe, new Vector3(0, 0.0f, 0), 90f, 2.6f);
            if (axeModel == null)
            {
                Prim(PrimitiveType.Cube, "Handle", axe, new Vector3(0, 0.3f, 0), new Vector3(0.05f, 0.6f, 0.05f), "Wood", false);
                Prim(PrimitiveType.Cube, "Head", axe, new Vector3(0, 0.58f, 0.07f), new Vector3(0.03f, 0.2f, 0.3f), "AxeHead", false);
            }

            // Skriptlar
            var pc = root.AddComponent<PlayerController>();
            root.AddComponent<PlayerHealth>();
            root.AddComponent<InventoryManager>();
            root.AddComponent<PlayerStats>();
            root.AddComponent<RevivalSystem>();
            root.AddComponent<PlayerInteraction>();
            var combat = root.AddComponent<PlayerCombat>();

            SetField(pc, "cameraRoot", camRoot);
            SetField(pc, "body", body);
            SetField(pc, "playerCamera", cam);
            SetField(pc, "audioListener", listener);
            SetField(pc, "flashlight", flash);
            SetField(pc, "viewModel", vm.gameObject);
            SetArray(pc, "tintRenderers", new Object[] { tintRenderer });
            if (bodyAnim != null) SetField(pc, "bodyAnimator", bodyAnim);

            SetField(combat, "gunModel", gun);
            SetField(combat, "axeModel", axe);
            SetField(combat, "muzzleLight", muzzleLight);
            SetField(combat, "tracerMaterial", M("Tracer"));

            return SavePrefab(root, $"{PrefabDir}/Players/Player.prefab");
        }

        static GameObject BuildZombiePrefab(string name, ZombieType type, float s, Color color, float hp, float chase, float patrol,
            float dmg, float range, float cooldown, int score, float headHeight)
        {
            var root = new GameObject(name);
            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<NetworkTransform>(); // server-authoritative (standart)
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.SyncRotAngleX = false;
            nt.SyncRotAngleZ = false;

            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.4f * s;
            col.height = 1.85f * s;
            col.center = new Vector3(0, 0.92f * s, 0);

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.4f * s;
            agent.height = 1.85f * s;
            agent.speed = chase;
            agent.acceleration = 14f;
            agent.angularSpeed = 420f;
            agent.stoppingDistance = 1.0f * s;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.avoidancePriority = type == ZombieType.Tank ? 30 : 50;
            agent.enabled = false; // server OnNetworkSpawn'da yoqadi

            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);

            var renderers = new List<Object>();
            Animator zombieAnimator = null;

            if (realZombieFbx != null)
            {
                // Realistik model (Mixamo / Asset Store): o'z materiallari bilan
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(realZombieFbx);
                inst.name = "Visual";
                inst.transform.SetParent(model, false);
                var rs = inst.GetComponentsInChildren<Renderer>();
                Bounds rb = rs[0].bounds;
                foreach (var r in rs) rb.Encapsulate(r.bounds);
                float rk = (1.8f * s) / Mathf.Max(0.01f, rb.size.y);
                Debug.Log($"[GameBuilder] RealZombie bounds size={rb.size} min={rb.min} rk={rk} rootScale={inst.transform.localScale} lossy={inst.transform.lossyScale}");
                inst.transform.localScale = Vector3.one * rk;
                inst.transform.localPosition = new Vector3(0f, -rb.min.y * rk, 0f);
                // Ba'zi FBX'lar ichida Camera/Light bo'ladi: ular butun ekranni buzadi
                foreach (var cam in inst.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(cam.gameObject);
                foreach (var lt in inst.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(lt.gameObject);
                foreach (var al in inst.GetComponentsInChildren<AudioListener>(true)) Object.DestroyImmediate(al);
                RebuildRealZombieMaterials(rs);
                foreach (var r in rs) renderers.Add(r);
                zombieAnimator = inst.GetComponent<Animator>();
                if (zombieAnimator == null) zombieAnimator = inst.AddComponent<Animator>();
                zombieAnimator.runtimeAnimatorController = realZombieCtrl;
                zombieAnimator.applyRootMotion = false;
            }
            else if (zombieFbx != null)
            {
                // Haqiqiy model (Kenney, CC0): o'lchamga moslab, teri teksturasi bilan
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(zombieFbx);
                inst.name = "Visual";
                inst.transform.SetParent(model, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;

                var smrs = inst.GetComponentsInChildren<SkinnedMeshRenderer>();
                Bounds bounds = smrs[0].bounds;
                foreach (var r in smrs) bounds.Encapsulate(r.bounds);
                float k = (1.8f * s) / Mathf.Max(0.01f, bounds.size.y);
                inst.transform.localScale = Vector3.one * k;
                inst.transform.localPosition = new Vector3(0f, -bounds.min.y * k, 0f);
                Debug.Log($"[GameBuilder] {name}: model balandligi {bounds.size.y:0.00} -> masshtab {k:0.000}");

                string skinFile = type == ZombieType.Runner ? "zombieFemaleA" : "zombieMaleA";
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ZombieDir}/Skins/{skinFile}.png");
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name + "_Skin" };
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", type == ZombieType.Tank ? new Color(1f, 0.62f, 0.55f) : Color.white);
                mat.SetFloat("_Smoothness", 0.08f);
                AssetDatabase.DeleteAsset($"{MatDir}/{mat.name}.mat");
                AssetDatabase.CreateAsset(mat, $"{MatDir}/{mat.name}.mat");

                foreach (var r in smrs)
                {
                    var arr = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                    r.sharedMaterials = arr;
                    renderers.Add(r);
                }

                zombieAnimator = inst.GetComponent<Animator>();
                if (zombieAnimator == null) zombieAnimator = inst.AddComponent<Animator>();
                zombieAnimator.runtimeAnimatorController = zombieController;
                zombieAnimator.applyRootMotion = false;
            }
            else
            {
                var skin = new Color(color.r, color.g, color.b);

                // Har bir zombi o'z materialiga ega (rang urilganda o'zgaradi)
                var torso = Prim(PrimitiveType.Capsule, "Torso", model, new Vector3(0, 1.0f * s, 0), new Vector3(0.7f, 0.65f, 0.5f) * s, "PlayerBody", false);
                var head = Prim(PrimitiveType.Sphere, "Head", model, new Vector3(0, 1.72f * s, 0.05f * s), new Vector3(0.36f, 0.4f, 0.38f) * s, "PlayerBody", false);
                var armL = Prim(PrimitiveType.Cube, "ArmL", model, new Vector3(-0.38f * s, 1.38f * s, 0.35f * s), new Vector3(0.14f, 0.14f, 0.72f) * s, "PlayerBody", false);
                var armR = Prim(PrimitiveType.Cube, "ArmR", model, new Vector3(0.38f * s, 1.38f * s, 0.35f * s), new Vector3(0.14f, 0.14f, 0.72f) * s, "PlayerBody", false);
                var legL = Prim(PrimitiveType.Cube, "LegL", model, new Vector3(-0.15f * s, 0.35f * s, 0), new Vector3(0.2f, 0.7f, 0.22f) * s, "PlayerBody", false);
                var legR = Prim(PrimitiveType.Cube, "LegR", model, new Vector3(0.15f * s, 0.35f * s, 0), new Vector3(0.2f, 0.7f, 0.22f) * s, "PlayerBody", false);
                foreach (var part in new[] { torso, head, armL, armR, legL, legR })
                {
                    // Material nusxasi: ZombieType rangi
                    var r = part.GetComponent<Renderer>();
                    var inst = new Material(M("PlayerBody")) { name = name + "_" + part.name };
                    inst.SetColor("_BaseColor", skin * (part == torso ? 0.85f : 1f));
                    inst.color = skin * (part == torso ? 0.85f : 1f);
                    string p = $"{MatDir}/{inst.name}.mat";
                    AssetDatabase.CreateAsset(inst, p);
                    r.sharedMaterial = inst;
                    renderers.Add(r);
                }
                Prim(PrimitiveType.Sphere, "EyeL", model, new Vector3(-0.09f * s, 1.76f * s, 0.2f * s), Vector3.one * 0.06f * s, "Eye", false);
                Prim(PrimitiveType.Sphere, "EyeR", model, new Vector3(0.09f * s, 1.76f * s, 0.2f * s), Vector3.one * 0.06f * s, "Eye", false);


            }

            var ai = root.AddComponent<ZombieAI>();
            SetField(ai, "type", (int)type);
            SetField(ai, "maxHealth", hp);
            SetField(ai, "chaseSpeed", chase);
            SetField(ai, "patrolSpeed", patrol);
            SetField(ai, "attackDamage", dmg);
            SetField(ai, "attackRange", range);
            SetField(ai, "attackCooldown", cooldown);
            SetField(ai, "detectRange", 70f);
            SetField(ai, "headHeight", headHeight);
            SetField(ai, "scoreValue", score);
            SetField(ai, "model", model);
            if (zombieAnimator != null) SetField(ai, "animator", zombieAnimator);
            SetArray(ai, "renderers", renderers);

            return SavePrefab(root, $"{PrefabDir}/Zombies/{name}.prefab");
        }

        static GameObject BuildPickupPrefab()
        {
            var root = new GameObject("ItemPickup");
            root.AddComponent<NetworkObject>();
            var visualT = new GameObject("Visual").transform;
            visualT.SetParent(root.transform, false);
            visualT.localPosition = new Vector3(0, 0.6f, 0);
            // Har bir buyum turi uchun alohida model (ItemKind tartibida)
            var kindModels = new List<Object>();
            (string pack, string file, float scale)[] defs =
            {
                ("PH", "medical_box", 1.4f),             // Medkit
                ("PH", "metal_jerrycan", 1.3f),           // Battery (yoqilg'i)
                ("Survival", "metal-panel-screws", 1.3f),  // Metal
                ("PH", "russian_food_cans_01", 4.5f),    // Food
                (null, null, 0f),                          // Keycard (yassi kartochka)
                ("PH", "wooden_military_crate", 0.6f),   // Ammo
            };
            Renderer keycardRenderer = null;
            foreach (var d in defs)
            {
                GameObject m;
                if (d.pack == null)
                {
                    m = Prim(PrimitiveType.Cube, "Keycard", visualT, new Vector3(0, 0.1f, 0), new Vector3(0.45f, 0.03f, 0.3f), "Item", false);
                    keycardRenderer = m.GetComponent<Renderer>();
                }
                else
                {
                    var t = Place(d.pack, d.file, visualT, new Vector3(0, -0.15f, 0), 0f, d.scale);
                    m = t != null ? t.gameObject : Prim(PrimitiveType.Cube, d.file, visualT, Vector3.zero, Vector3.one * 0.4f, "Item", false);
                }
                kindModels.Add(m);
            }
            var visual = keycardRenderer.gameObject;
            var lightGo = new GameObject("Glow");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0, 0.9f, 0);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 5f;
            l.intensity = 2.5f;

            var pick = root.AddComponent<ItemPickup>();
            SetField(pick, "visual", visualT);
            SetArray(pick, "kindModels", kindModels);
            SetField(pick, "visualRenderer", visual.GetComponent<Renderer>());
            SetField(pick, "glow", l);
            return SavePrefab(root, $"{PrefabDir}/Items/ItemPickup.prefab");
        }

        static GameObject BuildDirectorPrefab(GameObject[] zombies)
        {
            var root = new GameObject("GameDirector");
            root.AddComponent<NetworkObject>();
            root.AddComponent<GameManager>();
            root.AddComponent<WaveManager>();
            var spawner = root.AddComponent<ZombieSpawner>();
            root.AddComponent<GeneratorSystem>();
            root.AddComponent<ScoreManager>();
            SetArray(spawner, "zombiePrefabs", new Object[] { zombies[0], zombies[1], zombies[2] });
            return SavePrefab(root, $"{PrefabDir}/Network/GameDirector.prefab");
        }

        static GameObject BuildSessionPrefab(GameObject player, GameObject director, GameObject pickup)
        {
            var root = new GameObject("SessionManager");
            root.AddComponent<NetworkObject>();
            var sm = root.AddComponent<SessionManager>();
            SetField(sm, "playerPrefab", player);
            SetField(sm, "directorPrefab", director);
            SetField(sm, "pickupPrefab", pickup);
            return SavePrefab(root, $"{PrefabDir}/Network/SessionManager.prefab");
        }

        // ====================================================================== Sahnalar: umumiy qismlar

        static void SetupNightLook(float fogDensity)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.07f, 0.095f, 0.105f);
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.17f, 0.21f, 0.24f);
            RenderSettings.skybox = null;
        }

        static void AddMoonLight()
        {
            var go = new GameObject("Moonlight");
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(0.5f, 0.7f, 0.85f);
            l.intensity = 1.15f;
            l.shadows = LightShadows.Soft;
            go.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        }

        static void AddPostProcessing()
        {
            string path = "Assets/Settings/NightVolume.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var vig = profile.Add<Vignette>(false);
            vig.intensity.Override(0.38f);
            vig.smoothness.Override(0.55f);
            AssetDatabase.AddObjectToAsset(vig, profile);

            var grade = profile.Add<ColorAdjustments>(false);
            grade.postExposure.Override(0.2f);
            grade.contrast.Override(20f);
            grade.saturation.Override(-32f);
            grade.colorFilter.Override(new Color(0.82f, 1f, 0.98f)); // sovuq yashil-ko'k ohang
            AssetDatabase.AddObjectToAsset(grade, profile);

            var grain = profile.Add<FilmGrain>(false);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.3f);
            AssetDatabase.AddObjectToAsset(grain, profile);

            var bloom = profile.Add<Bloom>(false);
            bloom.intensity.Override(0.9f);
            bloom.threshold.Override(1.0f);
            AssetDatabase.AddObjectToAsset(bloom, profile);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volGo = new GameObject("PostProcessing");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        static Camera AddCamera(string name, Vector3 pos, bool orbit)
        {
            var go = new GameObject(name);
            go.tag = "MainCamera";
            go.transform.position = pos;
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 65f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.04f, 0.06f);
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            go.AddComponent<AudioListener>();
            if (orbit) go.AddComponent<MenuCameraOrbit>();
            return cam;
        }

        // ====================================================================== Dunyo qurilishi


        // ====================================================================== Poly Haven PBR materiallar (CC0)

        static readonly Dictionary<string, Material> pbrCache = new Dictionary<string, Material>();

        static Material Pbr(string tex, string key, Vector2 tiling, float smooth, Color? tint = null)
        {
            if (pbrCache.TryGetValue(key, out var cached) && cached != null && AssetDatabase.Contains(cached)) return cached;
            string dir = $"Assets/Art/PolyHaven/tex/{tex}";
            var ni = AssetImporter.GetAtPath($"{dir}/{tex}_nor.jpg") as TextureImporter;
            if (ni != null && ni.textureType != TextureImporterType.NormalMap) { ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport(); }
            var d = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{tex}_diff.jpg");
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{tex}_nor.jpg");
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "PBR_" + key };
            m.SetTexture("_BaseMap", d);
            m.SetTextureScale("_BaseMap", tiling);
            if (n != null)
            {
                m.SetTexture("_BumpMap", n);
                m.SetTextureScale("_BumpMap", tiling);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Smoothness", smooth);
            m.SetColor("_BaseColor", tint ?? Color.white);
            string path = $"{MatDir}/PBR_{key}.mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            pbrCache[key] = m;
            return m;
        }

        static void SetMat(GameObject go, Material m) { if (go != null && m != null) go.GetComponent<Renderer>().sharedMaterial = m; }

        /// <summary>Tungi HDRI osmon: haqiqiy ufq, bulutlar va realistik aks (reflection).</summary>
        static void SetupSky()
        {
            string hdr = "Assets/Art/PolyHaven/hdri/blaubeuren_night_1k.hdr";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(hdr);
            if (tex == null) return;
            var sky = new Material(Shader.Find("Skybox/Panoramic")) { name = "NightSky" };
            sky.SetTexture("_MainTex", tex);
            sky.SetFloat("_Exposure", 0.55f);
            string path = $"{MatDir}/NightSky.mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(sky, path);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 0.9f;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.8f;
        }

        // ====================================================================== Kenney modellari (CC0)

        const string KDir = "Assets/Art/Kenney";
        // Modellar yo'nalishini sozlash: uy "old" tomoni +Z bo'lsa 0, aks holda yaw qo'shiladi.
        const float HouseFrontYaw = 0f;
        const float RoadAlongXYaw = 0f;
        static readonly Dictionary<string, GameObject> kCache = new Dictionary<string, GameObject>();
        static Vector3 lastSize;

        static GameObject KModel(string pack, string file)
        {
            string path = pack == "PH" ? $"Assets/Art/PolyHaven/models/{file}/{file}.fbx" : $"{KDir}/{pack}/{file}.fbx";
            if (!kCache.TryGetValue(path, out var go))
            {
                go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) Debug.LogWarning("[GameBuilder] Model topilmadi: " + path);
                kCache[path] = go;
            }
            return go;
        }

        static Bounds BoundsOf(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>
        /// FBX modelini sahnaga qo'yadi: o'lchamga ko'paytiradi, asosini yerga (y=0) va markazini (x,z) pivotga keltiradi.
        /// col>0 bo'lsa, model o'lchamining shu ulushida BoxCollider qo'shadi; colAbs>0 bo'lsa tomoni shu qiymatda (daraxt tanasi).
        /// </summary>
        static Transform Place(string pack, string file, Transform parent, Vector3 pos, float yaw, float scale,
            float col = 0f, float colAbs = 0f, bool center = true, float fitHeight = 0f)
        {
            var fbx = KModel(pack, file);
            if (fbx == null) return null;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one * scale;
            var b = BoundsOf(inst);
            if (fitHeight > 0f)
            {
                inst.transform.localScale *= fitHeight / Mathf.Max(0.001f, b.size.y);
                b = BoundsOf(inst);
            }
            inst.transform.position = new Vector3(center ? -b.center.x : 0f, -b.min.y, center ? -b.center.z : 0f);
            lastSize = b.size;

            var wrap = new GameObject(file).transform;
            wrap.SetParent(parent, false);
            wrap.localPosition = pos;
            wrap.localEulerAngles = new Vector3(0, yaw, 0);
            inst.transform.SetParent(wrap, false);

            if (col > 0f || colAbs > 0f)
            {
                var bc = wrap.gameObject.AddComponent<BoxCollider>();
                float sx = colAbs > 0f ? colAbs : b.size.x * col;
                float sz = colAbs > 0f ? colAbs : b.size.z * col;
                bc.size = new Vector3(sx, b.size.y, sz);
                bc.center = new Vector3(center ? 0f : b.center.x, b.size.y / 2f, center ? 0f : b.center.z);
            }
            return wrap;
        }

        static void Recolor(Transform t, Dictionary<string, Color> map, string tag, float smooth = 0.12f)
        {
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (arr[i] == null || !map.TryGetValue(arr[i].name, out var c)) continue;
                    string path = $"{MatDir}/{tag}_{arr[i].name}.mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null)
                    {
                        m = new Material(arr[i]) { name = tag + "_" + arr[i].name };
                        m.SetColor("_BaseColor", c);
                        m.SetFloat("_Smoothness", smooth);
                        AssetDatabase.CreateAsset(m, path);
                    }
                    arr[i] = m;
                }
                r.sharedMaterials = arr;
            }
        }

        static readonly string[] HouseCols = { "house_type01", "house_type02", "house_type03", "house_type04", "house_type05", "house_type06", "house_type07",
            "house_type08", "house_type09", "house_type10", "house_type11", "house_type12", "house_type13", "house_type14", "house_type15", "house_type16",
            "house_type17", "house_type18", "house_type19", "house_type20", "house_type21" };

        static float YawTowardRoad(Vector3 p)
        {
            // Uyning old tomoni eng yaqin yo'lga qaraydi (yo'llar x=0 va z=0 o'qlarida).
            if (Mathf.Abs(p.x) < Mathf.Abs(p.z)) return -Mathf.Sign(p.x) * 90f;
            return p.z > 0 ? 180f : 0f;
        }

        static void AddHouse(Transform parent, System.Random rng, Vector3 pos, float yaw, List<Box> boxes)
        {
            // Realistik bino: PBR g'isht/beton devorlar, tom, deraza va eshiklar (Poly Haven teksturalari)
            float w = 9f + (float)rng.NextDouble() * 5f;
            float d = 8f + (float)rng.NextDouble() * 3f;
            int floors = rng.NextDouble() < 0.45 ? 2 : 1;
            float fh = 3.2f, h = floors * fh;
            bool brick = rng.NextDouble() < 0.6;
            var wallMat = brick
                ? Pbr("broken_brick_wall", "HouseBrick", new Vector2(3f, 2f), 0.12f, new Color(0.62f, 0.55f, 0.52f))
                : Pbr("brushed_concrete_03", "HousePlaster", new Vector2(2f, 1.5f), 0.1f, new Color(0.6f, 0.6f, 0.58f));
            var roofMat = Pbr("brushed_concrete_03", "HouseRoof", new Vector2(3f, 2f), 0.1f, new Color(0.22f, 0.22f, 0.24f));
            var root = new GameObject("House").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localEulerAngles = new Vector3(0, yaw + HouseFrontYaw, 0);

            SetMat(Prim(PrimitiveType.Cube, "Walls", root, new Vector3(0, h / 2f, 0), new Vector3(w, h, d), "ConcreteDark"), wallMat);
            SetMat(Prim(PrimitiveType.Cube, "Base", root, new Vector3(0, 0.15f, 0), new Vector3(w + 0.3f, 0.3f, d + 0.3f), "ConcreteDark", false), roofMat);
            // Tom: ikki yonbosh yoki tekis tom
            if (rng.NextDouble() < 0.55)
            {
                float ang = 28f, half = d / 2f / Mathf.Cos(ang * Mathf.Deg2Rad) + 0.4f;
                float rise = Mathf.Tan(ang * Mathf.Deg2Rad) * d / 2f;
                SetMat(Prim(PrimitiveType.Cube, "RoofF", root, new Vector3(0, h + rise / 2f, d / 4f), new Vector3(w + 0.8f, 0.2f, half), "ConcreteDark", false, new Vector3(ang, 0, 0)), roofMat);
                SetMat(Prim(PrimitiveType.Cube, "RoofB", root, new Vector3(0, h + rise / 2f, -d / 4f), new Vector3(w + 0.8f, 0.2f, half), "ConcreteDark", false, new Vector3(-ang, 0, 0)), roofMat);
                SetMat(Prim(PrimitiveType.Cube, "GableF", root, new Vector3(0, h + rise / 2f - 0.05f, 0), new Vector3(w - 0.1f, rise, d - 0.1f), "ConcreteDark", false), wallMat);
            }
            else
            {
                SetMat(Prim(PrimitiveType.Cube, "Roof", root, new Vector3(0, h + 0.15f, 0), new Vector3(w + 0.5f, 0.3f, d + 0.5f), "ConcreteDark", false), roofMat);
                SetMat(Prim(PrimitiveType.Cube, "Parapet", root, new Vector3(0, h + 0.55f, d / 2f), new Vector3(w + 0.5f, 0.6f, 0.25f), "ConcreteDark", false), wallMat);
            }
            // Mo'ri
            if (rng.NextDouble() < 0.5)
                SetMat(Prim(PrimitiveType.Cube, "Chimney", root, new Vector3(w / 2f - 1.2f, h + 1.4f, -d / 4f), new Vector3(0.8f, 2.2f, 0.8f), "ConcreteDark", false), wallMat);
            // Deraza va eshik (old devor +Z, orqa devor -Z, yon devorlar)
            int cols = Mathf.Max(2, Mathf.RoundToInt(w / 3.2f));
            for (int fl = 0; fl < floors; fl++)
                for (int c = 0; c < cols; c++)
                {
                    float x = -w / 2f + (c + 0.5f) * (w / cols);
                    bool door = fl == 0 && c == cols / 2;
                    float wy = fl * fh + (door ? 1.1f : 1.8f);
                    var sz = door ? new Vector3(1.2f, 2.2f, 0.18f) : new Vector3(1.3f, 1.2f, 0.18f);
                    Prim(PrimitiveType.Cube, door ? "Door" : "Window", root, new Vector3(x, wy, d / 2f + 0.02f), sz, door ? "Rust" : "Floor", false);
                    if (!door) Prim(PrimitiveType.Cube, "Sill", root, new Vector3(x, wy - 0.68f, d / 2f + 0.1f), new Vector3(1.6f, 0.1f, 0.3f), "ConcreteDark", false);
                    if (!door && rng.NextDouble() < 0.7) Prim(PrimitiveType.Cube, "WinB", root, new Vector3(x, wy, -d / 2f - 0.02f), sz, "Floor", false);
                }
            for (int fl = 0; fl < floors; fl++)
                foreach (float sx in new[] { -w / 2f - 0.02f, w / 2f + 0.02f })
                    Prim(PrimitiveType.Cube, "WinSide", root, new Vector3(sx, fl * fh + 1.8f, 0), new Vector3(0.18f, 1.2f, 1.3f), "Floor", false);
            // Kirish zinasi
            Prim(PrimitiveType.Cube, "Step", root, new Vector3(0, 0.12f, d / 2f + 0.5f), new Vector3(2.0f, 0.24f, 1.0f), "ConcreteDark", false);

            bool swap = Mathf.Abs(Mathf.Round(yaw / 90f)) % 2 == 1;
            boxes?.Add(new Box { center = pos, half = new Vector2((swap ? d : w) / 2f + 0.5f, (swap ? w : d) / 2f + 0.5f) });
            // Deraza orqasidagi xira iliq nur
            if (rng.NextDouble() < 0.3)
            {
                var lg = new GameObject("WindowGlow");
                lg.transform.SetParent(root, false);
                lg.transform.localPosition = new Vector3(0, 2.2f, d / 2f + 1.2f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point; l.range = 7f; l.intensity = 1.2f; l.color = new Color(1f, 0.75f, 0.4f);
                l.shadows = LightShadows.None;
            }
        }

        static readonly string[] CarFiles = { "sedan", "sedan-sports", "suv", "taxi", "police", "van", "truck", "ambulance", "hatchback-sports", "delivery", "garbage-truck", "firetruck" };

        static void AddCarModel(Transform parent, System.Random rng, Vector3 pos, float yaw)
        {
            var car = Place("PH", "covered_car", parent, pos, yaw, 1f, 0.92f, 0f, true, 1.55f);
            if (car == null) car = Place("Cars", CarFiles[rng.Next(CarFiles.Length)], parent, pos, yaw, 1.9f, 0.92f);
            if (car != null && car.name != "covered_car") Weather(car, "Car", new Color(0.38f, 0.36f, 0.36f), 0.1f);
        }

        /// <summary>Multfilm ranglarini xira, eskirgan tusga o'tkazadi (material nusxasi bilan).</summary>
        /// <summary>Fasad "alpha" xaritasidan (shisha joylari) tasodifiy yonib turgan derazalar emission xaritasini yasaydi.</summary>
        static Texture2D MakeWindowEmission(string alphaPath, string diffPath, string outName, int seed)
        {
            string outPath = "Assets/Art/Generated/" + outName + ".png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
            if (existing != null) return existing;
            if (!File.Exists(alphaPath)) return null;
            var a = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            a.LoadImage(File.ReadAllBytes(alphaPath));
            int w = a.width, h = a.height;
            var ap = a.GetPixels32();
            var mask = new bool[w * h];
            for (int i = 0; i < mask.Length; i++) mask[i] = ap[i].r < 215;
            var label = new int[w * h];
            var outPx = new Color32[w * h];
            var stack = new Stack<int>();
            int id = 0;
            var rnd = new System.Random(seed);
            for (int i = 0; i < mask.Length; i++)
            {
                if (!mask[i] || label[i] != 0) continue;
                id++;
                bool on = rnd.NextDouble() < 0.5;
                bool cool = rnd.NextDouble() < 0.25;
                Color32 c = !on ? new Color32(0, 0, 0, 255) : cool ? new Color32(120, 190, 255, 255) : new Color32(255, 170, 80, 255);
                stack.Push(i); label[i] = id;
                while (stack.Count > 0)
                {
                    int k = stack.Pop();
                    outPx[k] = c;
                    int x = k % w, y = k / w;
                    if (x > 0 && mask[k - 1] && label[k - 1] == 0) { label[k - 1] = id; stack.Push(k - 1); }
                    if (x < w - 1 && mask[k + 1] && label[k + 1] == 0) { label[k + 1] = id; stack.Push(k + 1); }
                    if (y > 0 && mask[k - w] && label[k - w] == 0) { label[k - w] = id; stack.Push(k - w); }
                    if (y < h - 1 && mask[k + w] && label[k + w] == 0) { label[k + w] = id; stack.Push(k + w); }
                }
            }
            for (int i = 0; i < outPx.Length; i++) if (!mask[i]) outPx[i] = new Color32(0, 0, 0, 255);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels32(outPx);
            Directory.CreateDirectory("Assets/Art/Generated");
            File.WriteAllBytes(outPath, t.EncodeToPNG());
            AssetDatabase.ImportAsset(outPath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        static void GlowWindows(Transform t, string matKey, Texture2D emission)
        {
            if (emission == null) return;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || !m.name.ToLowerInvariant().Contains(matKey)) continue;
                    m.SetTexture("_EmissionMap", emission);
                    m.SetColor("_EmissionColor", Color.white * 1.8f);
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    EditorUtility.SetDirty(m);
                }
            }
        }

        static void Weather(Transform t, string tag, Color tint, float smooth)
        {
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (arr[i] == null || !arr[i].HasProperty("_BaseColor")) continue;
                    string path = $"{MatDir}/W{tag}_{arr[i].name}.mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null)
                    {
                        m = new Material(arr[i]) { name = "W" + tag + "_" + arr[i].name };
                        m.SetColor("_BaseColor", arr[i].GetColor("_BaseColor") * tint);
                        m.SetFloat("_Smoothness", smooth);
                        string ln = arr[i].name.ToLowerInvariant();
                        if (ln.Contains("leaves") || ln.Contains("branches") || ln.Contains("twig"))
                        {
                            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON");
                            m.SetFloat("_Cull", 0f); m.renderQueue = 2450;
                        }
                        AssetDatabase.CreateAsset(m, path);
                    }
                    arr[i] = m;
                }
                r.sharedMaterials = arr;
            }
        }

        static void AddTreeModel(Transform parent, System.Random rng, Vector3 pos)
        {
            float j = 0.8f + (float)rng.NextDouble() * 0.5f;
            float yaw = (float)rng.NextDouble() * 360f;
            var tr = Place("PH", "jacaranda_tree", parent, pos, yaw, 1f, 0f, 0.7f, true, 11f * j);
            if (tr != null) { Weather(tr, "Jac", new Color(0.4f, 0.45f, 0.4f), 0.05f); return; }
            var old = Place("Graveyard", "pine", parent, pos, yaw, 4f * j, 0f, 0.9f);
            if (old != null) Weather(old, "Tree", new Color(0.4f, 0.45f, 0.38f), 0.03f);
        }

        /// <summary>Kam poligonli yer bezaklari: yotgan daraxt, tuyagi, tosh, quruq shoxlar.</summary>
        static void AddGroundClutter(Transform parent, System.Random rng, int count, float half, List<Box> boxes, Vector3 evacPos)
        {
            string[] files = { "dead_tree_trunk_02", "tree_stump_01", "tree_stump_02", "boulder_01", "dry_branches_medium_01", "dead_tree_trunk" };
            float[] hs = { 0.9f, 0.5f, 0.5f, 1.0f, 0.3f, 0.35f };
            for (int i = 0; i < count; i++)
            {
                var p = new Vector3(((float)rng.NextDouble() * 2 - 1) * half, 0, ((float)rng.NextDouble() * 2 - 1) * half);
                if (Mathf.Abs(p.x) < 5f || Mathf.Abs(p.z) < 5f) continue; // yo'llar
                if (InsideAnyBox(boxes, p, 2f) || Vector3.Distance(p, evacPos) < 12f) continue;
                int k = rng.Next(files.Length);
                var t = Place("PH", files[k], parent, p, (float)rng.NextDouble() * 360f, 1f, 0.9f, 0f, true, hs[k]);
                if (t != null && files[k] == "dry_branches_medium_01") Weather(t, "Br", new Color(0.5f, 0.5f, 0.45f), 0.02f);
            }
        }

        static void AddLampModel(Transform parent, Vector3 pos, float yaw = 0f)
        {
            var l = new GameObject("Lamp").transform;
            l.SetParent(parent, false);
            l.localPosition = pos;
            l.localEulerAngles = new Vector3(0, yaw, 0);
            var pole = Place("PH", "street_lamp_01", l, Vector3.zero, 0f, 1.15f, 0f, 0.4f);
            if (pole == null) Place("Graveyard", "lightpost-single", l, Vector3.zero, 0f, 3.6f, 0f, 0.4f, false);
            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(l, false);
            lightGo.transform.localPosition = new Vector3(0, 4.2f, 0.2f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.78f, 0.45f);
            light.range = 18f;
            light.intensity = 3.2f;
            light.shadows = LightShadows.None;
            var fl = lightGo.AddComponent<FlickerLight>();
            bool broken = Random.value < 0.3f;
            fl.Configure(3.2f, broken ? 0.5f : 0.1f, broken ? 14f : 5f, broken);
        }

        static readonly string[] PropFiles = { "wooden_crate_01", "wooden_crate_02", "wooden_military_crate", "barrel_03", "trashbag", "old_tyre", "metal_trash_can", "fire_hydrant", "plastic_crate_01", "cardboard_box_01", "propane_tank", "hand_truck", "compost_bags", "metal_toolbox", "cement_bag", "portable_searchlight" };

        static void AddPropModels(Transform parent, System.Random rng, Vector3 around, int count, float spread)
        {
            for (int i = 0; i < count; i++)
            {
                var p = around + new Vector3((float)(rng.NextDouble() * 2 - 1) * spread, 0, (float)(rng.NextDouble() * 2 - 1) * spread);
                string f = PropFiles[rng.Next(PropFiles.Length)];
                float hgt = f.StartsWith("wooden_crate") ? 0.55f : f == "wooden_military_crate" ? 0.7f : f == "barrel_03" ? 1.0f : f == "trashbag" ? 0.8f : f == "old_tyre" ? 0.3f : f == "metal_trash_can" ? 1.1f : f == "plastic_crate_01" ? 0.4f : f == "cardboard_box_01" ? 0.5f : f == "propane_tank" ? 0.6f : f == "hand_truck" ? 1.3f : f == "compost_bags" ? 0.8f : f == "metal_toolbox" ? 0.3f : f == "cement_bag" ? 0.2f : f == "portable_searchlight" ? 0.8f : 0.9f;
                Place("PH", f, parent, p, (float)rng.NextDouble() * 360f, 1f, 0.85f, 0f, true, hgt);
            }
        }

        /// <summary>Chiziq bo'ylab devor plitkalarini tizadi va yaxlit to'siq collider qo'yadi.</summary>
        static void AddWallLine(Transform parent, string pack, string file, Vector3 a, Vector3 b, float height, float thickness = 0.8f)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            var fbx = KModel(pack, file);
            if (fbx == null) return;
            // Bitta plitka o'lchamini aniqlaymiz
            var probe = Place(pack, file, parent, Vector3.zero, 0f, 1f);
            var psz = lastSize;
            Object.DestroyImmediate(probe.gameObject);
            float k = height / psz.y;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / (psz.x * k)));
            float scale = len / n / psz.x;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg - 90f; // plitka uzun o'qi X bo'ylab
            var holder = new GameObject("Wall").transform;
            holder.SetParent(parent, false);
            for (int i = 0; i < n; i++)
            {
                Vector3 pos = a + d * ((i + 0.5f) / n);
                Place(pack, file, holder, pos, yaw, scale);
            }
            var bc = holder.gameObject.AddComponent<BoxCollider>();
            bc.center = (a + b) / 2f + Vector3.up * height / 2f;
            bool alongX = Mathf.Abs(d.x) > Mathf.Abs(d.z);
            bc.size = alongX ? new Vector3(len, height, thickness) : new Vector3(thickness, height, len);
        }

        const float FacadeYaw = 0f;
        const float FacadeOffset = 18f;
        static int brickCounter;

        static void AddBrickWall(Transform parent, Vector3 a, Vector3 b, float height, Material mat)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            bool alongX = Mathf.Abs(d.x) > Mathf.Abs(d.z);
            var w = Prim(PrimitiveType.Cube, "BrickWall", parent, (a + b) / 2f + Vector3.up * height / 2f,
                alongX ? new Vector3(len, height, 0.6f) : new Vector3(0.6f, height, len), "Brick");
            var m = new Material(mat) { name = mat.name + "_" + (brickCounter++) };
            m.SetTextureScale("_BaseMap", new Vector2(len / 3f, height / 3f));
            m.SetTextureScale("_BumpMap", new Vector2(len / 3f, height / 3f));
            string path = $"{MatDir}/{m.name}.mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            w.GetComponent<Renderer>().sharedMaterial = m;

        }

        static void AddModelCompound(Transform parent, float size, float height, float gate, string file)
        {
            float h = size / 2f;
            float g = gate / 2f;
            var brick = Pbr("broken_brick_wall", "BrickWall", Vector2.one, 0.25f, new Color(0.8f, 0.8f, 0.8f));
            foreach (var z in new[] { -h, h })
            {
                AddBrickWall(parent, new Vector3(-h, 0, z), new Vector3(-g, 0, z), height, brick);
                AddBrickWall(parent, new Vector3(g, 0, z), new Vector3(h, 0, z), height, brick);
            }
            foreach (var x in new[] { -h, h })
                AddBrickWall(parent, new Vector3(x, 0, -h), new Vector3(x, 0, h), height, brick);
        }

        /// <summary>Haqiqiy asfalt (PBR) yo'llar: chiziqlar, yo'l chetlari (bordyur) va ho'l yaltirash.</summary>
        /// <summary>Xaritaning sxematik (tushunarli) rasmi: yo'llar, binolar, qabriston, boshpana devori.</summary>
        static Texture2D MakeMapTexture(List<Box> boxes, Vector3 grave, float half)
        {
            const int N = 512;
            var px = new Color32[N * N];
            Color32 bg = new Color32(22, 30, 24, 255), road = new Color32(88, 92, 98, 255), line = new Color32(210, 190, 80, 255);
            Color32 bld = new Color32(122, 84, 64, 255), bldEdge = new Color32(190, 140, 105, 255), gy = new Color32(70, 46, 86, 255), wall = new Color32(150, 160, 150, 255);
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            System.Func<float, int> tp = w => Mathf.RoundToInt((w + half) / (2f * half) * N);
            System.Action<float, float, float, float, Color32> rect = (cx, cz, hx, hz, col) =>
            {
                int x0 = Mathf.Clamp(tp(cx - hx), 0, N - 1), x1 = Mathf.Clamp(tp(cx + hx), 0, N - 1);
                int y0 = Mathf.Clamp(tp(cz - hz), 0, N - 1), y1 = Mathf.Clamp(tp(cz + hz), 0, N - 1);
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) px[y * N + x] = col;
            };
            // zamin chegarasi
            float mh = 72f;
            rect(0, 0, mh, mh, new Color32(34, 44, 34, 255));
            // yo'llar
            rect(0, 0, 4.5f, mh, road); rect(0, 0, mh, 4.5f, road);
            for (float t = -mh + 3f; t < mh; t += 8f) { if (Mathf.Abs(t) < 6.5f) continue; rect(t, 0, 1.5f, 0.2f, line); rect(0, t, 0.2f, 1.5f, line); }
            // qabriston
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float wx = (x + 0.5f) / N * 2f * half - half, wz = (y + 0.5f) / N * 2f * half - half;
                if ((new Vector2(wx, wz) - new Vector2(grave.x, grave.z)).magnitude < 13f) px[y * N + x] = gy;
            }
            // boshpana devori (kvadrat kontur, 38 m)
            float sh = 19f;
            rect(0, -sh, sh, 0.6f, wall); rect(0, sh, sh, 0.6f, wall); rect(-sh, 0, 0.6f, sh, wall); rect(sh, 0, 0.6f, sh, wall);
            // binolar
            foreach (var b in boxes)
            {
                rect(b.center.x, b.center.z, b.half.x, b.half.y, bldEdge);
                rect(b.center.x, b.center.z, Mathf.Max(0.1f, b.half.x - 0.8f), Mathf.Max(0.1f, b.half.y - 0.8f), bld);
            }
            // yo'l ustini yana tozalash (binolar yo'lni yopib qo'ymasin): faqat markaziy chorrahani tiklaymiz
            rect(0, 0, 4.5f, 4.5f, road);
            var t2 = new Texture2D(N, N, TextureFormat.RGBA32, false);
            t2.SetPixels32(px);
            Directory.CreateDirectory("Assets/Art/Generated");
            const string path = "Assets/Art/Generated/MapSchematic.png";
            File.WriteAllBytes(path, t2.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.mipmapEnabled = false; imp.wrapMode = TextureWrapMode.Clamp; imp.filterMode = FilterMode.Bilinear; imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void AddRoads(Transform parent, int halfCount)
        {
            var roads = new GameObject("Roads").transform;
            roads.SetParent(parent, false);
            float len = halfCount * 9f * 2f + 9f;
            var asphaltX = Pbr("asphalt_02", "AsphaltX", new Vector2(len / 4f, 9f / 4f), 0.75f, new Color(0.55f, 0.55f, 0.58f));
            var asphaltZ = Pbr("asphalt_02", "AsphaltZ", new Vector2(9f / 4f, len / 4f), 0.75f, new Color(0.55f, 0.55f, 0.58f));
            var curb = Pbr("brushed_concrete_03", "Curb", new Vector2(len / 3f, 0.5f), 0.3f);
            SetMat(Prim(PrimitiveType.Cube, "RoadX", roads, new Vector3(0, 0.02f, 0), new Vector3(len, 0.04f, 9f), "Asphalt", false), asphaltX);
            SetMat(Prim(PrimitiveType.Cube, "RoadZ", roads, new Vector3(0, 0.03f, 0), new Vector3(9f, 0.04f, len), "Asphalt", false), asphaltZ);
            foreach (var side in new[] { -1f, 1f })
            {
                SetMat(Prim(PrimitiveType.Cube, "CurbX", roads, new Vector3(0, 0.07f, side * 4.9f), new Vector3(len, 0.14f, 0.8f), "Concrete", false), curb);
                SetMat(Prim(PrimitiveType.Cube, "CurbZ", roads, new Vector3(side * 4.9f, 0.07f, 0), new Vector3(0.8f, 0.14f, len), "Concrete", false), curb);
            }
            for (float t = -len / 2f + 3f; t < len / 2f; t += 8f)
            {
                if (Mathf.Abs(t) < 6.5f) continue;
                Prim(PrimitiveType.Cube, "LineX", roads, new Vector3(t, 0.055f, 0), new Vector3(3f, 0.01f, 0.18f), "LineYellow", false);
                Prim(PrimitiveType.Cube, "LineZ", roads, new Vector3(0, 0.065f, t), new Vector3(0.18f, 0.01f, 3f), "LineYellow", false);
            }
        }

        static readonly string[] DebrisFiles = { "debris", "debris-wood", "rocks", "trunk", "coffin-old" };
        static readonly string[] CarDebris = { "debris-tire", "debris-door", "debris-bumper", "debris-plate-a", "debris-door-window", "debris-spoiler-a" };

        static void AddFireBarrel(Transform parent, Vector3 pos)
        {
            Place("PH", "barrel_stove", parent, pos, 0f, 1f, 0.8f, 0f, true, 1.0f);
            var fl = new GameObject("FireLight");
            fl.transform.SetParent(parent, false);
            fl.transform.localPosition = pos + Vector3.up * 1.3f;
            var light = fl.AddComponent<Light>();
            light.type = LightType.Point; light.range = 15f; light.intensity = 3.2f; light.color = new Color(1f, 0.5f, 0.18f);
            light.shadows = LightShadows.None;
            fl.AddComponent<FlickerLight>().Configure(3.2f, 0.5f, 10f, false);
        }

        /// <summary>Vayronalik belgilari: ag'darilgan mashinalar, chiqindi, to'siqlar, yonayotgan bochkalar.</summary>
        static void AddRuinDecor(Transform parent, System.Random rng, Vector3 evacPos, List<Box> boxes)
        {
            var decor = new GameObject("RuinDecor").transform;
            decor.SetParent(parent, false);
            System.Func<float, Vector3> roadPos = off =>
            {
                bool alongX = rng.NextDouble() < 0.5;
                float t = ((float)rng.NextDouble() * 2 - 1) * 62f;
                if (Mathf.Abs(t) < 24f) t += Mathf.Sign(t == 0 ? 1 : t) * 24f;
                float o = ((float)rng.NextDouble() * 2 - 1) * off;
                return alongX ? new Vector3(t, 0, o) : new Vector3(o, 0, t);
            };
            // Chiqindi va qoldiqlar
            for (int i = 0; i < 45; i++)
            {
                var p = roadPos(9f);
                if (Vector3.Distance(p, evacPos) < 14f) continue;
                AddPropModels(decor, rng, p, 1, 0.1f);
            }
            // Yo'l to'siqlari
            for (int i = 0; i < 8; i++)
            {
                var p = roadPos(1f);
                if (Vector3.Distance(p, evacPos) < 16f) continue;
                bool nearZ = Mathf.Abs(p.x) < Mathf.Abs(p.z);
                float yaw = nearZ ? 90f : 0f;
                Place("PH", rng.NextDouble() < 0.5 ? "concrete_road_barrier" : "concrete_road_barrier_02", decor, p, yaw, 1f, 0.9f, 0f, true, 1.0f);
                if (rng.NextDouble() < 0.6) Place("PH", "old_tyre", decor, p + (nearZ ? new Vector3(2.4f, 0, 0) : new Vector3(0, 0, 2.4f)), 0f, 1f, 0f, 0f, true, 0.3f);
            }
            // Yonayotgan bochkalar
            for (int i = 0; i < 9; i++)
            {
                var p = roadPos(7f);
                if (Vector3.Distance(p, evacPos) < 16f) continue;
                if (InsideAnyBox(boxes, p, 1f)) continue;
                AddFireBarrel(decor, p);
            }
        }

        /// <summary>Boshpana ichidagi qorong'u generator xonasi: yorug'lik miltillaydi, qon izlari, quvurlar.</summary>
        static void AddGeneratorRoom(Transform parent, System.Random rng, List<Box> boxes)
        {
            var room = new GameObject("GeneratorRoom").transform;
            room.SetParent(parent, false);
            float x0 = -17f, x1 = -7f, z0 = 5f, z1 = 14f, h = 3.4f, th = 0.4f;
            var roomConcrete = Pbr("brushed_concrete_03", "RoomConcrete", new Vector2(4f, 1f), 0.3f, new Color(0.65f, 0.7f, 0.7f));
            var roomFloor = Pbr("brushed_concrete_03", "RoomFloor", new Vector2(4f, 4f), 0.55f, new Color(0.5f, 0.55f, 0.55f));
            SetMat(Prim(PrimitiveType.Cube, "Floor", room, new Vector3((x0 + x1) / 2f, 0.02f, (z0 + z1) / 2f), new Vector3(x1 - x0, 0.04f, z1 - z0), "Floor", false), roomFloor);
            SetMat(Prim(PrimitiveType.Cube, "WallW", room, new Vector3(x0, h / 2f, (z0 + z1) / 2f), new Vector3(th, h, z1 - z0 + th), "ConcreteDark"), roomConcrete);
            SetMat(Prim(PrimitiveType.Cube, "WallN", room, new Vector3((x0 + x1) / 2f, h / 2f, z1), new Vector3(x1 - x0, h, th), "ConcreteDark"), roomConcrete);
            SetMat(Prim(PrimitiveType.Cube, "WallS", room, new Vector3((x0 + x1) / 2f, h / 2f, z0), new Vector3(x1 - x0, h, th), "ConcreteDark"), roomConcrete);
            // Sharq devori: 8.0..10.6 oralig'ida eshik
            SetMat(Prim(PrimitiveType.Cube, "WallE1", room, new Vector3(x1, h / 2f, (z0 + 8f) / 2f), new Vector3(th, h, 8f - z0), "ConcreteDark"), roomConcrete);
            SetMat(Prim(PrimitiveType.Cube, "WallE2", room, new Vector3(x1, h / 2f, (10.6f + z1) / 2f), new Vector3(th, h, z1 - 10.6f), "ConcreteDark"), roomConcrete);
            SetMat(Prim(PrimitiveType.Cube, "Lintel", room, new Vector3(x1, (h + 2.5f) / 2f, 9.3f), new Vector3(th, h - 2.5f, 2.6f), "ConcreteDark"), roomConcrete);
            Prim(PrimitiveType.Cube, "Roof", room, new Vector3((x0 + x1) / 2f, h + 0.2f, (z0 + z1) / 2f), new Vector3(x1 - x0 + 1f, 0.4f, z1 - z0 + 1f), "Roof");

            // Quvurlar shift ostida
            for (int i = 0; i < 3; i++)
                Prim(PrimitiveType.Cylinder, "Pipe", room, new Vector3((x0 + x1) / 2f, h - 0.35f - i * 0.28f, z1 - 0.5f), new Vector3(0.14f, (x1 - x0) / 2f - 0.4f, 0.14f), "Metal", false, new Vector3(0, 0, 90));
            Prim(PrimitiveType.Cylinder, "PipeV", room, new Vector3(x0 + 0.6f, h / 2f, z0 + 0.6f), new Vector3(0.3f, h / 2f, 0.3f), "Rust", false);

            // Miltillovchi lyuminestsent chiroqlar
            foreach (var tx in new[] { -14f, -9.8f })
            {
                Prim(PrimitiveType.Cube, "Tube", room, new Vector3(tx, h - 0.1f, 9.5f), new Vector3(1.8f, 0.08f, 0.25f), "Tube", false);
                var lg = new GameObject("TubeLight");
                lg.transform.SetParent(room, false);
                lg.transform.localPosition = new Vector3(tx, h - 0.5f, 9.5f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point; l.range = 10f; l.intensity = 2.6f; l.color = new Color(0.65f, 1f, 0.95f);
                l.shadows = LightShadows.None;
                lg.AddComponent<FlickerLight>().Configure(2.6f, 0.35f, 12f, true);
            }

            // Qon dog'lari
            var bloodSpots = new[] { new Vector3(-12.5f, 0, 11.5f), new Vector3(-8.7f, 0, 9.4f), new Vector3(-15f, 0, 7f), new Vector3(-11f, 0, 6.5f) };
            foreach (var bp in bloodSpots)
            {
                float w = 0.9f + (float)rng.NextDouble() * 1.4f;
                Prim(PrimitiveType.Cube, "Blood", room, bp + Vector3.up * 0.045f, new Vector3(w, 0.01f, w * 0.7f), "Blood", false, new Vector3(0, (float)rng.NextDouble() * 180f, 0));
            }
            // Jihozlar
            Place("PH", "old_bed_frame", room, new Vector3(-15.6f, 0, 12.6f), 90f, 1f, 0.9f, 0f, true, 1.0f);
            Place("PH", "old_bed_frame", room, new Vector3(-12.6f, 0, 13.0f), 100f, 1f, 0.9f, 0f, true, 1.0f);
            Place("PH", "old_military_compressor", room, new Vector3(-16.2f, 0, 8.8f), 90f, 1f, 0.9f, 0f, true, 1.6f);
            Place("PH", "wooden_military_crate", room, new Vector3(-15f, 0, 5.9f), 0f, 1f, 0.9f, 0f, true, 0.8f);
            Place("PH", "wooden_crate_02", room, new Vector3(-13.6f, 0, 5.9f), 15f, 1f, 0.9f, 0f, true, 0.6f);
            Place("PH", "barrel_03", room, new Vector3(-16.2f, 0, 13.4f), 0f, 1f, 0.9f, 0f, true, 1.0f);
            Place("PH", "metal_trash_can", room, new Vector3(-8f, 0, 13f), 0f, 1f, 0.9f, 0f, true, 1.1f);
            Place("PH", "trashbag", room, new Vector3(-9f, 0, 6.2f), 0f, 1f, 0f, 0f, true, 0.8f);
            boxes.Add(new Box { center = new Vector3((x0 + x1) / 2f, 0, (z0 + z1) / 2f), half = new Vector2((x1 - x0) / 2f + 1f, (z1 - z0) / 2f + 1f) });
        }

        static void AddGraveyard(Transform parent, System.Random rng, Vector3 c, List<Box> boxes)
        {
            var g = new GameObject("Graveyard").transform;
            g.SetParent(parent, false);
            g.position = c;
            var dark = new Color(0.34f, 0.36f, 0.38f);
            var crypt = Place("Graveyard", "crypt-large", g, new Vector3(0, 0, -6), 0f, 3.5f, 0.9f);
            if (crypt != null) Weather(crypt, "Gy", dark, 0.02f);
            boxes?.Add(new Box { center = c + new Vector3(0, 0, -6), half = new Vector2(3f, 5f) });
            string[] stones = { "gravestone-cross", "gravestone-round", "gravestone-broken", "gravestone-flat", "gravestone-wide", "cross", "gravestone-bevel", "gravestone-roof" };
            for (int ix = -1; ix <= 1; ix++)
                for (int iz = 0; iz <= 2; iz++)
                {
                    if (rng.NextDouble() < 0.3) continue;
                    var p = new Vector3(ix * 4.2f + ((float)rng.NextDouble() - 0.5f), 0, iz * 4.4f + 2f);
                    var st = Place("Graveyard", stones[rng.Next(stones.Length)], g, p, ((float)rng.NextDouble() - 0.5f) * 40f, 2.4f, 0.9f);
                    if (st != null)
                    {
                        Weather(st, "Gy", dark, 0.02f);
                        st.localEulerAngles += new Vector3(((float)rng.NextDouble() - 0.5f) * 14f, 0, ((float)rng.NextDouble() - 0.5f) * 14f);
                        Prim(PrimitiveType.Cube, "Blood", g, p + new Vector3(0, 0.03f, 0.9f), new Vector3(1.0f, 0.01f, 1.8f), "Blood", false, new Vector3(0, (float)rng.NextDouble() * 180f, 0));
                    }
                }
            boxes?.Add(new Box { center = c + new Vector3(0, 0, 6), half = new Vector2(8f, 6f) });
            // Eskirgan panjara
            float hx = 8f, z0 = -1f, z1 = 13f;
            void Fence(Vector3 a2, Vector3 b2) { int before = g.childCount; AddWallLine(g, "Graveyard", "iron-fence", a2, b2, 2.4f, 0.4f); for (int i = before; i < g.childCount; i++) Weather(g.GetChild(i), "Fence", new Color(0.3f, 0.26f, 0.24f), 0.02f); }
            Fence(new Vector3(-hx, 0, z1), new Vector3(hx, 0, z1));
            Fence(new Vector3(-hx, 0, z0), new Vector3(-hx, 0, z1));
            Fence(new Vector3(hx, 0, z0), new Vector3(hx, 0, z1));
            Fence(new Vector3(-hx, 0, z0), new Vector3(-2.5f, 0, z0));
            Fence(new Vector3(2.5f, 0, z0), new Vector3(hx, 0, z0));
            // Haqiqiy haykal va quruq daraxt qoldiqlari
            Place("PH", "gothic_statue", g, new Vector3(0, 0, 7f), 180f, 1f, 0.9f, 0f, true, 2.4f);
            Place("PH", "tree_stump_01", g, new Vector3(-6f, 0, 4f), 40f, 1f, 0.9f, 0f, true, 0.7f);
            Place("PH", "tree_stump_02", g, new Vector3(6.2f, 0, 9f), 120f, 1f, 0.9f, 0f, true, 0.6f);
            Place("PH", "dead_tree_trunk_02", g, new Vector3(5f, 0, 2f), 70f, 1f, 0.9f, 0f, true, 0.9f);
            Place("PH", "dry_branches_medium_01", g, new Vector3(-5f, 0, 10f), 10f, 1f, 0f, 0f, true, 0.4f);
            // O'lik, tik turgan daraxt tanalari (yiqilgan yog'och ag'darilib, qora siluet)
            foreach (var tp in new[] { new Vector3(-7f, 0, 0.5f), new Vector3(7f, 0, 11.5f), new Vector3(-7.2f, 0, 12f), new Vector3(7.4f, 0, 1f) })
            {
                var tr = Place("PH", "dead_tree_trunk_02", g, tp, 0f, 1f, 0f, 0.8f, true, 1.0f);
                if (tr == null) continue;
                float len = lastSize.x;
                tr.localEulerAngles = new Vector3(((float)rng.NextDouble() - 0.5f) * 10f, (float)rng.NextDouble() * 360f, 90f + ((float)rng.NextDouble() - 0.5f) * 12f);
                tr.localPosition = tp + Vector3.up * (len * 0.5f - 0.2f);
                Weather(tr, "Snag", new Color(0.35f, 0.33f, 0.32f), 0.02f);
            }
            // Dahmaning ichida va oldida qonli-qizil nur
            var redGo = new GameObject("CryptGlow");
            redGo.transform.SetParent(g, false);
            redGo.transform.localPosition = new Vector3(0, 1.6f, -3.2f);
            var redL = redGo.AddComponent<Light>();
            redL.type = LightType.Point; redL.range = 11f; redL.intensity = 2.4f; redL.color = new Color(0.9f, 0.1f, 0.06f);
            redL.shadows = LightShadows.None;
            redGo.AddComponent<FlickerLight>().Configure(2.4f, 0.6f, 4f, true);
            // Sovuq, titroq yashil-ko'k chiroqlar (shamlar emas)
            foreach (var lp in new[] { new Vector3(-4f, 1.2f, 3f), new Vector3(4.5f, 1.0f, 7f), new Vector3(0f, 2.2f, -2f), new Vector3(-6f, 1.0f, 10f) })
            {
                var fl = new GameObject("GhostLight");
                fl.transform.SetParent(g, false);
                fl.transform.localPosition = lp;
                var lt = fl.AddComponent<Light>();
                lt.type = LightType.Point; lt.range = 9f; lt.intensity = 1.6f; lt.color = new Color(0.35f, 0.9f, 0.7f);
                lt.shadows = LightShadows.None;
                fl.AddComponent<FlickerLight>().Configure(1.6f, 0.8f, 6f, true);
            }
            // Yerdagi tuman
            var mist = new GameObject("GroundMist");
            mist.transform.SetParent(g, false);
            mist.transform.localPosition = new Vector3(0, 0.9f, 5f);
            var mp = mist.AddComponent<ParticleSystem>();
            var mm = mp.main;
            mm.loop = true; mm.startLifetime = 9f; mm.startSpeed = 0.15f;
            mm.startSize = new ParticleSystem.MinMaxCurve(6f, 10f);
            mm.startColor = new Color(0.6f, 0.7f, 0.72f, 0.3f);
            mm.maxParticles = 160;
            mm.simulationSpace = ParticleSystemSimulationSpace.World;
            var me = mp.emission; me.rateOverTime = 16f;
            var ms = mp.shape; ms.shapeType = ParticleSystemShapeType.Box; ms.scale = new Vector3(18f, 0.6f, 18f);
            var mcol = mp.colorOverLifetime; mcol.enabled = true;
            var mg = new Gradient();
            mg.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                       new[] { new GradientAlphaKey(0f, 0), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1) });
            mcol.color = mg;
            var mr = mist.GetComponent<ParticleSystemRenderer>();
            mr.sharedMaterial = M("Mist");
            mr.renderMode = ParticleSystemRenderMode.Billboard;
        }

        struct Box { public Vector3 center; public Vector2 half; }

        static void AddBuilding(Transform parent, System.Random rng, Vector3 pos, float w, float d, float h, string wall, List<Box> boxes)
        {
            var b = new GameObject("Building").transform;
            b.SetParent(parent, false);
            b.localPosition = pos;
            Prim(PrimitiveType.Cube, "Walls", b, new Vector3(0, h / 2f, 0), new Vector3(w, h, d), wall);
            Prim(PrimitiveType.Cube, "Roof", b, new Vector3(0, h + 0.15f, 0), new Vector3(w + 0.6f, 0.3f, d + 0.6f), "Roof");
            // Derazalar: ko'pi qorong'u, ba'zilari xira yonib turadi
            int rows = Mathf.Max(1, (int)(h / 3.2f));
            int cols = Mathf.Max(1, (int)(w / 3f));
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    float x = -w / 2f + (c + 0.5f) * (w / cols);
                    float y = 1.8f + r * 3.2f;
                    if (y > h - 0.8f) continue;
                    string wm = rng.NextDouble() < 0.12 ? "WindowLit" : "Window";
                    Prim(PrimitiveType.Cube, "Window", b, new Vector3(x, y, -d / 2f - 0.02f), new Vector3(1.1f, 1.3f, 0.06f), wm, false);
                    Prim(PrimitiveType.Cube, "Window", b, new Vector3(x, y, d / 2f + 0.02f), new Vector3(1.1f, 1.3f, 0.06f), "Window", false);
                }
            }
            boxes?.Add(new Box { center = pos, half = new Vector2(w / 2f, d / 2f) });
        }

        static void AddCar(Transform parent, Vector3 pos, float yaw, string paint)
        {
            var c = new GameObject("Car").transform;
            c.SetParent(parent, false);
            c.localPosition = pos;
            c.localEulerAngles = new Vector3(0, yaw, 0);
            Prim(PrimitiveType.Cube, "Body", c, new Vector3(0, 0.7f, 0), new Vector3(1.9f, 0.9f, 4.3f), paint);
            Prim(PrimitiveType.Cube, "Cabin", c, new Vector3(0, 1.4f, -0.2f), new Vector3(1.7f, 0.7f, 2.2f), "Window");
            foreach (var wx in new[] { -0.95f, 0.95f })
                foreach (var wz in new[] { -1.4f, 1.4f })
                    Prim(PrimitiveType.Cylinder, "Wheel", c, new Vector3(wx, 0.35f, wz), new Vector3(0.7f, 0.12f, 0.7f), "Roof", false, new Vector3(0, 0, 90));
        }

        static void AddTree(Transform parent, Vector3 pos, float scale)
        {
            var t = new GameObject("Tree").transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            Prim(PrimitiveType.Cylinder, "Trunk", t, new Vector3(0, 1.8f * scale, 0), new Vector3(0.5f, 1.8f, 0.5f) * scale, "Trunk");
            Prim(PrimitiveType.Sphere, "Crown", t, new Vector3(0, 4.4f * scale, 0), new Vector3(3.6f, 3.2f, 3.6f) * scale, "Foliage", false);
        }

        static void AddLamp(Transform parent, Vector3 pos)
        {
            var l = new GameObject("Lamp").transform;
            l.SetParent(parent, false);
            l.localPosition = pos;
            Prim(PrimitiveType.Cylinder, "Pole", l, new Vector3(0, 2.2f, 0), new Vector3(0.18f, 2.2f, 0.18f), "Metal");
            Prim(PrimitiveType.Sphere, "Bulb", l, new Vector3(0, 4.5f, 0), Vector3.one * 0.5f, "Lamp", false);
            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(l, false);
            lightGo.transform.localPosition = new Vector3(0, 4.4f, 0);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.78f, 0.45f);
            light.range = 18f;
            light.intensity = 3.2f;
            light.shadows = LightShadows.None;
        }

        static void AddCompound(Transform parent, float size, float height, float gate, string mat)
        {
            float h = size / 2f;
            float seg = (size - gate) / 2f;
            // Janub va shimol devorlari darvoza oralig'i bilan
            foreach (var z in new[] { -h, h })
            {
                Prim(PrimitiveType.Cube, "WallSeg", parent, new Vector3(-(gate / 2f + seg / 2f), height / 2f, z), new Vector3(seg, height, 1f), mat);
                Prim(PrimitiveType.Cube, "WallSeg", parent, new Vector3(gate / 2f + seg / 2f, height / 2f, z), new Vector3(seg, height, 1f), mat);
            }
            // G'arb va sharq devorlari yaxlit
            foreach (var x in new[] { -h, h })
                Prim(PrimitiveType.Cube, "WallSide", parent, new Vector3(x, height / 2f, 0), new Vector3(1f, height, size), mat);
        }

        static void AddProps(Transform parent, System.Random rng, Vector3 around, int count, float spread)
        {
            for (int i = 0; i < count; i++)
            {
                var p = around + new Vector3((float)(rng.NextDouble() * 2 - 1) * spread, 0, (float)(rng.NextDouble() * 2 - 1) * spread);
                if (rng.NextDouble() < 0.5)
                    Prim(PrimitiveType.Cube, "Crate", parent, p + Vector3.up * 0.5f, new Vector3(1f, 1f, 1f), "Crate", true, new Vector3(0, (float)rng.NextDouble() * 90f, 0));
                else
                    Prim(PrimitiveType.Cylinder, "Barrel", parent, p + Vector3.up * 0.55f, new Vector3(0.8f, 0.55f, 0.8f), "Barrel");
            }
        }

        static bool InsideAnyBox(List<Box> boxes, Vector3 p, float margin)
        {
            foreach (var b in boxes)
                if (Mathf.Abs(p.x - b.center.x) < b.half.x + margin && Mathf.Abs(p.z - b.center.z) < b.half.y + margin) return true;
            return false;
        }

        // ====================================================================== MainMenu va Lobby

        static void BuildBackdrop(bool withSun)
        {
            SetupNightLook(0.02f);
            if (withSun) AddMoonLight();
            var root = new GameObject("Backdrop").transform;
            var rng = new System.Random(7);
            Prim(PrimitiveType.Cube, "Ground", root, new Vector3(0, -0.5f, 0), new Vector3(220, 1, 220), "Ground");
            AddRoads(root, 8);
            AddModelCompound(root, 30f, 3.4f, 9f, "brick-wall");
            AddHouse(root, rng, new Vector3(0, 0, -6), 0f, null);
            AddLampModel(root, new Vector3(-8, 0, 6));
            AddLampModel(root, new Vector3(9, 0, -9));
            AddLampModel(root, new Vector3(0, 0, 18));
            foreach (var sx in new[] { -1f, 1f })
                foreach (var t in new[] { 28f, 43f, 58f })
                {
                    var p1 = new Vector3(sx * 15f, 0, t);
                    var p2 = new Vector3(t, 0, sx * 15f);
                    AddHouse(root, rng, p1, YawTowardRoad(p1), null);
                    AddHouse(root, rng, p2, YawTowardRoad(p2), null);
                    var p3 = new Vector3(sx * 15f, 0, -t);
                    AddHouse(root, rng, p3, YawTowardRoad(p3), null);
                    var p4 = new Vector3(-t, 0, sx * 15f);
                    AddHouse(root, rng, p4, YawTowardRoad(p4), null);
                }
            AddCarModel(root, rng, new Vector3(-6, 0, 22), 20f);
            AddCarModel(root, rng, new Vector3(3, 0, 30), -8f);
            for (int i = 0; i < 28; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 22f + (float)rng.NextDouble() * 38f;
                var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                if (Mathf.Abs(p.x) < 8f || Mathf.Abs(p.z) < 8f) continue;
                if (Mathf.Abs(Mathf.Abs(p.x) - 15f) < 9f && Mathf.Abs(p.z) > 22f) continue;
                if (Mathf.Abs(Mathf.Abs(p.z) - 15f) < 9f && Mathf.Abs(p.x) > 22f) continue;
                AddTreeModel(root, rng, p);
            }
            AddPostProcessing();
        }

        static void BuildMainMenuScene(List<GameObject> prefabs, GameObject sessionPrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildBackdrop(true);
            AddCamera("Main Camera", new Vector3(0, 9, 26), true);

            // Tarmoq: NetworkManager + UnityTransport + bizning NetworkManagerController
            var nmGo = new GameObject("NetworkManager");
            var nm = nmGo.AddComponent<NetworkManager>();
            var utp = nmGo.AddComponent<UnityTransport>();
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = utp,
                PlayerPrefab = null,
                ConnectionApproval = true,
                EnableSceneManagement = true,
                TickRate = 30,
            };
            nm.RunInBackground = true;
            var ctrl = nmGo.AddComponent<NetworkManagerController>();
            SetArray(ctrl, "networkPrefabs", prefabs.ConvertAll(p => (Object)p));
            SetField(ctrl, "sessionManagerPrefab", sessionPrefab);

            var ui = new GameObject("MainMenuUI");
            ui.AddComponent<MainMenuUI>();
            var audio = new GameObject("AudioManager");
            audio.AddComponent<AudioManager>();

            EditorSceneManager.SaveScene(scene, $"{SceneDir}/{SceneNames.MainMenu}.unity");
        }

        static void BuildLobbyScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildBackdrop(true);
            AddCamera("Main Camera", new Vector3(0, 8, 24), true);
            new GameObject("LobbyUI").AddComponent<LobbyUI>();
            new GameObject("AudioManager").AddComponent<AudioManager>();
            EditorSceneManager.SaveScene(scene, $"{SceneDir}/{SceneNames.Lobby}.unity");
        }

        // ====================================================================== O'yin sahnasi

        static void BuildGameScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupNightLook(0.02f);
            SetupSky();
            AddMoonLight();
            AddPostProcessing();

            var world = new GameObject("World").transform;
            var boxes = new List<Box>();
            var rng = new System.Random(2026);

            const float mapHalf = 72f;

            // Zamin va yo'llar
            SetMat(Prim(PrimitiveType.Cube, "Ground", world, new Vector3(0, -0.5f, 0), new Vector3(mapHalf * 2 + 20, 1, mapHalf * 2 + 20), "Ground"),
                Pbr("brown_mud_02", "Mud", new Vector2(45f, 45f), 0.2f, new Color(0.45f, 0.5f, 0.42f)));
            AddRoads(world, 8);

            // Xarita chegarasi (o'yinchi va zombi chiqib ketmasligi uchun)
            foreach (var z in new[] { -mapHalf, mapHalf })
                Prim(PrimitiveType.Cube, "Border", world, new Vector3(0, 4, z), new Vector3(mapHalf * 2 + 4, 8, 2), "ConcreteDark");
            foreach (var x in new[] { -mapHalf, mapHalf })
                Prim(PrimitiveType.Cube, "Border", world, new Vector3(x, 4, 0), new Vector3(2, 8, mapHalf * 2 + 4), "ConcreteDark");

            // Boshpana (baza): devor, bino, generator, chiroqlar
            var baseRoot = new GameObject("Shelter").transform;
            baseRoot.SetParent(world, false);
            AddModelCompound(baseRoot, 38f, 3.6f, 9f, "brick-wall");
            // Asosiy bino va chodirlar
            var mainHouse = Place("Suburban", "house_type08", baseRoot, new Vector3(0, 0, -12), 0f + HouseFrontYaw, 8f, 0.9f);
            boxes.Add(new Box { center = new Vector3(0, 0, -12), half = new Vector2(lastSize.x / 2f, lastSize.z / 2f) });
            foreach (var tp in new[] { new Vector3(-13, 0, -5), new Vector3(13, 0, -4) })
            {
                Place("Survival", "tent", baseRoot, tp, 20f, 5.5f, 0.9f);
                boxes.Add(new Box { center = tp, half = new Vector2(2.2f, 2.2f) });
            }
            var campPos = new Vector3(6, 0, 8);
            Place("Survival", "campfire-pit", baseRoot, campPos, 0f, 6f);
            var campGo = new GameObject("CampfireLight");
            campGo.transform.SetParent(baseRoot, false);
            campGo.transform.localPosition = campPos + Vector3.up * 1.2f;
            var campLight = campGo.AddComponent<Light>();
            campLight.type = LightType.Point; campLight.range = 16f; campLight.intensity = 3.5f; campLight.color = new Color(1f, 0.55f, 0.2f);
            campLight.shadows = LightShadows.None;
            campGo.AddComponent<FlickerLight>().Configure(3.5f, 0.45f, 9f, false);
            Place("Survival", "signpost", baseRoot, new Vector3(5, 0, 17), 0f, 6f);
            foreach (var lp in new[] { new Vector3(-4, 0, 8), new Vector3(8, 0, 8), new Vector3(-8, 0, -2), new Vector3(8, 0, -2), new Vector3(0, 0, 16), new Vector3(0, 0, -17) })
                AddLampModel(baseRoot, lp);

            // Generator
            var gen = new GameObject("Generator").transform;
            gen.SetParent(baseRoot, false);
            gen.localPosition = new Vector3(-10, 0, 9);
            // Haqiqiy generator modeli (Poly Haven) + zaxira kompressor
            var genModel = Place("PH", "portable_generator", gen, Vector3.zero, 0f, 1f, 0.9f, 0f, true, 1.5f);
            if (genModel == null)
                Prim(PrimitiveType.Cube, "Body", gen, new Vector3(0, 0.95f, 0), new Vector3(2.6f, 1.4f, 1.5f), "Rust");
            Place("PH", "old_military_compressor", gen, new Vector3(2.2f, 0, 0.3f), 200f, 1f, 0.9f, 0f, true, 1.5f);
            var glow = Prim(PrimitiveType.Cube, "Panel", gen, new Vector3(0, 1.75f, -0.4f), new Vector3(0.9f, 0.14f, 0.5f), "GeneratorGlow", false);
            glow.GetComponent<Renderer>().sharedMaterial = M("GeneratorGlow");
            var genLightGo = new GameObject("GeneratorLight");
            genLightGo.transform.SetParent(gen, false);
            genLightGo.transform.localPosition = new Vector3(0, 3.2f, -1f);
            var genLight = genLightGo.AddComponent<Light>();
            genLight.type = LightType.Point;
            genLight.color = new Color(0.4f, 1f, 0.5f);
            genLight.range = 16f;
            genLight.intensity = 4f;
            genLight.enabled = false;
            boxes.Add(new Box { center = baseRoot.TransformPoint(gen.localPosition), half = new Vector2(1.5f, 1f) });
            gen.localEulerAngles = new Vector3(0, -90f, 0); // panel eshikka qaraydi
            Place("PH", "barrel_03", gen, new Vector3(-2.2f, 0, -0.9f), 0f, 1f, 0.9f, 0f, true, 1.0f);
            Place("PH", "wooden_military_crate", gen, new Vector3(-2.3f, 0, 0.7f), 80f, 1f, 0.9f, 0f, true, 0.8f);
            AddGeneratorRoom(baseRoot, rng, boxes);

            // Evakuatsiya nuqtasi (vertolyot maydoni)
            Vector3 evacPos = new Vector3(50, 0, 50);
            var evac = new GameObject("EvacPoint").transform;
            evac.SetParent(world, false);
            evac.position = evacPos;
            Prim(PrimitiveType.Cylinder, "Pad", evac, new Vector3(0, 0.1f, 0), new Vector3(15f, 0.1f, 15f), "Helipad", false);
            Prim(PrimitiveType.Cube, "MarkH1", evac, new Vector3(-1.5f, 0.22f, 0), new Vector3(0.5f, 0.05f, 4f), "HelipadMark", false);
            Prim(PrimitiveType.Cube, "MarkH2", evac, new Vector3(1.5f, 0.22f, 0), new Vector3(0.5f, 0.05f, 4f), "HelipadMark", false);
            Prim(PrimitiveType.Cube, "MarkH3", evac, new Vector3(0, 0.22f, 0), new Vector3(3.5f, 0.05f, 0.5f), "HelipadMark", false);
            var beam = Prim(PrimitiveType.Cylinder, "Beam", evac, new Vector3(0, 25f, 0), new Vector3(10f, 25f, 10f), "Beam", false);
            var evacLightGo = new GameObject("EvacLight");
            evacLightGo.transform.SetParent(evac, false);
            evacLightGo.transform.localPosition = new Vector3(0, 6f, 0);
            var evacLight = evacLightGo.AddComponent<Light>();
            evacLight.type = LightType.Point;
            evacLight.color = new Color(0.3f, 1f, 0.5f);
            evacLight.range = 30f;
            evacLight.intensity = 6f;
            evacLight.enabled = false;
            boxes.Add(new Box { center = evacPos, half = new Vector2(12, 12) });
            // Maydon belgisi har doim ko'rinsin: xira chiroq
            foreach (var corner in new[] { new Vector3(-7, 0, -7), new Vector3(7, 0, -7), new Vector3(-7, 0, 7), new Vector3(7, 0, 7) })
                Prim(PrimitiveType.Sphere, "PadLamp", evac, corner + Vector3.up * 0.4f, Vector3.one * 0.5f, "Lamp", false);

            // Tashqi uylar: yo'llar bo'ylab qatorlar + ichki kvartallar
            var ruins = new GameObject("Houses").transform;
            ruins.SetParent(world, false);
            var graveCenter = new Vector3(-50f, 0f, -52f);
            var spots = new List<Vector3>();
            foreach (var t in new[] { 30f, 45f, 60f })
                foreach (var sgn in new[] { -1f, 1f })
                    foreach (var off in new[] { -15f, 15f })
                    {
                        spots.Add(new Vector3(off, 0, sgn * t));
                        spots.Add(new Vector3(sgn * t, 0, off));
                    }
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -1f, 1f })
                {
                    spots.Add(new Vector3(sx * 34f, 0, sz * 34f));
                    spots.Add(new Vector3(sx * 52f, 0, sz * 30f));
                    spots.Add(new Vector3(sx * 30f, 0, sz * 52f));
                }
            // Yo'l bo'ylab katta fasadlar (Poly Haven): har yo'lning ikki tomonida bittadan
            int facN = 0;
            foreach (var arm in new[] { 0, 1, 2, 3 })
                foreach (var side in new[] { -1f, 1f })
                {
                    var dir = arm == 0 ? new Vector3(0, 0, 1) : arm == 1 ? new Vector3(0, 0, -1) : arm == 2 ? new Vector3(1, 0, 0) : new Vector3(-1, 0, 0);
                    var perp = new Vector3(dir.z, 0, -dir.x);
                    var fp = dir * 50f + perp * side * FacadeOffset;
                    if (Vector3.Distance(fp, evacPos) < 30f || Vector3.Distance(fp, graveCenter) < 30f) continue;
                    string fac = (facN++ % 3 == 2) ? "modular_factory_facade" : "modular_urban_apartments_facade";
                    var ft = Place("PH", fac, ruins, fp, YawTowardRoad(fp) + FacadeYaw, 1f, 0.9f, 0f, true);
                    if (ft == null) continue;
                    Weather(ft, "Fac" + (fac.Contains("factory") ? "F" : "A"), new Color(0.6f, 0.58f, 0.58f), 0.06f);
                    {
                        bool isF = fac.Contains("factory");
                        string td = "Assets/Art/PolyHaven/models/" + fac + "/textures/";
                        string an = isF ? "modular_factory_facade_windows_alpha_1k.png" : "modular_urban_apartments_facade_objects_alpha_1k.png";
                        var em = MakeWindowEmission(td + an, null, isF ? "WinEmissionF" : "WinEmissionA", isF ? 11 : 7);
                        GlowWindows(ft, isF ? "windows" : "objects", em);
                    }
                    // Fasad orqasi ichi bo'sh: yopiq beton hajm qo'yamiz, orqadan qarasa ham bino ko'rinadi
                    float fh2 = fac.Contains("factory") ? 29f : 17f, fw2 = fac.Contains("factory") ? 53f : 51.5f;
                    var back = Prim(PrimitiveType.Cube, "FacadeBack", ft, new Vector3(0, fh2 / 2f - 2f, -0.9f), new Vector3(fw2 - 0.6f, fh2, 4.6f), "ConcreteDark", false);
                    SetMat(back, Pbr("brushed_concrete_03", "FacBack", new Vector2(8f, 3f), 0.1f, new Color(0.3f, 0.3f, 0.32f)));
                    // Derazalardan chiqayotgandek xira iliq nur (soyasiz, kam sonli, ba'zilari miltillaydi)
                    var towardRoad = -perp * side;
                    int lc = 0;
                    for (float along = -20f; along <= 20f; along += 10f)
                        foreach (float hh in new[] { 3.2f, 8.5f })
                        {
                            if (rng.NextDouble() < 0.4) continue;
                            var lg = new GameObject("WindowGlow" + (lc++));
                            lg.transform.SetParent(ruins, false);
                            lg.transform.localPosition = fp + perp * along + towardRoad * 1.2f + Vector3.up * hh;
                            var wl = lg.AddComponent<Light>();
                            wl.type = LightType.Point; wl.range = 13f; wl.intensity = 4.5f; wl.shadows = LightShadows.None;
                            wl.color = rng.NextDouble() < 0.3 ? new Color(0.55f, 0.8f, 1f) : new Color(1f, 0.72f, 0.38f);
                            if (rng.NextDouble() < 0.35) lg.AddComponent<FlickerLight>().Configure(4.5f, 0.7f, 6f, true);
                        }
                    bool alongX = Mathf.Abs(dir.x) > 0.5f;
                    boxes.Add(new Box { center = fp, half = alongX ? new Vector2(27f, 5f) : new Vector2(5f, 27f) });
                }
            foreach (var p in spots)
            {
                if (Mathf.Abs(Mathf.Abs(p.x) - 15f) < 0.1f || Mathf.Abs(Mathf.Abs(p.z) - 15f) < 0.1f) continue; // fasadlar o'rni
                if (Vector3.Distance(p, evacPos) < 24f) continue;
                if (Vector3.Distance(p, graveCenter) < 26f) continue;
                if (rng.NextDouble() < 0.12) continue; // ba'zi uchastkalar bo'sh
                AddHouse(ruins, rng, p, YawTowardRoad(p), boxes);
            }
            AddGraveyard(world, rng, graveCenter, boxes);
            // Uylar atrofida butaforlar
            for (int i = 0; i < 18; i++)
            {
                var p = spots[rng.Next(spots.Count)] + new Vector3((float)rng.NextDouble() * 12f - 6f, 0, (float)rng.NextDouble() * 12f - 6f);
                if (Mathf.Abs(p.x) < 7f || Mathf.Abs(p.z) < 7f) continue;
                if (InsideAnyBox(boxes, p, 0.5f)) continue;
                if (Vector3.Distance(p, evacPos) < 22f) continue;
                AddPropModels(ruins, rng, p, 1, 0.5f);
            }

            // Mashinalar (yo'llar bo'ylab)
            var cars = new GameObject("Cars").transform;
            cars.SetParent(world, false);
            for (int i = 0; i < 6; i++)
            {
                bool alongX = i % 2 == 0;
                float t = ((float)rng.NextDouble() * 2 - 1) * 60f;
                if (Mathf.Abs(t) < 24f) t += Mathf.Sign(t) * 24f; // bazaga yaqin emas
                float off = ((float)rng.NextDouble() * 2 - 1) * 2.4f;
                var pos = alongX ? new Vector3(t, 0, off) : new Vector3(off, 0, t);
                if (Vector3.Distance(pos, evacPos) < 14f) continue;
                AddCarModel(cars, rng, pos, (alongX ? 90f : 0f) + ((float)rng.NextDouble() * 30f - 15f) + (rng.NextDouble() < 0.5 ? 180f : 0f));
            }
            // To'siqlar: konus va g'ildiraklar
            for (int i = 0; i < 10; i++)
            {
                bool alongX = rng.NextDouble() < 0.5;
                float t = ((float)rng.NextDouble() * 2 - 1) * 60f;
                if (Mathf.Abs(t) < 24f) continue;
                var pos = alongX ? new Vector3(t, 0, ((float)rng.NextDouble() * 2 - 1) * 3.5f) : new Vector3(((float)rng.NextDouble() * 2 - 1) * 3.5f, 0, t);
                
            }

            AddRuinDecor(world, rng, evacPos, boxes);

            // Daraxtlar
            var trees = new GameObject("Trees").transform;
            trees.SetParent(world, false);
            for (int i = 0; i < 10; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 22f + (float)rng.NextDouble() * 46f;
                var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                if (Mathf.Abs(p.x) < 7f || Mathf.Abs(p.z) < 7f) continue;
                if (InsideAnyBox(boxes, p, 4f)) continue;
                if (Vector3.Distance(p, evacPos) < 14f) continue;
                AddTreeModel(trees, rng, p);
            }
            AddGroundClutter(trees, rng, 45, 66f, boxes, evacPos);
            // Xarita chekkasida o'rmon
            for (int i = 0; i < 8; i++)
            {
                float t = ((float)i / 8f) * 4f;
                int side = (int)t; float u = (t - side) * 2f - 1f;
                Vector3 p = side == 0 ? new Vector3(u * 68f, 0, -68f) : side == 1 ? new Vector3(u * 68f, 0, 68f) : side == 2 ? new Vector3(-68f, 0, u * 68f) : new Vector3(68f, 0, u * 68f);
                if (Mathf.Abs(p.x) < 6f || Mathf.Abs(p.z) < 6f) continue;
                if (Vector3.Distance(p, evacPos) < 14f) continue;
                AddTreeModel(trees, rng, p);
            }

            // Ishlash tezligi: og'ir daraxt/fasad modellari soya tashlamaydi
            foreach (var rr in trees.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var rr in ruins.GetComponentsInChildren<Renderer>()) if (rr.name.StartsWith("modular")) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Boshpana ichidagi qutilar
            AddPropModels(baseRoot, rng, new Vector3(14, 0, -14), 4, 3f);
            AddPropModels(baseRoot, rng, new Vector3(-12, 0, 16.6f), 3, 1.6f);

            // --- Nuqtalar (spawnlar) ---
            var points = new GameObject("SpawnPoints").transform;
            points.SetParent(world, false);

            var playerSpawns = new List<Transform>();
            for (int i = 0; i < 3; i++) playerSpawns.Add(NewPoint(points, "PlayerSpawn" + i, new Vector3(-3f + i * 3f, 0.1f, 3f), Quaternion.identity));

            var zombieSpawns = new List<Transform>();
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f + 0.15f;
                var p = new Vector3(Mathf.Cos(a) * 64f, 0, Mathf.Sin(a) * 64f);
                for (int k = 0; k < 6 && InsideAnyBox(boxes, p, 4f); k++)
                    p = new Vector3(Mathf.Cos(a) * (64f + (k % 2 == 0 ? 1 : -1) * (k / 2 + 1) * 3f), 0, Mathf.Sin(a) * (64f + (k % 2 == 0 ? 1 : -1) * (k / 2 + 1) * 3f));
                if (InsideAnyBox(boxes, p, 3f)) continue;
                if (Vector3.Distance(p, evacPos) < 16f) continue;
                zombieSpawns.Add(NewPoint(points, "ZombieSpawn" + i, p, Quaternion.identity));
            }

            var itemSpawns = new List<Transform>();
            // Boshpana ichida 6 ta
            for (int i = 0; i < 6; i++)
            {
                var p = new Vector3((float)(rng.NextDouble() * 2 - 1) * 15f, 0.1f, (float)(rng.NextDouble() * 2 - 1) * 15f);
                if (InsideAnyBox(boxes, p, 1.5f)) { i--; continue; }
                itemSpawns.Add(NewPoint(points, "Item" + itemSpawns.Count, p, Quaternion.identity));
            }
            // Tashqarida 20 ta: binolar va yo'llar yonida
            int guard = 0;
            while (itemSpawns.Count < 26 && guard++ < 800)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 22f + (float)rng.NextDouble() * 38f;
                var p = new Vector3(Mathf.Cos(a) * r, 0.1f, Mathf.Sin(a) * r);
                if (InsideAnyBox(boxes, p, 2f)) continue;
                if (Vector3.Distance(p, evacPos) < 12f) continue;
                bool nearTree = false; // daraxt tagiga tushib qolmasin
                foreach (Transform tr in trees) if (Vector3.Distance(tr.position, p) < 2f) { nearTree = true; break; }
                if (nearTree) continue;
                bool crowded = false;
                foreach (var other in itemSpawns) if (Vector3.Distance(other.position, p) < 7f) { crowded = true; break; }
                if (crowded) continue;
                itemSpawns.Add(NewPoint(points, "Item" + itemSpawns.Count, p, Quaternion.identity));
            }

            var generatorPoint = NewPoint(points, "GeneratorPoint", baseRoot.TransformPoint(gen.localPosition), Quaternion.identity);
            var evacPoint = NewPoint(points, "EvacPoint", evacPos, Quaternion.identity);

            // O'yin boshlanishidan oldingi kamera (o'yinchi paydo bo'lgach o'chadi)
            var sceneCam = AddCamera("SceneCamera", new Vector3(0, 25, -30), false);
            sceneCam.transform.rotation = Quaternion.Euler(35, 0, 0);

            // --- Boshqaruvchi obyektlar ---
            var refsGo = new GameObject("SceneRefs");
            var surface = refsGo.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~0;
            var refs = refsGo.AddComponent<SurvivalSceneRefs>();
            refs.playerSpawns = playerSpawns.ToArray();
            refs.zombieSpawns = zombieSpawns.ToArray();
            refs.itemSpawns = itemSpawns.ToArray();
            refs.generatorPoint = generatorPoint;
            refs.evacPoint = evacPoint;
            refs.sceneCamera = sceneCam;
            refs.navSurface = surface;
            refs.generatorLight = genLight;
            refs.generatorGlow = glow.GetComponent<Renderer>();
            refs.evacBeam = beam;
            refs.evacLight = evacLight;
            refs.mapTexture = MakeMapTexture(boxes, graveCenter, 80f);
            refs.mapHalf = 80f;
            EditorUtility.SetDirty(refsGo);

            // Yomg'ir
            var rainGo = new GameObject("Rain");
            var ps = rainGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 0.9f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(24f, 30f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.022f);
            main.startColor = new Color(0.85f, 0.92f, 1f, 0.55f);
            main.maxParticles = 9000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            var emission = ps.emission;
            emission.rateOverTime = 7000f;
            emission.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 0f;
            shape.radius = 17f;
            shape.radiusThickness = 0.8f; // halqa: kamera yonida tomchi tushmaydi
            shape.scale = Vector3.one;
            rainGo.transform.rotation = Quaternion.Euler(86f, 0f, 0f);
            var psr = rainGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 3f;
            psr.sharedMaterial = M("Rain");
            ps.Stop();

            // Yerga tushgan tomchilar: kichik halqa to'lqinlar
            var splashGo = new GameObject("RainSplash");
            var sp = splashGo.AddComponent<ParticleSystem>();
            var sm = sp.main;
            sm.loop = true; sm.startLifetime = 0.35f; sm.startSpeed = 0f;
            sm.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            sm.startColor = new Color(0.8f, 0.88f, 1f, 0.5f);
            sm.maxParticles = 600;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            var se = sp.emission; se.rateOverTime = 260f; se.enabled = false;
            var ss = sp.shape; ss.shapeType = ParticleSystemShapeType.Circle; ss.radius = 16f; ss.radiusThickness = 1f;
            splashGo.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var sol = sp.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.25f), new Keyframe(1, 1f)));
            var col2 = sp.colorOverLifetime; col2.enabled = true;
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                       new[] { new GradientAlphaKey(0.7f, 0), new GradientAlphaKey(0f, 1) });
            col2.color = gr;
            var spr = splashGo.GetComponent<ParticleSystemRenderer>();
            spr.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            spr.sharedMaterial = M("Splash");
            sp.Stop();

            var weather = new GameObject("Weather").AddComponent<WeatherSystem>();
            SetField(weather, "rain", ps);
            SetField(weather, "splash", sp);

            new GameObject("HUD").AddComponent<HudUI>();
            var audioGo = new GameObject("AudioManager");
            var am = audioGo.AddComponent<AudioManager>();
            SetField(am, "gameplayScene", true);

            EditorSceneManager.SaveScene(scene, $"{SceneDir}/{SceneNames.Game}.unity");
        }

        static Transform NewPoint(Transform parent, string name, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            return go.transform;
        }
    }
}
