using UnityEngine;

namespace Trunkd
{
    /// <summary>Alle Fahrwerte. Änderungen im Inspector wirken sofort, auch während das Spiel läuft.</summary>
    [CreateAssetMenu(menuName = "Trunkd/Car Tuning", fileName = "CarTuning")]
    public sealed class CarTuning : ScriptableObject
    {
        [Header("Tempo")]
        [Tooltip("Höchsttempo vorwärts in m/s.")]
        [Min(1f)] public float maxSpeed = 15f;
        [Tooltip("Höchsttempo rückwärts in m/s.")]
        [Min(0f)] public float reverseSpeed = 15f;
        [Tooltip("Beschleunigung in m/s². Höher = direkter.")]
        [Min(1f)] public float acceleration = 38f;
        [Tooltip("Verzögerung in m/s², wenn man gegen die Fahrtrichtung Gas gibt.")]
        [Min(1f)] public float braking = 60f;
        [Tooltip("Ausrollen in m/s², wenn man kein Gas gibt.")]
        [Min(0f)] public float coasting = 12f;

        [Header("Lenkung")]
        [Tooltip("Drehtempo in Grad pro Sekunde. Höher = engere Kurven.")]
        [Min(10f)] public float turnRate = 210f;
        [Tooltip("Wie schnell die Lenkung anspricht, in Grad pro Sekunde².")]
        [Min(10f)] public float turnResponse = 1600f;
        [Tooltip("Ab diesem Tempo in m/s lenkt das Auto voll. Darunter dreht es langsamer.")]
        [Min(0.1f)] public float fullSteerSpeed = 4f;

        [Header("Nitro")]
        [Tooltip("Höchsttempo mit Nitro in m/s, vorwärts und rückwärts.")]
        [Min(1f)] public float nitroSpeed = 23f;
        [Tooltip("Beschleunigung mit Nitro in m/s².")]
        [Min(1f)] public float nitroAcceleration = 80f;
        [Tooltip("So viele Sekunden hält ein voller Tank.")]
        [Min(0.1f)] public float nitroDuration = 1.5f;
        [Tooltip("So viele Sekunden dauert es, bis sich ein leerer Tank von allein füllt.")]
        [Min(0.1f)] public float nitroRefill = 14f;
        [Tooltip("So viele Sekunden voller Drift füllen einen leeren Tank.")]
        [Min(0.1f)] public float nitroDriftRefill = 2.5f;
        [Tooltip("Füllung zu Rundenbeginn.")]
        [Range(0f, 1f)] public float nitroAtStart = 0.5f;
        [Tooltip("Mindestens so voll muss der Tank zum Zünden sein.")]
        [Range(0f, 1f)] public float nitroToIgnite = 0.2f;

        [Header("Grip")]
        [Tooltip("Seitenhalt beim Geradeausfahren. Höher = weniger Rutschen.")]
        [Min(0f)] public float grip = 11f;
        [Tooltip("Seitenhalt in schnellen Kurven. Niedriger = mehr Drift.")]
        [Min(0f)] public float driftGrip = 7f;

        [Header("Rempler")]
        [Tooltip("Rempelkraft: Anteil des gegnerischen Aufpralltempos, der zusätzlich weiterschiebt.")]
        [Min(0f)] public float bumpForce = 0.35f;
        [Tooltip("Hüpfer nach oben bei einem Rempler, als Anteil des Aufpralltempos.")]
        [Min(0f)] public float bumpLift = 0.12f;
        [Tooltip("So lange in Sekunden rutscht ein gerammtes Auto mit wenig Kontrolle.")]
        [Min(0f)] public float bumpStun = 0.28f;
        [Tooltip("Rest an Grip und Antrieb während des Rutschens (0 bis 1).")]
        [Range(0f, 1f)] public float stunControl = 0.25f;

        [Header("Federung")]
        [Tooltip("Federhärte. Höher = straffer.")]
        [Min(10f)] public float springStrength = 420f;
        [Tooltip("Dämpfung der Federung. Höher = weniger Nachwippen.")]
        [Min(0f)] public float springDamping = 24f;

        [Header("Aufrichten")]
        [Tooltip("Wie stark sich das Auto in der Luft oder auf dem Dach gerade dreht.")]
        [Min(0f)] public float uprightStrength = 60f;
        [Tooltip("Bremst das Taumeln beim Aufrichten.")]
        [Min(0f)] public float uprightDamping = 8f;
        [Tooltip("Liegt das Auto so viele Sekunden auf Dach oder Seite, hüpft es hoch und dreht sich um.")]
        [Min(0.1f)] public float flipDelay = 0.5f;
        [Tooltip("Höhe des Aufricht-Hüpfers als Tempo in m/s.")]
        [Min(0f)] public float flipHop = 6f;
    }
}
