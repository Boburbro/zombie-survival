using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using ZombieSurvival.Core;
using ZombieSurvival.Player;

namespace ZombieSurvival.Zombies
{
    /// <summary>Zombilarni xarita chetidagi nuqtalarda paydo qiladi. Faqat server ishlatadi.</summary>
    public class ZombieSpawner : NetworkBehaviour
    {
        [Tooltip("Indeks ZombieType bilan mos: 0 Walker, 1 Runner, 2 Tank")]
        [SerializeField] GameObject[] zombiePrefabs;

        public bool ServerSpawn(ZombieType type)
        {
            if (!IsServer) return false;
            var refs = SurvivalSceneRefs.Instance;
            if (refs == null || refs.zombieSpawns.Length == 0) return false;

            // O'yinchilardan kamida 25 m uzoqdagi nuqtani tanlaymiz.
            Transform chosen = null;
            for (int attempt = 0; attempt < 10 && chosen == null; attempt++)
            {
                var candidate = refs.zombieSpawns[Random.Range(0, refs.zombieSpawns.Length)];
                bool farEnough = true;
                foreach (var p in PlayerHealth.All)
                {
                    if (Vector3.Distance(p.transform.position, candidate.position) < 25f) { farEnough = false; break; }
                }
                if (farEnough || attempt == 9) chosen = candidate;
            }

            Vector3 pos = chosen.position + new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f));
            if (NavMesh.SamplePosition(pos, out var hit, 6f, NavMesh.AllAreas)) pos = hit.position;
            else return false;

            var prefab = zombiePrefabs[(int)type];
            var go = Instantiate(prefab, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.GetComponent<NetworkObject>().Spawn(true);
            return true;
        }
    }
}
