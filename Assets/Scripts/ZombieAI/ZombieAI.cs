using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using ZombieSurvival.Audio;
using ZombieSurvival.Core;
using ZombieSurvival.Objectives;
using ZombieSurvival.Player;

namespace ZombieSurvival.Zombies
{
    public enum ZombieType { Walker, Runner, Tank }

    /// <summary>
    /// Zombi sun'iy intellekti. AI faqat SERVERda ishlaydi (NavMeshAgent), klientlarda esa
    /// NetworkTransform orqali kelgan joylashuv ko'rsatiladi. Holatlar: Idle, Patrol, Chase, Attack, Return, Dead.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class ZombieAI : NetworkBehaviour
    {
        public enum AIState { Idle, Patrol, Chase, Attack, Return, Dead }

        public static readonly List<ZombieAI> All = new List<ZombieAI>();
        public static int AliveCount
        {
            get { int n = 0; foreach (var z in All) if (z != null && !z.IsDeadNow) n++; return n; }
        }

        [Header("Turi")]
        [SerializeField] ZombieType type = ZombieType.Walker;
        [SerializeField] float maxHealth = 60f;
        [SerializeField] float chaseSpeed = 2.2f;
        [SerializeField] float patrolSpeed = 1.2f;
        [SerializeField] float attackDamage = 10f;
        [SerializeField] float attackRange = 1.9f;
        [SerializeField] float attackCooldown = 1.3f;
        [SerializeField] float detectRange = 60f;
        [SerializeField] float headHeight = 1.5f;
        [SerializeField] int scoreValue = 10;

        [Header("Ko'rinish")]
        [SerializeField] Transform model;
        [SerializeField] Animator animator;      // Kenney modelining animatori (bo'lmasa primitiv ko'rinish ishlatiladi)
        [SerializeField] Renderer[] renderers;

        public NetworkVariable<float> Health = new NetworkVariable<float>(60f);
        public NetworkVariable<bool> Dead = new NetworkVariable<bool>(false);

        public ZombieType Type => type;
        public float HeadHeight => headHeight;
        public bool IsDeadNow => Dead.Value;

        NavMeshAgent agent;
        CapsuleCollider capsule;
        AIState state = AIState.Idle;
        PlayerHealth target;
        Vector3 home;
        float stateTimer;
        float retargetTimer;
        float attackTimer;
        float growlTimer;
        float deathLerp;
        Vector3 lastPos;
        float bobPhase;
        Color[] baseColors;
        bool hasAttackAnim, hasDieAnim;
        float smoothSpeed;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            capsule = GetComponent<CapsuleCollider>();
            // Realistik modelda hujum/o'lim animatsiyasi bo'lsa (Attack/Die parametrlari), ular ishlatiladi.
            if (animator != null)
                foreach (var prm in animator.parameters)
                {
                    if (prm.name == "Attack") hasAttackAnim = true;
                    if (prm.name == "Die") hasDieAnim = true;
                }
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            Dead.OnValueChanged += OnDeadChanged;
            lastPos = transform.position;
            growlTimer = Random.Range(2f, 6f);

            baseColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) baseColors[i] = renderers[i].material.color;

