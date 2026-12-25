using UnityEngine;

namespace Trunkd
{
    public enum WinnerRule
    {
        [InspectorName("Fahrer gewinnt (wer hineinfährt)")] DriverWins,
        [InspectorName("Kofferraum-Besitzer gewinnt")] TrunkOwnerWins
    }

    /// <summary>Alle Spielregeln an einer Stelle.</summary>
    [CreateAssetMenu(menuName = "Trunkd/Match Rules", fileName = "MatchRules")]
    public sealed class MatchRules : ScriptableObject
    {
        [Header("Sieg")]
        [Tooltip("Wer bekommt den Punkt, wenn ein Auto im Kofferraum des anderen landet?")]
        public WinnerRule winnerRule = WinnerRule.DriverWins;
        [Tooltip("So viele gewonnene Runden entscheiden das Match. 3 = Best of 5.")]
        [Min(1)] public int roundsToWin = 3;

        [Header("Treffer")]
        [Tooltip("Mindesttempo in m/s, mit dem das Auto vorwärts in den Kofferraum fahren muss.")]
        [Min(0f)] public float minHitSpeed = 5f;
        [Tooltip("So viele Grad darf das Auto höchstens schräg zum Kofferraum stehen.")]
        [Range(5f, 90f)] public float maxHitAngle = 45f;
        [Tooltip("Treffen beide innerhalb dieser Sekunden, wird die Runde wiederholt.")]
        [Min(0f)] public float tieWindow = 0.15f;

        [Header("Absturz")]
        [Min(0f)] public float respawnDelay = 1.5f;
        [Tooltip("So viele Sekunden zählt nach dem Wiedererscheinen kein Treffer.")]
        [Min(0f)] public float protectionTime = 1.5f;

        [Header("Ablauf")]
        [Tooltip("Zeit für die Erklärung vor der ersten Runde eines Matches.")]
        [Min(0f)] public float introTime = 3f;
        [Tooltip("Dauer von 3, 2, 1 zusammen.")]
        [Min(0.1f)] public float countdownTime = 1.8f;
        [Tooltip("So lange steht das Rundenergebnis, bevor es weitergeht.")]
        [Min(0f)] public float resultTime = 3f;

        [Header("Schrumpfende Arena")]
        [Tooltip("Nach so vielen Sekunden beginnt die Arena zu schrumpfen.")]
        [Min(0f)] public float shrinkAfter = 60f;
        [Tooltip("So lange dauert das Schrumpfen bis zur kleinsten Größe.")]
        [Min(1f)] public float shrinkDuration = 40f;
        [Tooltip("Kleinste Größe als Anteil der vollen Arena.")]
        [Range(0.4f, 1f)] public float smallestSize = 0.5f;

        /// <param name="attacker">Spieler (0 oder 1), der in den Kofferraum gefahren ist.</param>
        public int WinnerOfHit(int attacker) => winnerRule == WinnerRule.DriverWins ? attacker : 1 - attacker;
    }
}
