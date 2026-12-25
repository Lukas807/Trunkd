using UnityEngine;

namespace Trunkd
{
    /// <summary>Legt am Auto fest, wo die Trefferfläche ist (beide Seiten hinten) und womit es selbst treffen kann (Front und Heck).</summary>
    public sealed class TargetZone : MonoBehaviour
    {
        [Tooltip("Alles hinter dieser Stelle gehört zum hinteren Bereich. 0 = Fahrzeugmitte, Heck liegt bei -1,8.")]
        [SerializeField] float rearStartsAt = -0.4f;
        [Tooltip("So weit von der Längsachse entfernt muss die Berührung liegen, damit sie als Seite zählt.")]
        [SerializeField] float sideStartsAt = 0.55f;
        [Tooltip("Alles vor dieser Stelle gilt als Front. Die runde Nase endet bei 1,63.")]
        [SerializeField] float frontStartsAt = 0.8f;
        [Tooltip("Alles hinter dieser Stelle gilt als Heck. Das Ende liegt bei -1,8.")]
        [SerializeField] float tailStartsAt = -1.4f;

        public bool IsFront(Vector3 worldPoint) => transform.InverseTransformPoint(worldPoint).z >= frontStartsAt;
        public bool IsTail(Vector3 worldPoint) => transform.InverseTransformPoint(worldPoint).z <= tailStartsAt;

        /// <param name="inward">Richtung von der getroffenen Seite ins Auto hinein.</param>
        public bool IsRearSide(Vector3 worldPoint, out Vector3 inward)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            inward = local.x > 0f ? -transform.right : transform.right;
            return local.z <= rearStartsAt && Mathf.Abs(local.x) >= sideStartsAt;
        }

        void OnDrawGizmosSelected()
        {
            const float tail = -1.85f;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Palette.Target;
            var size = new Vector3(0.5f, 1f, rearStartsAt - tail);
            foreach (float side in new[] { -1f, 1f })
                Gizmos.DrawWireCube(new Vector3(side * 0.9f, 0.7f, (rearStartsAt + tail) * 0.5f), size);
        }
    }
}
