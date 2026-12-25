using UnityEngine;

namespace Trunkd
{
    /// <summary>Schiebt den Rand des laufenden Spielfelds nach innen.</summary>
    public sealed class ArenaShrinker : MonoBehaviour
    {
        [SerializeField] MatchRules rules;
        [SerializeField] Maps maps;

        /// <summary>Aktuelle Größe, 1 = volle Arena.</summary>
        public float Size => maps.Current.Size;

        /// <summary>Liegt der Punkt hinter der Bande oder unter dem Boden? Beim offenen Tisch ist Herunterfallen dagegen erlaubt.</summary>
        public bool IsOutside(Vector3 position) =>
            !maps.Current.openEdge && (position.y < -1f || maps.Current.DistanceToEdge(position) > 1f);

        /// <param name="progress">0 = volle Größe, 1 = kleinste Größe</param>
        public void SetProgress(float progress) => maps.Current.SetSize(Mathf.Lerp(1f, rules.smallestSize, progress));
    }
}
