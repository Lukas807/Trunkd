using UnityEngine;

namespace Trunkd
{
    /// <summary>Abfluss der Badewanne: zieht Autos im Strudel zur Mitte. Wer Gas gibt, kommt leicht wieder heraus.</summary>
    public sealed class Drain : MonoBehaviour
    {
        [Tooltip("Stärkster Sog in m/s.")]
        [SerializeField] float pull = 5.5f;
        [SerializeField] float reach = 8.5f;
        [Tooltip("Drehung im Verhältnis zum Sog.")]
        [SerializeField] float spin = 0.7f;
        [SerializeField] Transform swirl;

        void Update() => swirl.Rotate(0f, 95f * Time.deltaTime, 0f);

        public Vector3 FlowAt(Vector3 worldPoint)
        {
            Vector3 offset = worldPoint - transform.position;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance > reach || distance < 0.01f) return Vector3.zero;

            Vector3 outward = offset / distance;
            // Genau über dem Gitter steht das Wasser still, sonst würde das Auto dort zittern.
            float strength = pull * (1f - distance / reach) * Mathf.Clamp01(distance / 1.5f);
            return (Vector3.Cross(Vector3.up, outward) * spin - outward) * strength;
        }
    }
}
