using UnityEngine;

namespace Trunkd
{
    /// <summary>Plattenspieler: Der Teller dreht alle mit, der Tonarm fegt regelmäßig einmal darüber.</summary>
    public sealed class Turntable : MapMachine
    {
        [SerializeField] Rigidbody platter;
        [SerializeField] Rigidbody arm;
        [SerializeField] float radius;
        [Tooltip("Grad pro Sekunde, normal und am Ende.")]
        [SerializeField] float turnSpeed = 20f;
        [SerializeField] float fastTurnSpeed = 38f;
        [Tooltip("Stellung des Arms neben der Platte und am weitesten Punkt darüber, in Grad.")]
        [SerializeField] float armRest = -18f;
        [SerializeField] float armReach = 40f;
        [SerializeField] float period = 10f;
        [Tooltip("So viele Sekunden nach dem Start zuckt der Arm zum ersten Mal.")]
        [SerializeField] float firstSweep = 4f;

        const float Warning = 1f;
        const float SweepIn = 3.5f;
        const float SweepOut = 3f;

        protected override void Move(bool jump)
        {
            Put(platter, platter.position, Quaternion.Euler(0f, Travelled(turnSpeed, fastTurnSpeed), 0f), jump);

            float since = Clock - firstSweep;
            float time = since < 0f ? -1f : Mathf.Repeat(since, period);
            float over = Mathf.SmoothStep(0f, 1f, (time - Warning) / SweepIn) - Mathf.SmoothStep(0f, 1f, (time - Warning - SweepIn) / SweepOut);
            float shiver = time >= 0f && time < Warning ? 1.6f * Mathf.Sin(time * 45f) * time : 0f;
            Put(arm, arm.position, Quaternion.Euler(0f, Mathf.Lerp(armRest, armReach, over) + shiver, 0f), jump);
            if (Passed(firstSweep + Mathf.Max(0f, Mathf.Floor(since / period)) * period)) Sound(Sfx.Scratch, 0.7f);
        }

        public override void Affect(ref GroundFeel feel, Vector3 position)
        {
            Vector3 offset = position - platter.position;
            offset.y = 0f;
            if (offset.magnitude > radius) return;
            float speed = SpeedNow(turnSpeed, fastTurnSpeed);
            feel.Flow += Vector3.Cross(Vector3.up, offset) * (speed * Mathf.Deg2Rad);
            feel.Turn += speed;
        }
    }
}
