using Unity.Netcode;

namespace ZombieSurvival.Objectives
{
    /// <summary>Jamoaviy hisob (Team Scoreboard). Ochkoni faqat server qo'shadi.</summary>
    public class ScoreManager : NetworkBehaviour
    {
        public static ScoreManager Instance { get; private set; }

        public NetworkVariable<int> TeamScore = new NetworkVariable<int>(0);
        public NetworkVariable<int> TeamKills = new NetworkVariable<int>(0);

        public override void OnNetworkSpawn() { Instance = this; }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
        }

        public void AddScore(int amount)
        {
            if (IsServer) TeamScore.Value += amount;
        }

        public void AddKill(int points)
        {
            if (!IsServer) return;
            TeamKills.Value++;
            TeamScore.Value += points;
        }
    }
}
