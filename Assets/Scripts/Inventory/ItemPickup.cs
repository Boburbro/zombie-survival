using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using ZombieSurvival.Core;

namespace ZombieSurvival.Inventory
{
    public enum ItemKind { Medkit, Battery, Metal, Food, Keycard, Ammo }

    /// <summary>
    /// Yerda yotgan buyum. Olishni SERVER tekshiradi (Taken bayrog'i), shuning uchun har bir buyum
    /// faqat bir marta olinadi; keyin u despawn qilinib hamma klientlardan yo'qoladi.
    /// </summary>
    public class ItemPickup : NetworkBehaviour
    {
        public static readonly List<ItemPickup> All = new List<ItemPickup>();

        public NetworkVariable<int> KindValue = new NetworkVariable<int>(0);

        /// <summary>Faqat serverda: buyum allaqachon olinganmi.</summary>
        public bool Taken;

        [SerializeField] Transform visual;
        [SerializeField] Renderer visualRenderer;
        [SerializeField] Light glow;
        [SerializeField] GameObject[] kindModels; // ItemKind tartibida: har bir tur uchun model

        public ItemKind Kind => (ItemKind)KindValue.Value;

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            KindValue.OnValueChanged += (_, __) => Apply();
            Apply();
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
        }

        public static string DisplayName(ItemKind kind)
        {
            switch (kind)
            {
                case ItemKind.Medkit: return Loc.T("Aptechka", "Medkit");
                case ItemKind.Battery: return Loc.T("Batareya", "Battery");
                case ItemKind.Metal: return Loc.T("Metall", "Metal scrap");
                case ItemKind.Food: return Loc.T("Ovqat", "Food");
                case ItemKind.Keycard: return Loc.T("Kalit karta", "Keycard");
                default: return Loc.T("O'q-dori", "Ammo box");
            }
        }

        static Color KindColor(ItemKind kind)
        {
            switch (kind)
            {
                case ItemKind.Medkit: return new Color(0.9f, 0.15f, 0.15f);
                case ItemKind.Battery: return new Color(1f, 0.9f, 0.2f);
                case ItemKind.Metal: return new Color(0.65f, 0.7f, 0.75f);
                case ItemKind.Food: return new Color(0.95f, 0.55f, 0.15f);
                case ItemKind.Keycard: return new Color(0.2f, 0.9f, 1f);
                default: return new Color(0.35f, 0.9f, 0.35f);
            }
        }

        void Apply()
        {
            var kind = Kind;
            Color c = KindColor(kind);
            if (glow != null) glow.color = c;

            // Modelli ko'rinish: faqat shu turdagi model yoqiladi, rang esa chiroq bilan beriladi.
            if (kindModels != null && kindModels.Length > 0)
            {
                for (int i = 0; i < kindModels.Length; i++)
                    if (kindModels[i] != null) kindModels[i].SetActive(i == (int)kind);
                if (kind == ItemKind.Keycard && visualRenderer != null)
                {
                    visualRenderer.material.color = c;
                    visualRenderer.material.EnableKeyword("_EMISSION");
                    visualRenderer.material.SetColor("_EmissionColor", c * 1.2f);
                }
                return;
            }

            if (visualRenderer != null)
            {
                visualRenderer.material.color = c;
                visualRenderer.material.EnableKeyword("_EMISSION");
                visualRenderer.material.SetColor("_EmissionColor", c * 1.2f);
            }
            if (visual != null)
            {
                switch (kind)
                {
                    case ItemKind.Battery: visual.localScale = new Vector3(0.25f, 0.4f, 0.25f); break;
                    case ItemKind.Keycard: visual.localScale = new Vector3(0.45f, 0.03f, 0.3f); break;
                    case ItemKind.Metal: visual.localScale = new Vector3(0.5f, 0.15f, 0.3f); break;
                    case ItemKind.Medkit: visual.localScale = new Vector3(0.5f, 0.3f, 0.35f); break;
                    case ItemKind.Food: visual.localScale = new Vector3(0.3f, 0.2f, 0.3f); break;
                    default: visual.localScale = new Vector3(0.45f, 0.25f, 0.3f); break;
                }
            }
        }

        void Update()
        {
            if (visual == null) return;
            visual.Rotate(Vector3.up, 60f * Time.deltaTime, Space.World);
            var p = visual.localPosition;
            p.y = 0.6f + Mathf.Sin(Time.time * 2f + transform.position.x) * 0.08f;
            visual.localPosition = p;
        }
    }
}
