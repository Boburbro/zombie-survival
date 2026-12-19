using Unity.Netcode;

namespace ZombieSurvival.Player
{
    /// <summary>Har bir o'yinchining shaxsiy statistikasi (Team Scoreboard uchun). Faqat server yozadi.</summary>
    public class PlayerStats : NetworkBehaviour
    {
        public NetworkVariable<int> Kills = new NetworkVariable<int>(0);
        public NetworkVariable<int> Revives = new NetworkVariable<int>(0);
        public NetworkVariable<int> Items = new NetworkVariable<int>(0);
        public NetworkVariable<int> Repairs = new NetworkVariable<int>(0);
    }
}
