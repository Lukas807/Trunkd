using UnityEngine;

namespace Trunkd
{
    /// <summary>Gedämpfte Feder: läuft einem Ziel nach, schießt darüber hinaus und wackelt aus.</summary>
    public struct Wobble
    {
        const float LongestStep = 0.01f;

        readonly float stiffness;
        readonly float friction;

        public Vector3 Value { get; private set; }
        Vector3 speed;

        /// <param name="frequency">Schwingungen pro Sekunde</param>
        /// <param name="damping">0 = wackelt ewig, 1 = gar nicht</param>
        public Wobble(float frequency, float damping)
        {
            float omega = 2f * Mathf.PI * frequency;
            stiffness = omega * omega;
            friction = 2f * damping * omega;
            Value = speed = Vector3.zero;
        }

        public void Kick(Vector3 push) => speed += push;

        public void Advance(Vector3 target, float dt)
        {
            for (float left = Mathf.Min(dt, 0.1f); left > 0f; left -= LongestStep)
            {
                float step = Mathf.Min(left, LongestStep);
                speed += ((target - Value) * stiffness - speed * friction) * step;
                Value += speed * step;
            }
        }
    }
}
