using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Birinchi shaxs qo'llari (Drillimpact, CC0) + lom (Poly Haven, CC0).
    /// Yon zarba ("Slash") animatorning tayyor klipi; tutish, chiqarish va tepadan zarba ("Chop")
    /// shu rig'da ikki bo'g'imli IK bilan hisoblanib, oddiy .anim klip qilib saqlanadi.
    /// </summary>
    public static class ViewmodelBuilder
    {
        public const string Dir = "Assets/Art/Viewmodel/Arms";
        const string Fbx = Dir + "/arms_rig.fbx";
        const string Gen = Dir + "/Generated";
        const string CrowbarFbx = "Assets/Art/PolyHaven/models/crowbar_01/crowbar_01.fbx";
        public const float EyeHeight = 1.743f; // rig ichidagi "camera" suyagining balandligi

        /// <summary>Lom pozasi: grip = kaft markazi (kameraga nisbatan, metr), shaft = ilmoq uchi tomoni, strike = zarba tomoni.</summary>
        struct Pose
        {
            public float t; public Vector3 grip, shaft, strike; public int ease; // ease: shu kadrgacha bo'lgan harakat turi
            public Pose(float t, Vector3 grip, Vector3 shaft, Vector3 strike, int ease = 0) { this.t = t; this.grip = grip; this.shaft = shaft; this.strike = strike; this.ease = ease; }
            public Quaternion Rot => Quaternion.LookRotation(shaft.normalized, -strike.normalized);
        }
        const int Smooth = 0, Accel = 1, Decel = 2;

        static readonly Pose Rest = new Pose(0f, new Vector3(0.25f, -0.25f, 0.44f), new Vector3(-0.50f, 0.78f, 0.38f), new Vector3(0.05f, -0.35f, 0.94f));

        static Pose At(float t, Pose p, int ease = 0) { p.t = t; p.ease = ease; return p; }

        static Pose[] ChopKeys => new[]
        {
            At(0f, Rest),
            new Pose(0.20f, new Vector3(0.30f, 0.10f, 0.32f), new Vector3(0.20f, 0.85f, -0.48f), new Vector3(0f, 0.50f, 0.86f), Smooth),
            new Pose(0.28f, new Vector3(0.31f, 0.14f, 0.27f), new Vector3(0.26f, 0.68f, -0.68f), new Vector3(0f, 0.70f, 0.71f), Smooth),
            new Pose(0.37f, new Vector3(0.09f, -0.06f, 0.58f), new Vector3(-0.22f, 0.28f, 0.93f), new Vector3(0f, -0.95f, 0.30f), Accel),
            new Pose(0.47f, new Vector3(-0.05f, -0.30f, 0.50f), new Vector3(-0.42f, -0.38f, 0.82f), new Vector3(-0.15f, -0.90f, -0.40f), Decel),
            new Pose(0.56f, new Vector3(-0.03f, -0.35f, 0.45f), new Vector3(-0.46f, -0.28f, 0.84f), new Vector3(-0.15f, -0.92f, -0.36f), Smooth),
            new Pose(0.74f, new Vector3(0.17f, -0.34f, 0.42f), new Vector3(-0.58f, 0.40f, 0.70f), new Vector3(-0.05f, -0.80f, 0.55f), Smooth),
            At(0.92f, Rest),
        };

        static Pose[] DrawKeys => new[]
        {
            new Pose(0f, new Vector3(0.34f, -0.72f, 0.30f), new Vector3(-0.30f, -0.10f, 0.95f), new Vector3(0f, -0.98f, -0.10f)),
            new Pose(0.26f, new Vector3(0.23f, -0.20f, 0.45f), new Vector3(-0.42f, 0.86f, 0.28f), new Vector3(0.05f, -0.28f, 0.95f), Decel),
            At(0.42f, Rest),
        };

        /// <summary>Qo'l + lom + animatorni yaratadi. Fayllar bo'lmasa null (chaqiruvchi eski variantga qaytadi).</summary>
        public static Animator Build(Transform parent)
        {
            if (!(AssetImporter.GetAtPath(Fbx) is ModelImporter mi)) return null;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CrowbarFbx) == null) return null;
            if (mi.animationType != ModelImporterAnimationType.Generic || mi.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.SaveAndReimport();
            }
            if (!AssetDatabase.IsValidFolder(Gen)) AssetDatabase.CreateFolder(Dir, "Generated");

            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
            go.name = "Arms";
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.sharedMaterial = ArmsMaterial();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.updateWhenOffscreen = true;
            }

            var clips = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
            var baseIdle = clips.First(c => c.name.EndsWith("knife_idle"));
            var slash = clips.First(c => c.name.EndsWith("knife_hit_01"));

            baseIdle.SampleAnimation(go, 0f);
            var bar = AttachCrowbar(go);

            var idle = Bake(go, bar, baseIdle, "crowbar_idle", baseIdle.length, null, true);
            var chop = Bake(go, bar, baseIdle, "crowbar_chop", 0.92f, ChopKeys, false);
            var draw = Bake(go, bar, baseIdle, "crowbar_draw", 0.42f, DrawKeys, false);

            var anim = go.GetComponent<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = Controller(idle, chop, draw, slash);
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            idle.SampleAnimation(go, 0f);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, -EyeHeight, 0f);
            go.transform.localRotation = Quaternion.identity;
            return anim;
        }

        static Material ArmsMaterial()
        {
            string path = Gen + "/Arms.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/arms_gloves_01.png"));
            m.SetColor("_BaseColor", new Color(0.72f, 0.68f, 0.66f)); // biroz kir va tungi muhitga mos
            m.SetFloat("_Smoothness", 0.22f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static AnimatorController Controller(AnimationClip idle, AnimationClip chop, AnimationClip draw, AnimationClip slash)
        {
            string path = Gen + "/Crowbar.controller";
            AssetDatabase.DeleteAsset(path);
            var c = AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = c.layers[0].stateMachine;
            var sDraw = sm.AddState("Draw"); sDraw.motion = draw;
            var sIdle = sm.AddState("Idle"); sIdle.motion = idle;
            sm.defaultState = sDraw;
            var sChop = sm.AddState("Chop"); sChop.motion = chop;
            var sSlash = sm.AddState("Slash"); sSlash.motion = slash; sSlash.speed = 0.85f; // lom pichoqdan og'irroq
            foreach (var (s, exit, blend) in new[] { (sDraw, 0.95f, 0.08f), (sChop, 0.97f, 0.05f), (sSlash, 0.80f, 0.18f) })
            {
                var t = s.AddTransition(sIdle); t.hasExitTime = true; t.exitTime = exit; t.hasFixedDuration = true; t.duration = blend;
            }
            EditorUtility.SetDirty(c);
            return c;
        }

        static Transform Bone(GameObject go, string n) => go.GetComponentsInChildren<Transform>(true).First(t => t.name == n);

        /// <summary>Lomni yumilgan musht markaziga qo'yadi. Tutqich +Z o'qi = ilmoq uchi, -Y = ilmoq (zarba) tomoni.</summary>
        static Transform AttachCrowbar(GameObject arms)
        {
            var hand = Bone(arms, "hand.R");
            Vector3 c = Vector3.zero; int k = 0;
            foreach (var f in new[] { "index", "middle", "ring", "pinky" })
                foreach (var j in new[] { "01", "02", "03" }) { c += Bone(arms, $"f_{f}.{j}.R").position; k++; }
            c /= k;
            Vector3 axis = (Bone(arms, "f_index.02.R").position - Bone(arms, "f_pinky.02.R").position).normalized;
            Vector3 knuckles = Vector3.ProjectOnPlane(Bone(arms, "f_middle.01.R").position - hand.position, axis).normalized;

            var holder = new GameObject("Crowbar").transform;
            var inst = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CrowbarFbx), holder, false);
            inst.name = "CrowbarMesh";
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one * 100f; // FBX santimetrda: haqiqiy uzunligi 0.56 m
            foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // To'g'ri uchidan ~11 sm yuqorida ushlaymiz (o'lchov: Z -0.30..0.26, tayoq markazi x=-0.004)
            inst.transform.localPosition = new Vector3(0.004f, 0f, 0.19f);
            holder.position = c;
            holder.rotation = Quaternion.LookRotation(axis, -knuckles);
            holder.SetParent(hand, true);
            return holder;
        }

        static float Ease(int e, float k) => e == Accel ? k * k : e == Decel ? 1f - (1f - k) * (1f - k) : k * k * (3f - 2f * k);

        static void Eval(Pose[] keys, float t, out Vector3 pos, out Quaternion rot)
        {
            int i = 1; while (i < keys.Length - 1 && t > keys[i].t) i++;
            var a = keys[i - 1]; var b = keys[i];
            float k = Ease(b.ease, Mathf.Clamp01((t - a.t) / (b.t - a.t)));
            pos = Vector3.Lerp(a.grip, b.grip, k);
            // Kaft to'g'ri chiziq emas, yoy bo'ylab yuradi: kuchli zarbada oldinga bo'rtib chiqadi
            if (b.ease == Accel) pos += new Vector3(0.02f, 0.09f, 0.05f) * Mathf.Sin(Mathf.PI * k);
            rot = Quaternion.Slerp(a.Rot, b.Rot, k);
        }

        static AnimationClip Bake(GameObject go, Transform bar, AnimationClip baseClip, string name, float length, Pose[] keys, bool loop)
        {
            const float Fps = 60f;
            var bones = Bone(go, "root").GetComponentsInChildren<Transform>(true).Where(t => t != bar && !t.IsChildOf(bar)).ToList();
            var upper = Bone(go, "upper_arm.R"); var fore = Bone(go, "forearm.R"); var hand = Bone(go, "hand.R");
            var leftUpper = Bone(go, "upper_arm.L");
            Vector3 barPos = bar.localPosition; Quaternion barRot = bar.localRotation;
            baseClip.SampleAnimation(go, 0f);
            Vector3 baseGrip = hand.TransformPoint(barPos);

            int frames = Mathf.RoundToInt(length * Fps);
            var rots = bones.Select(_ => new Keyframe[4][]).ToList();
            for (int b = 0; b < bones.Count; b++) for (int c = 0; c < 4; c++) rots[b][c] = new Keyframe[frames + 1];
            var poss = new Vector3[bones.Count];
            var prev = new Quaternion[bones.Count];

            for (int f = 0; f <= frames; f++)
            {
                float t = Mathf.Min(length, f / Fps);
                baseClip.SampleAnimation(go, loop ? t : 0f);
                Vector3 g; Quaternion q;
                if (keys == null) { g = Rest.grip + (hand.TransformPoint(barPos) - baseGrip); q = Rest.Rot; } // nafas olish tebranishi asl klipdan
                else Eval(keys, t, out g, out q);
                SolveArm(upper, fore, hand, g + Vector3.up * EyeHeight, q, barPos, barRot);
                if (keys != null && !ReferenceEquals(keys, null) && name.EndsWith("chop"))
                {
                    // Chap qo'l muvozanat uchun orqaga-pastga tortiladi
                    float w = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / length));
                    leftUpper.rotation = Quaternion.AngleAxis(16f * w, Vector3.right) * leftUpper.rotation;
                }
                for (int b = 0; b < bones.Count; b++)
                {
                    var r = bones[b].localRotation;
                    if (f == 0) poss[b] = bones[b].localPosition;
                    else if (Quaternion.Dot(prev[b], r) < 0f) r = new Quaternion(-r.x, -r.y, -r.z, -r.w);
                    prev[b] = r;
                    for (int c = 0; c < 4; c++) rots[b][c][f] = new Keyframe(t, r[c]);
                }
            }

            string path = $"{Gen}/{name}.anim";
            AssetDatabase.DeleteAsset(path);
            var clip = new AnimationClip { name = name, frameRate = Fps };
            string[] ch = { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };
            string[] pc = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" };
            for (int b = 0; b < bones.Count; b++)
            {
                string bp = AnimationUtility.CalculateTransformPath(bones[b], go.transform);
                for (int c = 0; c < 4; c++)
                {
                    var curve = new AnimationCurve(rots[b][c]);
                    for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
                    clip.SetCurve(bp, typeof(Transform), ch[c], curve);
                }
                for (int c = 0; c < 3; c++) clip.SetCurve(bp, typeof(Transform), pc[c], AnimationCurve.Constant(0f, length, poss[b][c]));
            }
            if (loop)
            {
                var st = AnimationUtility.GetAnimationClipSettings(clip); st.loopTime = true; AnimationUtility.SetAnimationClipSettings(clip, st);
            }
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        /// <summary>Ikki bo'g'imli IK: kaft markazi va lom burchagi berilgan, yelka-tirsak-bilak hisoblanadi.</summary>
        static void SolveArm(Transform upper, Transform fore, Transform hand, Vector3 grip, Quaternion barWorld, Vector3 barPos, Quaternion barRot)
        {
            Quaternion handRot = barWorld * Quaternion.Inverse(barRot);
            Vector3 target = grip - handRot * Vector3.Scale(barPos, hand.lossyScale);
            float l1 = Vector3.Distance(upper.position, fore.position), l2 = Vector3.Distance(fore.position, hand.position);
            Vector3 s = upper.position, dir = target - s;
            float d = Mathf.Clamp(dir.magnitude, Mathf.Abs(l1 - l2) + 0.02f, l1 + l2 - 0.004f);
            dir.Normalize();
            // Tirsak pastga va o'ngga qaraydi
            Vector3 pole = Vector3.ProjectOnPlane(new Vector3(0.55f, -0.8f, -0.1f), dir).normalized;
            float cos = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            Vector3 elbow = s + dir * (l1 * cos) + pole * (l1 * Mathf.Sqrt(1f - cos * cos));
            Vector3 wrist = s + dir * d;
            upper.rotation = Quaternion.FromToRotation(fore.position - upper.position, elbow - upper.position) * upper.rotation;
            fore.rotation = Quaternion.FromToRotation(hand.position - fore.position, wrist - fore.position) * fore.rotation;
            // Bilak burilishining yarmini oldqo'lga beramiz (teri "buralib" qolmasin)
            Vector3 ax = (wrist - fore.position).normalized;
            Quaternion delta = handRot * Quaternion.Inverse(hand.rotation);
            float tw = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), ax), delta.w) * Mathf.Rad2Deg;
            tw = Mathf.DeltaAngle(0f, tw);
            fore.rotation = Quaternion.AngleAxis(tw * 0.5f, ax) * fore.rotation;
            hand.rotation = handRot;
        }
    }
}
