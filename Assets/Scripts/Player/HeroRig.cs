using UnityEngine;

namespace ZombieSurvival.Player
{
    /// <summary>
    /// Boshqa o'yinchilarga ko'rinadigan qahramon. Animator oyoq va gavdani yuritadi, bu skript esa undan keyin
    /// qurolni tanaga qo'yib, ikkala qo'lni unga yetkazadi (ikki bo'g'inli IK) va barmoqlarni bukadi.
    /// </summary>
    public class HeroRig : MonoBehaviour
    {
        static readonly int Speed = Animator.StringToHash("Speed"), Down = Animator.StringToHash("Down"), Dead = Animator.StringToHash("Dead"),
            Reviving = Animator.StringToHash("Reviving"), Swing = Animator.StringToHash("Swing");

        [SerializeField] Animator animator;
        [SerializeField] Transform rifle;     // uzun o'qi +Z, markazi stvol o'rtasida
        [SerializeField] Transform crowbar;   // uzun o'qi +Y, ushlanadigan joyi markazda

        // Tana (oldinga +Z) o'lchovida: miltiq ko'krakka nisbatan qayerda turadi, qo'llar uning qayerini ushlaydi
        [SerializeField] Vector3 riflePos = new Vector3(0.07f, -0.02f, 0.33f);
        [SerializeField] Vector3 rifleAngles = new Vector3(14f, -24f, 0f);
        [SerializeField] Vector3 gripRight = new Vector3(0.01f, -0.015f, -0.2f);
        [SerializeField] Vector3 gripLeft = new Vector3(0f, 0.02f, 0.13f);

        Transform chest;
        Arm right, left;
        bool ready;
        float hold = 1f;

        class Arm { public Transform upper, lower, hand, index, middle, little; public Transform[] curls; public float side; }

        public Animator Animator => animator;

        void Awake() => Init();

        public void Init()
        {
            if (ready || animator == null) return;
            Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);
            chest = B(HumanBodyBones.UpperChest) ?? B(HumanBodyBones.Chest) ?? B(HumanBodyBones.Spine);
            right = MakeArm(1f, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightThumbProximal);
            left = MakeArm(-1f, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftThumbProximal);
            ready = chest != null && right.hand != null && left.hand != null;
        }

        Arm MakeArm(float side, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, HumanBodyBones firstFinger)
        {
            Transform B(int b) => animator.GetBoneTransform((HumanBodyBones)b);
            int f = (int)firstFinger; // tartib: bosh barmoq 0-2, ko'rsatkich 3-5, o'rta 6-8, nomsiz 9-11, jimjiloq 12-14
            var a = new Arm { side = side, upper = B((int)upper), lower = B((int)lower), hand = B((int)hand), index = B(f + 3), middle = B(f + 6), little = B(f + 12) ?? B(f + 9) };
            a.curls = new Transform[12];
            for (int i = 0; i < 12; i++) a.curls[i] = B(f + 3 + i);
            return a;
        }

        /// <summary>Animator holati: tezlik (m/s), yiqilgan, halok bo'lgan, tiriltirayotgan.</summary>
        public void SetState(float speed, bool down, bool dead, bool reviving, int held)
        {
            if (animator == null) return;
            animator.SetFloat(Speed, speed);
            animator.SetBool(Down, down);
            animator.SetBool(Dead, dead);
            animator.SetBool(Reviving, reviving);
            animator.speed = down || dead || reviving || speed < 3.6f ? 1f : Mathf.Min(speed / 3.6f, 1.8f);
            Held = down || dead || reviving ? 0 : held;
        }

        public void PlaySwing() { if (animator != null) animator.SetTrigger(Swing); }

        /// <summary>0 = qo'l bo'sh, 1 = miltiq, 2 = lom.</summary>
        public int Held { get; set; } = 1;

        void LateUpdate()
        {
            hold = Mathf.MoveTowards(hold, Held == 1 ? 1f : 0f, Time.deltaTime * 6f);
            Solve(hold);
        }

