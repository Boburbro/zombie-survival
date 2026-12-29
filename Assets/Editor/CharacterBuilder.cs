using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ZombieSurvival.Core;
using ZombieSurvival.Player;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// O'yinchi qahramonlari: Microsoft Rocketbox (MIT) modellari va animatsiyalarini sozlaydi, materiallar,
    /// animator hamda lobbi uchun portretlarni yaratadi.
    /// </summary>
    public static class CharacterBuilder
    {
        const string Dir = "Assets/Art/Characters", ZombieDir = "Assets/Art/Realistic/Zombie";
        const string PortraitDir = "Assets/Resources/Heroes";
        const string Rifle = "Assets/Art/PolyHaven/models/bolt_action_rifle_7_62/bolt_action_rifle_7_62.fbx";
        const string Crowbar = "Assets/Art/PolyHaven/models/crowbar_01/crowbar_01.fbx";

        static AnimatorController controller;

        /// <summary>Har qahramon uchun bitta HeroRig (GameSettings.HeroNames tartibida). Fayllar bo'lmasa null.</summary>
        public static HeroRig[] Build(Transform body)
        {
            controller = MakeController();
            if (controller == null) return null;
            var list = new List<HeroRig>();
            foreach (var hero in GameSettings.HeroNames)
            {
                var rig = MakeHero(body, hero);
                if (rig == null) { Debug.LogWarning("[CharacterBuilder] Model topilmadi: " + hero); return null; }
                rig.gameObject.SetActive(list.Count == 0);
                list.Add(rig);
            }
            BakePortraits();
            return list.ToArray();
        }

        // ------------------------------------------------------------ Model

        static HeroRig MakeHero(Transform parent, string hero)
        {
            string path = $"{Dir}/{hero}/{hero}.fbx";
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) return null;
            if (mi.animationType != ModelImporterAnimationType.Human || mi.importAnimation)
            {
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = false; mi.importBlendShapes = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                mi.SaveAndReimport();
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            go.name = hero;
            go.transform.SetParent(parent, false);

            // FBX ichida bir necha sifat darajasi bo'lishi mumkin: eng batafsilini qoldiramiz
            var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var best = smrs.Where(r => r.name.ToLowerInvariant().Contains("hipoly")).ToArray();
            if (best.Length == 0) best = smrs;
            foreach (var r in smrs)
            {
                r.enabled = best.Contains(r);
                r.sharedMaterials = r.sharedMaterials.Select(m => HeroMaterial(hero, m != null ? m.name : "body")).ToArray();
                r.updateWhenOffscreen = true; // yiqilganda chegarasi o'zgaradi, kameradan yo'qolib qolmasin
            }
            var b = best[0].bounds; foreach (var r in best) b.Encapsulate(r.bounds);
            float k = 1.8f / Mathf.Max(0.01f, b.size.y);
            go.transform.localScale = Vector3.one * k;
            go.transform.localPosition = new Vector3(0f, -(b.min.y - parent.position.y) * k, 0f);

            var anim = go.GetComponent<Animator>(); if (anim == null) anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var rig = go.AddComponent<HeroRig>();
            var so = new SerializedObject(rig);
            so.FindProperty("animator").objectReferenceValue = anim;
            so.FindProperty("rifle").objectReferenceValue = Prop(go.transform, Rifle, "Rifle", 1.05f, Vector3.forward, 0.5f);
            so.FindProperty("crowbar").objectReferenceValue = Prop(go.transform, Crowbar, "Crowbar", 0.62f, Vector3.up, 0.2f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return rig;
        }

        /// <summary>Buyumni uzun o'qi "axis" bo'ylab, ushlash nuqtasi (0..1) markazda turadigan qilib joylaydi.</summary>
        static Transform Prop(Transform parent, string path, string name, float length, Vector3 axis, float gripAt)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (src == null) return null;
            var pivot = new GameObject(name).transform;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            var rs = inst.GetComponentsInChildren<Renderer>();
            Bounds B() { var x = rs[0].bounds; foreach (var r in rs) x.Encapsulate(r.bounds); return x; }
            var b0 = B();
            Vector3 longAxis = b0.size.x > b0.size.y && b0.size.x > b0.size.z ? Vector3.right : b0.size.y > b0.size.z ? Vector3.up : Vector3.forward;
            // Miltiq modelda +Y tepaga qaraydi: 90 daraja burish uni ag'darmaydi
            inst.transform.rotation = (longAxis == Vector3.right && axis == Vector3.forward ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.FromToRotation(longAxis, axis)) * inst.transform.rotation;
            inst.transform.localScale *= length / Mathf.Max(b0.size.x, Mathf.Max(b0.size.y, b0.size.z));
            var b1 = B();
            Vector3 grip = b1.center + Vector3.Scale(axis, b1.size) * (gripAt - 0.5f);
            inst.transform.position -= grip;
            inst.transform.SetParent(pivot, true);
            pivot.SetParent(parent, false);
            pivot.localScale = Vector3.one / parent.lossyScale.x;
            foreach (var r in rs) r.shadowCastingMode = ShadowCastingMode.On;
            return pivot;
        }

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        static Material HeroMaterial(string hero, string source)
        {
            string s = source.ToLowerInvariant();
            string part = new[] { "opacity", "helmet", "equipment", "machinegun", "shotgun", "pistol", "tools", "knife", "head", "body" }.FirstOrDefault(s.Contains) ?? "body";
            string path = $"{Dir}/{hero}/{hero}_{part}.mat";
            if (mats.TryGetValue(path, out var cached) && cached != null) return cached;
            Texture2D Tex(string kind)
            {
                string file = Directory.GetFiles($"{Dir}/{hero}", $"*_{part}_{kind}.png").FirstOrDefault();
                if (file == null) return null;
                file = file.Replace('\\', '/');
                var ti = (TextureImporter)AssetImporter.GetAtPath(file);
                var want = kind == "normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (ti.textureType != want || ti.maxTextureSize != 1024) { ti.textureType = want; ti.maxTextureSize = 1024; ti.alphaIsTransparency = part == "opacity" && kind == "color"; ti.SaveAndReimport(); }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", Tex("color"));
            var n = Tex("normal");
            if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", part == "helmet" ? 0.45f : part == "head" ? 0.3f : 0.18f);
            m.SetFloat("_Metallic", 0f);
            if (part == "opacity")
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(m);
            mats[path] = m;
            return m;
        }

        // ------------------------------------------------------------ Animatsiya

        static AnimationClip Clip(string path, bool loop, bool stay)
        {
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) return null;
            if (!path.StartsWith(ZombieDir)) // zombi kliplarini GameBuilder sozlaydi
            {
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                var cl = mi.defaultClipAnimations;
                foreach (var c in cl)
                {
                    c.loopTime = loop; c.loopPose = loop;
                    c.lockRootRotation = true; c.keepOriginalOrientation = false;
                    c.lockRootHeightY = true; c.keepOriginalPositionY = false; c.heightFromFeet = true;
                    c.lockRootPositionXZ = stay; c.keepOriginalPositionXZ = false; // yurishda siljish root'ga o'tadi va tashlab yuboriladi: joyida qadam tashlaydi
                }
                mi.clipAnimations = cl;
                mi.SaveAndReimport();
            }
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).OrderByDescending(c => c.length).FirstOrDefault();
        }

        static AnimatorController MakeController()
        {
            AnimationClip A(string n, bool stay) => Clip($"{Dir}/Animations/{n}.fbx", true, stay);
            AnimationClip idle = A("m_idle_breathe_01", true), walk = A("m_walk_neutral", false), run = A("m_run_neutral", false),
                down = A("m_crouch_idle", true), revive = A("m_crouch_gestic", true),
                die = Clip($"{ZombieDir}/Dying_.fbx", false, true), swing = Clip($"{ZombieDir}/Attack_.fbx", false, true);
            if (idle == null || walk == null || run == null) return null;

            string path = $"{Dir}/Hero.controller", maskPath = $"{Dir}/UpperBody.mask";
            AssetDatabase.DeleteAsset(path); AssetDatabase.DeleteAsset(maskPath);
            var c = AnimatorController.CreateAnimatorControllerAtPath(path);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            foreach (var p in new[] { "Down", "Dead", "Reviving" }) c.AddParameter(p, AnimatorControllerParameterType.Bool);
            c.AddParameter("Swing", AnimatorControllerParameterType.Trigger);
            var sm = c.layers[0].stateMachine;

            var move = c.CreateBlendTreeInController("Move", out var tree, 0);
            tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f); tree.AddChild(walk, 1.5f); tree.AddChild(run, 3.6f);
            sm.defaultState = move;
            void Both(AnimatorState s, string param, float dur)
            {
                var a = sm.AddAnyStateTransition(s); a.hasExitTime = false; a.duration = dur; a.canTransitionToSelf = false;
                a.AddCondition(AnimatorConditionMode.If, 0, param);
                if (param != "Dead") a.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                if (param == "Reviving") a.AddCondition(AnimatorConditionMode.IfNot, 0, "Down");
                var b = s.AddTransition(move); b.hasExitTime = false; b.duration = 0.35f; b.AddCondition(AnimatorConditionMode.IfNot, 0, param);
            }
            var sDown = sm.AddState("Down"); sDown.motion = down; Both(sDown, "Down", 0.3f);
            var sRev = sm.AddState("Revive"); sRev.motion = revive; Both(sRev, "Reviving", 0.25f);
            var sDead = sm.AddState("Dead"); sDead.motion = die; Both(sDead, "Dead", 0.15f);

            // Lom zarbasi: faqat gavda va qo'llar, oyoqlar yurishda davom etadi
            var mask = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm || part == AvatarMaskBodyPart.RightFingers || part == AvatarMaskBodyPart.LeftFingers);
            }
            AssetDatabase.CreateAsset(mask, maskPath);
            var usm = new AnimatorStateMachine { name = "Upper", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(usm, c);
            c.AddLayer(new AnimatorControllerLayer { name = "Upper", avatarMask = mask, defaultWeight = 1f, stateMachine = usm });
            var none = usm.AddState("None"); usm.defaultState = none;
            var sSwing = usm.AddState("Swing"); sSwing.motion = swing; sSwing.mirror = true; // lom o'ng qo'lda
            sSwing.speed = swing != null ? Mathf.Max(1f, swing.length / 0.9f) : 1f;
            var t1 = usm.AddAnyStateTransition(sSwing); t1.hasExitTime = false; t1.duration = 0.08f; t1.AddCondition(AnimatorConditionMode.If, 0, "Swing");
            var t2 = sSwing.AddTransition(none); t2.hasExitTime = true; t2.exitTime = 0.85f; t2.duration = 0.15f;
            EditorUtility.SetDirty(c);
            return c;
        }

        // ------------------------------------------------------------ Suratga olish

        static void Pose(HeroRig rig, AnimationClip clip, float t, int held)
        {
            var t0 = rig.transform; Vector3 pos = t0.localPosition; Quaternion rot = t0.localRotation;
            clip.SampleAnimation(rig.gameObject, t * clip.length);
            t0.localPosition = pos; t0.localRotation = rot;
            rig.Held = held; rig.Solve(1f);
        }

        static Texture2D Render(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
            cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt);
            return tex;
        }

        static Camera Studio(Color back)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.3f, 0.33f, 0.38f); RenderSettings.fog = false;
            void L(Vector3 euler, Color c, float i) { var g = new GameObject("L"); var l = g.AddComponent<Light>(); l.type = LightType.Directional; l.color = c; l.intensity = i; g.transform.rotation = Quaternion.Euler(euler); }
            L(new Vector3(35f, 215f, 0f), new Color(1f, 0.93f, 0.82f), 1.7f);
            L(new Vector3(20f, 40f, 0f), new Color(0.5f, 0.7f, 1f), 1.3f);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = back; cam.nearClipPlane = 0.05f;
            return cam;
        }

        static void BakePortraits()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var active = EditorSceneManager.GetActiveScene();
            var roots = active.GetRootGameObjects(); // quruvchi obyektlari ko'rinmasin
            var wasOn = roots.Where(r => r.activeSelf).ToArray();
            foreach (var r in wasOn) r.SetActive(false);
            var studio = EditorSceneManager.NewPreviewScene();
            var cam = new GameObject("Cam").AddComponent<Camera>();
            EditorSceneManager.MoveGameObjectToScene(cam.gameObject, studio);
            cam.scene = studio; cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.clear; cam.nearClipPlane = 0.05f; cam.fieldOfView = 24f;
            foreach (var (e, c, i) in new[] { (new Vector3(30f, 205f, 0f), new Color(1f, 0.93f, 0.82f), 2.2f), (new Vector3(15f, 60f, 0f), new Color(0.5f, 0.7f, 1f), 1.6f), (new Vector3(10f, 150f, 0f), new Color(0.6f, 0.65f, 0.75f), 0.7f) })
            {
                var l = new GameObject("L").AddComponent<Light>(); l.type = LightType.Directional; l.color = c; l.intensity = i; l.transform.rotation = Quaternion.Euler(e);
                EditorSceneManager.MoveGameObjectToScene(l.gameObject, studio);
            }
            Directory.CreateDirectory(PortraitDir);
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            var idle = Clip2("m_idle_breathe_01");
            foreach (var hero in GameSettings.HeroNames)
            {
                var root = new GameObject("P"); EditorSceneManager.MoveGameObjectToScene(root, studio);
                var rig = MakeHero(root.transform, hero);
                rig.transform.rotation = Quaternion.Euler(0f, 18f, 0f);
                Pose(rig, idle, 0.2f, 0);
                cam.transform.position = new Vector3(0f, 1.6f, 2.0f); cam.transform.LookAt(new Vector3(0f, 1.52f, 0f));
                var tex = Render(cam, 512, 512);
                string p = $"{PortraitDir}/{hero}.png";
                File.WriteAllBytes(p, tex.EncodeToPNG()); Object.DestroyImmediate(tex); Object.DestroyImmediate(root);
                AssetDatabase.ImportAsset(p);
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.SaveAndReimport(); }
            }
            ShaderUtil.allowAsyncCompilation = async;
            EditorSceneManager.ClosePreviewScene(studio);
            foreach (var r in wasOn) if (r != null) r.SetActive(true);
        }

        static AnimationClip Clip2(string n) => AssetDatabase.LoadAllAssetsAtPath($"{Dir}/Animations/{n}.fbx").OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).OrderByDescending(c => c.length).FirstOrDefault();

        /// <summary>Sinov: hamma qahramon va holatlarni bitta suratga yig'adi (-executeMethod ...CharacterBuilder.PreviewBatch).</summary>
        public static void PreviewBatch()
        {
            string dir = System.Environment.GetEnvironmentVariable("ZS_SHOTS_DIR") ?? "Temp";
            ShaderUtil.allowAsyncCompilation = false;
            controller = MakeController();
            var cam = Studio(new Color(0.32f, 0.34f, 0.37f));
            cam.fieldOfView = 30f;
            AnimationClip Z(string n) => Clip($"{ZombieDir}/{n}.fbx", false, true);
            var poses = new (AnimationClip c, float t, int held, float yaw)[]
            {
                (Clip2("m_idle_breathe_01"), 0.3f, 1, 200f), (Clip2("m_walk_neutral"), 0.25f, 1, 130f), (Clip2("m_run_neutral"), 0.5f, 1, 235f),
                (Clip2("m_idle_breathe_01"), 0.3f, 2, 200f), (Z("Attack_"), 0.45f, 2, 220f), (Clip2("m_crouch_idle"), 0.3f, 0, 215f), (Clip2("m_crouch_gestic"), 0.4f, 0, 215f), (Z("Dying_"), 1f, 0, 215f),
            };
            for (int h = 0; h < GameSettings.HeroNames.Length; h++)
            {
                var root = new GameObject("H" + h).transform;
                for (int i = 0; i < poses.Length; i++)
                {
                    var slot = new GameObject("S").transform; slot.SetParent(root, false);
                    var rig = MakeHero(slot, GameSettings.HeroNames[h]);
                    if (i == 0)
                    {
                        Debug.Log($"[Hero] {rig.name} human={rig.Animator.avatar != null && rig.Animator.avatar.isHuman} " + string.Join(", ", rig.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => r.name + ":" + r.enabled + ":" + r.sharedMesh.vertexCount + ":" + string.Join("/", r.sharedMaterials.Select(m => m.name)))));
                    }
                    slot.position = new Vector3(i * 1.6f, 0f, 0f); slot.rotation = Quaternion.Euler(0f, poses[i].yaw, 0f);
                    Pose(rig, poses[i].c, poses[i].t, poses[i].held);
                }
                cam.transform.position = new Vector3(5.6f, 1.6f, -11.5f); cam.transform.LookAt(new Vector3(5.6f, 0.9f, 0f));
                cam.fieldOfView = 15f; // keng qator
                var tex = Render(cam, 2600, 520);
                File.WriteAllBytes($"{dir}/hero_{GameSettings.HeroNames[h]}.png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex); Object.DestroyImmediate(root.gameObject);
            }
            var z = new GameObject("Z").transform;
            float[] yaws = { 180f, 130f, 230f, 90f, 270f };
            for (int i = 0; i < 5; i++)
            {
                var slot = new GameObject("S").transform; slot.SetParent(z, false);
                var rig = MakeHero(slot, i < 3 ? "Moss" : "Sun");
                slot.position = new Vector3(i * 1.3f, 0f, 0f); slot.rotation = Quaternion.Euler(0f, yaws[i], 0f);
                Pose(rig, Clip2("m_idle_breathe_01"), 0.3f, 1);
            }
            cam.fieldOfView = 14f; cam.transform.position = new Vector3(2.6f, 1.4f, -6f); cam.transform.LookAt(new Vector3(2.6f, 1.25f, 0f));
            var zt = Render(cam, 2600, 560); File.WriteAllBytes($"{dir}/zoom.png", zt.EncodeToPNG());
            BakePortraits();
            EditorApplication.Exit(0);
        }
    }
}
