using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Core;

namespace ZombieSurvival.UI
{
    /// <summary>Til o'zgarganda matnini o'zi yangilaydigan yozuv.</summary>
    [RequireComponent(typeof(Text))]
    public class LocText : MonoBehaviour
    {
        string uz = "", en = "";

        public void Set(string uzText, string enText) { uz = uzText; en = enText; Refresh(); }
        void OnEnable() { Loc.Changed += Refresh; Refresh(); }
        void OnDisable() { Loc.Changed -= Refresh; }
        void Refresh() { if (uz.Length + en.Length > 0) GetComponent<Text>().text = Loc.T(uz, en); }
    }
}
