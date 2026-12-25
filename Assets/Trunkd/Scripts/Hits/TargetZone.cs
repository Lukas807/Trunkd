using UnityEngine;

namespace Trunkd
{
    /// <summary>Legt am Auto fest, was als Seite gilt (dort kann es getroffen werden) und was als Front und Heck (damit trifft es).</summary>
    public sealed class TargetZone : MonoBehaviour
    {
        [Tooltip("So weit reicht die Seite von der Fahrzeugmitte nach vorn und hinten. Nase und Heck liegen bei 1,65.")]
        [SerializeField] float sideHalfLength = 1.3f;
        [SerializeField] float halfWidth = 1.25f;
        [Tooltip("Alles, was weiter als das vor oder hinter der Mitte liegt, kann den Gegner treffen.")]
        [SerializeField] float endStartsAt = 0.8f;

        public bool IsFront(Vector3 worldPoint) => transform.InverseTransformPoint(worldPoint).z >= endStartsAt;
        public bool IsTail(Vector3 worldPoint) => transform.InverseTransformPoint(worldPoint).z <= -endStartsAt;

        /// <summary>
        /// Zielt ein Auto, das von <paramref name="from"/> aus in diese Richtung fährt, mit seiner Mitte auf die Seite?
        /// Es zählt die Mitte und nicht die erste Berührung: Bei schrägen Treffern berühren sich fast immer zuerst die Ecken.
        /// </summary>
        /// <param name="inward">Richtung von der getroffenen Seite ins Auto hinein.</param>
        public bool IsAimedAtSide(Vector3 from, Vector3 velocity, out Vector3 inward)
        {
            Vector3 start = transform.InverseTransformPoint(from);
            Vector3 heading = transform.InverseTransformDirection(velocity);
            float side = heading.x > 0f ? -1f : 1f;
            inward = transform.right * -side;
            if (Mathf.Abs(heading.x) < 0.01f || start.x * side < halfWidth) return false;

            float time = (halfWidth * side - start.x) / heading.x;
            return Mathf.Abs(start.z + heading.z * time) <= sideHalfLength;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Palette.Star;
            foreach (float side in new[] { -1f, 1f })
                Gizmos.DrawWireCube(new Vector3(side * halfWidth, 0.4f, 0f), new Vector3(0.4f, 0.6f, sideHalfLength * 2f));
        }
    }
}