            if (IsServer)
            {
                Health.Value = maxHealth;
                agent.enabled = true;
                agent.speed = chaseSpeed;
                home = transform.position;
                SetState(AIState.Idle);
            }
            else
            {
                agent.enabled = false; // klientlarda yurishni NetworkTransform boshqaradi
            }
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            Dead.OnValueChanged -= OnDeadChanged;
        }

        void OnDeadChanged(bool previous, bool now)
        {
            if (now && capsule != null) capsule.enabled = false;
            if (now && animator != null)
            {
                if (hasDieAnim) { animator.speed = 1f; animator.SetTrigger("Die"); }
                else animator.enabled = false; // o'lim: holat qotadi, model yiqiladi
            }
        }

        // ---------------------------------------------------------------- Server: zarar

        public void ServerTakeDamage(float amount, ulong attackerClientId)
        {
            if (!IsServer || Dead.Value) return;
            Health.Value = Mathf.Max(0f, Health.Value - amount);
            HitRpc();

            // Zarar yetkazgan o'yinchiga qarab yo'naltiramiz.
            var attackerObj = NetworkManager.SpawnManager.GetPlayerNetworkObject(attackerClientId);
            if (attackerObj != null && !target)
                target = attackerObj.GetComponent<PlayerHealth>();

            if (Health.Value <= 0f) Die(attackerObj);
        }

        void Die(NetworkObject killer)
        {
            Dead.Value = true;
            SetState(AIState.Dead);
            if (agent.enabled) agent.enabled = false;
            if (capsule != null) capsule.enabled = false;

            if (killer != null && killer.TryGetComponent(out PlayerStats stats)) stats.Kills.Value++;
            if (ScoreManager.Instance != null) ScoreManager.Instance.AddKill(scoreValue);
            StartCoroutine(DespawnLater(9f));
        }

        IEnumerator DespawnLater(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (IsSpawned) NetworkObject.Despawn(true);
        }

        [Rpc(SendTo.Everyone)]
        void HitRpc()
        {
            Sfx.Play3D(ProceduralAudio.Hit, transform.position + Vector3.up, 0.8f);
            StopCoroutine(nameof(Flash));
            StartCoroutine(nameof(Flash));
        }

        IEnumerator Flash()
        {
            foreach (var r in renderers) if (r != null) r.material.color = new Color(1f, 0.35f, 0.35f);
            yield return new WaitForSeconds(0.07f);
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].material.color = baseColors[i];
        }

        // ---------------------------------------------------------------- Server: AI

        void SetState(AIState next)
        {
            state = next;
            stateTimer = 0f;
        }

        void Update()
        {
            ClientVisuals();
            if (!IsServer || Dead.Value || !agent.enabled || !agent.isOnNavMesh) return;

            var gm = GameManager.Instance;
            if (gm != null && gm.State.Value != GameState.Playing)
            {
                agent.isStopped = true;
                return;
            }

            stateTimer += Time.deltaTime;
            retargetTimer -= Time.deltaTime;
            attackTimer -= Time.deltaTime;

            if (retargetTimer <= 0f)
            {
                retargetTimer = 0.4f;
                target = FindTarget();
            }

            switch (state)
            {
                case AIState.Idle: TickIdle(); break;
                case AIState.Patrol: TickPatrol(); break;
                case AIState.Chase: TickChase(); break;
                case AIState.Attack: TickAttack(); break;
                case AIState.Return: TickReturn(); break;
            }
        }

        PlayerHealth FindTarget()
        {
            PlayerHealth best = null;
            float bestDist = detectRange;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsUp) continue;
                float d = Vector3.Distance(p.transform.position, transform.position);
                if (d < bestDist) { bestDist = d; best = p; }
            }
            return best;
        }

        void TickIdle()
        {
            agent.isStopped = true;
            if (target != null) { SetState(AIState.Chase); return; }
            if (stateTimer > 2f) { PickPatrolPoint(); SetState(AIState.Patrol); }
        }

        void TickPatrol()
        {
            agent.isStopped = false;
            agent.speed = patrolSpeed;
            if (target != null) { SetState(AIState.Chase); return; }
            if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.3f)
                SetState(AIState.Idle);
            else if (stateTimer > 12f) SetState(AIState.Idle);
        }

        void TickChase()
        {
            if (target == null || !target.IsUp)
            {
                SetState(AIState.Return);
                agent.SetDestination(home);
                return;
            }
            agent.isStopped = false;
            agent.speed = chaseSpeed;
            agent.SetDestination(target.transform.position);

            Vector3 flat = target.transform.position - transform.position;
            flat.y = 0f;
            if (flat.magnitude <= attackRange)
            {
                SetState(AIState.Attack);
                attackTimer = 0.5f; // zarba oldidan qisqa tayyorlanish
            }
        }

        void TickAttack()
        {
            if (target == null || !target.IsUp) { SetState(AIState.Chase); return; }
            agent.isStopped = true;

            Vector3 flat = target.transform.position - transform.position;
            flat.y = 0f;
            if (flat.magnitude > attackRange + 0.8f) { SetState(AIState.Chase); return; }
            if (flat.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), Time.deltaTime * 8f);

            if (attackTimer <= 0f)
            {
                attackTimer = attackCooldown;
                target.TakeDamage(attackDamage);
                AttackFxRpc();
            }
        }

        void TickReturn()
        {
            agent.isStopped = false;
            agent.speed = patrolSpeed * 1.5f;
            if (target != null) { SetState(AIState.Chase); return; }
            if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.5f)
                SetState(AIState.Idle);
        }

        void PickPatrolPoint()
        {
            Vector3 random = home + Random.insideUnitSphere * 10f;
            if (NavMesh.SamplePosition(random, out var hit, 8f, NavMesh.AllAreas))
                agent.SetDestination(hit.position);
        }

        [Rpc(SendTo.Everyone)]
        void AttackFxRpc()
        {
            Sfx.Play3D(ProceduralAudio.Hit, transform.position + Vector3.up, 0.6f);
            if (hasAttackAnim) { animator.SetTrigger("Attack"); return; }
            if (model != null) model.localPosition = new Vector3(0f, 0f, 0.25f); // zarba: oldinga "sakraydi"
        }

        // ---------------------------------------------------------------- Hamma klientda: ko'rinish

        void ClientVisuals()
        {
            if (model == null) return;

            if (Dead.Value)
            {
                if (hasDieAnim) return; // o'lim animatsiyasini animator o'ynaydi
                deathLerp = Mathf.MoveTowards(deathLerp, 1f, Time.deltaTime * 2.5f);
                model.localRotation = Quaternion.Euler(-85f * deathLerp, 0f, 0f);
                model.localPosition = new Vector3(0f, 0.15f * deathLerp, 0f);
                return;
            }

            // Tezlikni joylashuv o'zgarishidan hisoblaymiz (klientda ham ishlaydi).
            float speed = (transform.position - lastPos).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            lastPos = transform.position;
            smoothSpeed = Mathf.Lerp(smoothSpeed, speed, Time.deltaTime * 8f);
            model.localPosition = Vector3.Lerp(model.localPosition, Vector3.zero, Time.deltaTime * 10f);

            if (animator != null)
            {
                animator.SetFloat("Speed", smoothSpeed);
                animator.speed = smoothSpeed > 0.3f ? Mathf.Clamp(smoothSpeed / 3.2f, 0.6f, 1.6f) : 1f;
            }
            else
            {
                // Primitiv ko'rinish: chayqalish
                bobPhase += Time.deltaTime * (3f + speed * 2f);
                model.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(bobPhase) * Mathf.Clamp(speed, 0f, 3f) * 2.5f);
            }

            growlTimer -= Time.deltaTime;
            if (growlTimer <= 0f)
            {
                growlTimer = Random.Range(4f, 9f);
                if (PlayerController.Local != null &&
                    Vector3.Distance(PlayerController.Local.transform.position, transform.position) < 25f)
                    Sfx.Play3D(ProceduralAudio.Growl, transform.position + Vector3.up, 0.7f);
            }
        }
    }
}
