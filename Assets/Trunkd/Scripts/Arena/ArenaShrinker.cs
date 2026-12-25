using UnityEngine;

namespace Trunkd
{
    /// <summary>Schiebt die Bande nach innen. Prellböcke rücken mit nach innen, behalten aber ihre Größe.</summary>
    public sealed class ArenaShrinker : MonoBehaviour
    {
        [SerializeField] MatchRules rules;
        [Tooltip("Wird in der Breite skaliert: Spielfeld mit Bande und Startplätze.")]
        [SerializeField] Transform[] scaled;
        [Tooltip("Wird nur verschoben: Prellböcke.")]
        [SerializeField] Transform[] moved;

        [Tooltip("Abstand der Bande von der Mitte in voller Größe, in Metern.")]
        [SerializeField] float fullRadius = 16f;

        Vector3[] fullPositions;

        /// <summary>Aktuelle Größe, 1 = volle Arena.</summary>
        public float Size { get; private set; } = 1f;

        void Awake() => fullPositions = System.Array.ConvertAll(moved, part => part.localPosition);

        /// <summary>Nächster Punkt auf dem Boden, der mindestens <paramref name="margin"/> Meter von der Bande entfernt ist.</summary>
        public Vector3 ClampInside(Vector3 position, float margin) =>
            Vector3.ClampMagnitude(new Vector3(position.x, 0f, position.z), fullRadius * Size - margin);

        /// <summary>Liegt der Punkt hinter der Bande oder unter dem Boden?</summary>
        public bool IsOutside(Vector3 position) =>
            position.y < -1f || new Vector2(position.x, position.z).magnitude > fullRadius * Size + 1f;

        /// <param name="progress">0 = volle Größe, 1 = kleinste Größe</param>
        public void SetProgress(float progress)
        {
            float size = Mathf.Lerp(1f, rules.smallestSize, progress);
            if (Mathf.Approximately(size, Size)) return;

            Size = size;
            foreach (Transform part in scaled) part.localScale = new Vector3(size, 1f, size);
            for (int i = 0; i < moved.Length; i++)
                moved[i].localPosition = Vector3.Scale(fullPositions[i], new Vector3(size, 1f, size));
        }
    }
}
