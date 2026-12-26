using UnityEngine;

namespace Trunkd
{
    public enum WinnerRule
    {
        [InspectorName("Fahrer gewinnt (wer rammt)")] DriverWins,
        [InspectorName("Gerammter gewinnt")] VictimWins
    }

    /// <summary>Alle Spielregeln an einer Stelle.</summary>
    [CreateAssetMenu(menuName = "Trunkd/Match Rules", fileName = "MatchRules")]
    public sealed class MatchRules : ScriptableObject
    {
        [Header("Sieg")]
        [Tooltip("Wer bleibt nach einem Volltreffer im Rennen? Den Punkt bekommt, wer als Letzter übrig ist.")]
        public WinnerRule winnerRule = WinnerRule.DriverWins;
        [Tooltip("So viele gewonnene Runden entscheiden das Match. 3 = Best of 5.")]
        [Min(1)] public int roundsToWin = 3;

        [Header("Treffer")]
        [Tooltip("Volltreffer: So viele m/s müssen in die Seite hineingehen. Höchsttempo ist 15.")]
        [Min(0f)] public float minHitSpeed = 8.5f;
        [Tooltip("Ab diesem Aufpralltempo ist ein Rempler satt, darunter nur gestreift.")]
        [Min(0f)] public float solidHitSpeed = 5f;
        [Tooltip("So viele Grad darf der Aufprall von genau seitlich abweichen. 0 = exakt im rechten Winkel, höher = leichter.")]
        [Range(5f, 90f)] public float maxHitAngle = 50f;
        [Tooltip("An: Auch rückwärts mit dem Heck gerammt zählt. Aus: nur mit der Front.")]
        public bool reverseHitsCount = true;
        [Tooltip("Treffen sich zwei innerhalb dieser Sekunden gegenseitig, sind beide raus. Bleibt niemand übrig, wird die Runde wiederholt.")]
        [Min(0f)] public float tieWindow = 0.08f;

        [Header("Falls ein Auto doch hinter die Bande gerät")]
        [Tooltip("Nach so vielen Sekunden kommt es zurück.")]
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

        [Header("Schlüssel")]
        [Tooltip("So viele Sekunden nach dem Einsammeln liegt ein goldener Schlüssel wieder da.")]
        [Min(0f)] public float keyReturnTime = 8f;

        [Header("Schrumpfende Arena")]
        [Tooltip("Nach so vielen Sekunden rückt die Bande nach innen.")]
        [Min(0f)] public float shrinkAfter = 60f;
        [Tooltip("So lange dauert das Schrumpfen bis zur kleinsten Größe.")]
        [Min(1f)] public float shrinkDuration = 40f;
        [Tooltip("Kleinste Größe als Anteil der vollen Arena.")]
        [Range(0.4f, 1f)] public float smallestSize = 0.5f;

        /// <summary>Wer nach einem Volltreffer aus der Runde ausscheidet.</summary>
        public int LoserOfHit(int attacker, int victim) => winnerRule == WinnerRule.DriverWins ? victim : attacker;
    }
}