        public void Solve(float weight)
        {
            Init();
            if (rifle != null) rifle.gameObject.SetActive(Held == 1);
            if (crowbar != null) crowbar.gameObject.SetActive(Held == 2);
            if (!ready) return;

            if (Held == 1 && rifle != null)
            {
                rifle.SetPositionAndRotation(chest.position + transform.rotation * riflePos, transform.rotation * Quaternion.Euler(rifleAngles));
                Reach(right, rifle.TransformPoint(gripRight), new Vector3(0.45f, -1f, -0.35f), rifle.rotation * new Vector3(-0.15f, -0.35f, 1f), rifle.rotation * new Vector3(-1f, 0.25f, 0f), weight, 48f);
                Reach(left, rifle.TransformPoint(gripLeft), new Vector3(-0.6f, -1f, 0.1f), rifle.rotation * new Vector3(0.55f, 0.15f, 0.85f), rifle.rotation * new Vector3(0.25f, 1f, 0f), weight, 42f);
            }
            else if (Held == 2 && crowbar != null && right.middle != null && right.index != null && right.little != null)
            {
                Curl(right, 62f);
                Vector3 f = (right.middle.position - right.hand.position).normalized, n = PalmNormal(right);
                crowbar.position = Vector3.Lerp(right.hand.position, right.middle.position, 0.85f) + n * 0.035f;
                crowbar.rotation = Quaternion.LookRotation(f, Vector3.Cross(f, n).normalized);
            }
        }

        static Vector3 PalmNormal(Arm a) => Vector3.Cross(a.middle.position - a.hand.position, a.index.position - a.little.position).normalized * a.side;

        /// <summary>Kaftni nuqtaga olib boradi: tirsak "pole" tomonga qaraydi, kaft "palm" tomonga ochiladi.</summary>
        void Reach(Arm a, Vector3 grip, Vector3 pole, Vector3 fingers, Vector3 palm, float w, float curl)
        {
            if (w <= 0.001f) return;
            Quaternion u0 = a.upper.rotation, l0 = a.lower.rotation, h0 = a.hand.rotation;
            bool fingersOk = a.middle != null && a.index != null && a.little != null;
            // Bilak kaftdan orqaroqda: tutqich kaft o'rtasiga to'g'ri kelsin
            float palmLen = fingersOk ? Vector3.Distance(a.hand.position, a.middle.position) * 0.8f : 0.08f;
            fingers.Normalize();
            Vector3 target = grip - fingers * palmLen - palm.normalized * 0.03f;

            Vector3 s = a.upper.position;
            float l1 = Vector3.Distance(s, a.lower.position), l2 = Vector3.Distance(a.lower.position, a.hand.position);
            Vector3 dir = target - s;
            float d = Mathf.Clamp(dir.magnitude, 0.05f, l1 + l2 - 0.002f);
            dir.Normalize();
            float cos = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            Vector3 side = Vector3.ProjectOnPlane(transform.rotation * pole, dir).normalized;
            Vector3 elbow = s + dir * (l1 * cos) + side * (l1 * Mathf.Sqrt(1f - cos * cos));
            a.upper.rotation = Quaternion.FromToRotation(a.lower.position - s, elbow - s) * a.upper.rotation;
            a.lower.rotation = Quaternion.FromToRotation(a.hand.position - a.lower.position, s + dir * d - a.lower.position) * a.lower.rotation;
            if (fingersOk)
            {
                var now = Quaternion.LookRotation(a.middle.position - a.hand.position, PalmNormal(a));
                a.hand.rotation = Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(now) * a.hand.rotation;
                Curl(a, curl * w);
            }
            if (w < 0.999f)
            {
                Quaternion u1 = a.upper.rotation, l1r = a.lower.rotation, h1 = a.hand.rotation;
                a.upper.rotation = Quaternion.Slerp(u0, u1, w); a.lower.rotation = Quaternion.Slerp(l0, l1r, w); a.hand.rotation = Quaternion.Slerp(h0, h1, w);
            }
        }

        void Curl(Arm a, float degrees)
        {
            Vector3 f = a.middle.position - a.hand.position, axis = Vector3.Cross(f, PalmNormal(a)).normalized;
            foreach (var c in a.curls) if (c != null) c.rotation = Quaternion.AngleAxis(degrees, axis) * c.rotation;
        }
    }
}
