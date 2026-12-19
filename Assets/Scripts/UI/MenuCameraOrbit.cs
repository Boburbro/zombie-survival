using UnityEngine;

namespace ZombieSurvival.UI
{
    /// <summary>Menyu va lobbi orqa fonida kamerani sekin aylantiradi (jonli ko'rinish uchun).</summary>
    public class MenuCameraOrbit : MonoBehaviour
    {
        [SerializeField] Vector3 center = new Vector3(0f, 4f, 0f);
        [SerializeField] float radius = 26f;
        [SerializeField] float height = 7f;
        [SerializeField] float speed = 4f;

        float angle;

        void Update()
        {
            angle += speed * Time.deltaTime;
            float rad = angle * Mathf.Deg2Rad;
            transform.position = center + new Vector3(Mathf.Sin(rad) * radius, height, Mathf.Cos(rad) * radius);
            transform.LookAt(center + Vector3.up * 1.5f);
        }
    }
}
