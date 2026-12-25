using UnityEngine;

namespace Trunkd
{
    /// <summary>Beschreibt am Auto, wo die Nase ist und welcher Bereich als „im Kofferraum“ gilt.</summary>
    public sealed class TrunkZone : MonoBehaviour
    {
        [Tooltip("Vorderster Punkt des Autos.")]
        [SerializeField] Transform nose;
        [Tooltip("Mitte des Kofferraums, relativ zum Auto.")]
        [SerializeField] Vector3 center = new Vector3(0f, 0.7f, -1.125f);
        [SerializeField] Vector3 size = new Vector3(1.8f, 1.4f, 0.85f);

        public Vector3 NosePosition => nose.position;

        public bool Contains(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint) - center;
            return Mathf.Abs(local.x) <= size.x * 0.5f
                   && Mathf.Abs(local.y) <= size.y * 0.5f
                   && Mathf.Abs(local.z) <= size.z * 0.5f;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Palette.Trunk;
            Gizmos.DrawWireCube(center, size);
        }
    }
}
