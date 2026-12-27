using UnityEngine;

namespace Trunkd
{
    /// <summary>Flipper: Zwei Finger schlagen im Takt, und das Feld ist leicht zum Loch hin geneigt. Am Ende immer mehr.</summary>
    public sealed class PinballTable : MapMachine
    {
        [SerializeField] Rigidbody leftFinger;
        [SerializeField] Rigidbody rightFinger;
        [SerializeField] Rigidbody ball;
        [SerializeField] float swing = 55f;
        [Tooltip("Sekunden zwischen zwei Schlägen, normal und am Ende.")]
        [SerializeField] float period = 4f;
        [SerializeField] float fastPeriod = 2.2f;
        [Tooltip("So schnell rutscht alles nach unten, in m/s.")]
        [SerializeField] float slope = 0.7f;
        [SerializeField] float steepSlope = 7.5f;
        [Tooltip("Beschleunigung der Stahlkugel nach unten.")]
        [SerializeField] float ballPull = 5f;

        /// <summary>Anteile eines Takts: Zucken als Warnung, Hochschlagen, Halten, Zurück.</summary>
        const float TwitchAt = 0.86f, UpTime = 0.08f, HoldTime = 0.05f, DownTime = 0.12f;

        protected override void Move(bool jump)
        {
            float beats = Travelled(1f / period, 1f / fastPeriod), phase = Mathf.Repeat(beats, 1f);
            float raised = 0f;
            if (beats >= 1f)
                raised = phase < UpTime ? phase / UpTime : 1f - Mathf.Clamp01((phase - UpTime - HoldTime) / DownTime);
            if (phase > TwitchAt) raised = 0.07f * Mathf.Abs(Mathf.Sin((phase - TwitchAt) * 90f));
            Put(leftFinger, leftFinger.position, Quaternion.Euler(0f, -swing * raised, 0f), jump);
            Put(rightFinger, rightFinger.position, Quaternion.Euler(0f, swing * raised, 0f), jump);
            if (IsRunning && !ball.isKinematic) ball.AddForce(Vector3.back * (ballPull * (1f + Rush)), ForceMode.Acceleration);
        }

        public override void Affect(ref GroundFeel feel, Vector3 position) => feel.Flow += Vector3.back * SpeedNow(slope, steepSlope);
    }
}
